using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;

namespace Hmcs.Llm.Ruri.Tests.Editor
{
    /// <summary>用意してある本物のモデルで、文章を埋め込みに変えることを確かめる。モデルがなければ飛ばす。</summary>
    public sealed class RuriEmbeddingsTests
    {
        const int Dimensions = 256;
        const float SameModelSimilarity = 0.9999f;

        static readonly TimeSpan OneSecond = TimeSpan.FromSeconds(1);

        RuriEmbeddings embeddings;

        /// <summary>モデルを読み込み始める。</summary>
        [SetUp]
        public void SetUp()
        {
            if (!File.Exists(Path.Combine(RuriFiles.FolderPath, RuriFiles.Model)))
            {
                Assert.Ignore("モデルのファイルがない。メニュー「Homunculus/埋め込みのモデルを用意」で用意する。");
            }

            embeddings = new RuriEmbeddings();
        }

        /// <summary>モデルを捨てる。</summary>
        [TearDown]
        public void TearDown()
        {
            embeddings?.Dispose();
        }

        /// <summary>渡した文章と同じ順番で、長さ 1 の、256 個の列が返る。</summary>
        [Test]
        public async Task EmbedAsync_SeveralTexts_ReturnsUnitVectorsInOrder()
        {
            var texts = new[] { "星座の本を開く。", "朝ごはんを食べる。", "窓の外を見る。" };

            var together = await EmbedAsync(embeddings.Documents, texts);
            var apart = new List<float[]>();
            foreach (var text in texts) apart.AddRange(await EmbedAsync(embeddings.Documents, text));

            Assert.That(together.Select(vector => vector.Length), Is.EqualTo(new[] { Dimensions, Dimensions, Dimensions }));
            Assert.That(together.Select(vector => Similarity(vector, vector)), Is.All.EqualTo(1f).Within(1e-5f));
            Assert.That(together, Is.EqualTo(apart));
        }

        /// <summary>元のモデルで控えた値と、同じ埋め込みになる。頭書きも、元の決まりのとおりに付く。</summary>
        [Test]
        public async Task EmbedAsync_ReferenceTexts_MatchOriginalModel()
        {
            foreach (var reference in RuriReference.ReadAll())
            {
                var vectors = await EmbedAsync(reference.SelectFrom(embeddings), reference.Text);

                Assert.That(Similarity(vectors[0], reference.Vector), Is.GreaterThanOrEqualTo(SameModelSimilarity), reference.Text);
            }
        }

        /// <summary>同じ文でも、記憶の文としてと、問いとしてでは、違う列になる。</summary>
        [Test]
        public async Task EmbedAsync_SameTextAsDocumentAndQuery_Differ()
        {
            var document = (await EmbedAsync(embeddings.Documents, "星座の本を開く。"))[0];
            var query = (await EmbedAsync(embeddings.Queries, "星座の本を開く。"))[0];

            Assert.That(Similarity(document, query), Is.LessThan(SameModelSimilarity));
        }

        /// <summary>問いと意味の近い記憶のほうが、近さが大きい。</summary>
        [Test]
        public async Task EmbedAsync_RelatedMemory_IsCloserToQuery()
        {
            var documents = await EmbedAsync(embeddings.Documents, "星を見た話", "朝ごはんの話");
            var query = (await EmbedAsync(embeddings.Queries, "夜空のことを覚えている?"))[0];

            Assert.That(Similarity(documents[0], query), Is.GreaterThan(Similarity(documents[1], query)));
        }

        /// <summary>上限を超える文は、断らずに、初めのほうだけを使う。超えた部分は、列を変えない。</summary>
        [Test]
        public async Task EmbedAsync_TooLongTexts_UsesOnlyBeginning()
        {
            var beginning = string.Concat(Enumerable.Repeat("星を見て、本を読んだ。", RuriModel.MaxTokens));

            var vectors = await EmbedAsync(embeddings.Documents, beginning + "朝ごはんを食べた。", beginning + "雨が降った。");

            Assert.That(vectors[0].Length, Is.EqualTo(Dimensions));
            Assert.That(vectors[1], Is.EqualTo(vectors[0]));
        }

        /// <summary>空の並びを渡すと、空の結果が返る。</summary>
        [Test]
        public async Task EmbedAsync_NoText_ReturnsEmpty()
        {
            Assert.That(await EmbedAsync(embeddings.Documents), Is.Empty);
        }

        /// <summary>前の結果を待たずに頼んでも、それぞれの文に合った結果が返る。</summary>
        [Test]
        public async Task EmbedAsync_WithoutWaiting_ReturnsOwnResults()
        {
            var texts = new[] { "星座の本を開く。", "朝ごはんを食べる。", "窓の外を見る。" };

            var started = texts.Select(text => EmbedAsync(embeddings.Documents, text)).ToArray();
            var overlapped = await Task.WhenAll(started);
            var expected = await EmbedAsync(embeddings.Documents, texts);

            Assert.That(overlapped.Select(vectors => vectors[0]), Is.EqualTo(expected));
        }

        /// <summary>待っている途中で取り消すと、その頼みだけが取り消しで終わり、次の頼みは正しい結果を返す。</summary>
        [Test]
        public async Task EmbedAsync_FirstCanceled_SecondStillAnswers()
        {
            using var cancellation = new CancellationTokenSource();
            var expected = await EmbedAsync(embeddings.Documents, "朝ごはんを食べる。");

            var first = EmbedManyAsync(cancellation.Token);
            var second = EmbedAsync(embeddings.Documents, "朝ごはんを食べる。");
            await UniTask.DelayFrame(3);
            cancellation.Cancel();

            await AssertCanceledWithinOneSecondAsync(first);
            Assert.That(await second, Is.EqualTo(expected));
        }

        /// <summary>計算の途中で閉じると、1 秒以内に取り消しとして終わる。もう 1 度閉じても、エラーにならない。</summary>
        [Test]
        public async Task Dispose_WhileComputing_EndsAsCanceled()
        {
            await EmbedAsync(embeddings.Documents, "星座の本を開く。");

            var running = EmbedManyAsync(CancellationToken.None);
            await UniTask.DelayFrame(3);
            embeddings.Dispose();

            await AssertCanceledWithinOneSecondAsync(running);
            Assert.DoesNotThrow(embeddings.Dispose);
        }

        /// <summary>読み込みの途中で閉じても、1 秒以内に取り消しとして終わる。</summary>
        [Test]
        public async Task Dispose_WhileLoading_EndsAsCanceled()
        {
            var waiting = EmbedAsync(embeddings.Documents, "星座の本を開く。");
            embeddings.Dispose();

            await AssertCanceledWithinOneSecondAsync(waiting);
        }

        /// <summary>途中で止められるように、終わるまでに何フレームもかかる数の文を変える。</summary>
        /// <param name="cancellationToken">取り消しの合図。</param>
        async Task EmbedManyAsync(CancellationToken cancellationToken)
        {
            await embeddings.Documents.EmbedAsync(Enumerable.Repeat("星座の本を開く。", 50).ToArray(), cancellationToken);
        }

        static async Task<IReadOnlyList<float[]>> EmbedAsync(IEmbeddingModel model, params string[] texts)
        {
            return (await model.EmbedAsync(texts, CancellationToken.None)).Vectors;
        }

        static async Task AssertCanceledWithinOneSecondAsync(Task task)
        {
            var ended = await Task.WhenAny(task, Task.Delay(OneSecond));

            Assert.That(ended, Is.SameAs(task), "1 秒以内に終わらない。");
            Assert.That(task.IsCanceled, Is.True);
        }

        static float Similarity(float[] left, float[] right)
        {
            return left.Zip(right, (a, b) => a * b).Sum();
        }
    }
}
