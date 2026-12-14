using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Llm.Tests.Player;
using NUnit.Framework;

namespace Hmcs.Llm.Tests.Editor
{
    /// <summary>文章が、決めた長さの埋め込みに、渡した順番で変わることを確かめる。</summary>
    public sealed class EmbeddingModelTests
    {
        static readonly string[] Texts = { "星", "海", "山" };

        /// <summary>接続先が順番を入れ替えて返しても、渡した文章の順番で受け取る。</summary>
        [Test]
        public async Task EmbedAsync_ShuffledAnswer_ReturnsInTextOrder()
        {
            using var server = new FakeServer(call => call.SendAsync(200, FakeEmbeddings.Body(
                FakeEmbeddings.Vector(2, 0.5f, -1f), FakeEmbeddings.Vector(0, 1f, 0f), FakeEmbeddings.Vector(1, 0f, 1f))));
            using var connection = LlmSamples.Connect(server);

            var result = await connection.CreateEmbeddingModel("test-embedding", 2).EmbedAsync(Texts, CancellationToken.None);

            Assert.That(result.Vectors, Is.EqualTo(new[] { new[] { 1f, 0f }, new[] { 0f, 1f }, new[] { 0.5f, -1f } }));
            Assert.That(result.Usage.InputTokens, Is.EqualTo(FakeEmbeddings.InputTokens));
            Assert.That(result.Usage.OutputTokens, Is.EqualTo(0));
        }

        /// <summary>モデルの名前、文章、決めた長さが届く。</summary>
        [Test]
        public async Task EmbedAsync_Always_SendsModelTextsAndDimensions()
        {
            using var server = new FakeServer(FakeEmbeddings.AnswerAsync);
            using var connection = LlmSamples.Connect(server);

            await connection.CreateEmbeddingModel("test-embedding", FakeEmbeddings.Dimensions).EmbedAsync(Texts, CancellationToken.None);

            var call = server.Calls.Single();
            Assert.That(call.Head, Does.StartWith("POST /v1/embeddings "));
            Assert.That((string)call.Json["model"], Is.EqualTo("test-embedding"));
            Assert.That((int)call.Json["dimensions"], Is.EqualTo(FakeEmbeddings.Dimensions));
            Assert.That(call.Json["input"].Select(text => (string)text), Is.EqualTo(Texts));
        }

        /// <summary>列の数、番号、長さのどれかが合わない答えは、使えない答えになる。</summary>
        /// <param name="body">接続先が返す、合わない答えの本文。</param>
        [TestCaseSource(nameof(MismatchedBodies))]
        public async Task EmbedAsync_MismatchedAnswer_IsUnusable(string body)
        {
            using var server = new FakeServer(call => call.SendAsync(200, body));
            using var connection = LlmSamples.Connect(server);

            var error = await AsyncAssert.ThrowsAsync<LlmException>(async () =>
                await connection.CreateEmbeddingModel("test-embedding", 2).EmbedAsync(new[] { "星", "海" }, CancellationToken.None));

            Assert.That(error.Kind, Is.EqualTo(LlmFailureKind.UnusableAnswer));
        }

        /// <summary>空の並びなら、何も送らずに空の結果を返す。</summary>
        [Test]
        public async Task EmbedAsync_NoTexts_SendsNothing()
        {
            using var server = new FakeServer(FakeEmbeddings.AnswerAsync);
            using var connection = LlmSamples.Connect(server);

            var result = await connection.CreateEmbeddingModel("test-embedding", FakeEmbeddings.Dimensions)
                .EmbedAsync(Array.Empty<string>(), CancellationToken.None);

            Assert.That(result.Vectors, Is.Empty);
            Assert.That(result.Usage.InputTokens, Is.EqualTo(0));
            Assert.That(server.Calls, Is.Empty);
        }

        /// <summary>空の文章や null が混じっていれば、何も送らずに断る。</summary>
        /// <param name="blank">混ぜる、空の文章か null。</param>
        [TestCase("")]
        [TestCase(null)]
        public async Task EmbedAsync_BlankText_SendsNothing(string blank)
        {
            using var server = new FakeServer(FakeEmbeddings.AnswerAsync);
            using var connection = LlmSamples.Connect(server);

            var error = await AsyncAssert.ThrowsAsync<ArgumentException>(async () => await connection
                .CreateEmbeddingModel("test-embedding", FakeEmbeddings.Dimensions).EmbedAsync(new[] { "星", blank }, CancellationToken.None));

            Assert.That(error.ParamName, Is.EqualTo("texts"));
            Assert.That(server.Calls, Is.Empty);
        }

        /// <summary>名前が空か、長さが 1 より小さければ、モデルを作れない。</summary>
        /// <param name="modelName">モデルの名前。</param>
        /// <param name="dimensions">埋め込みの長さ。</param>
        /// <param name="paramName">断る理由になるはずの、引数の名前。</param>
        [TestCase(" ", 2, "modelName")]
        [TestCase("test-embedding", 0, "dimensions")]
        public void CreateEmbeddingModel_InvalidArgument_Throws(string modelName, int dimensions, string paramName)
        {
            using var server = new FakeServer(FakeEmbeddings.AnswerAsync);
            using var connection = LlmSamples.Connect(server);

            var error = Assert.Catch<ArgumentException>(() => connection.CreateEmbeddingModel(modelName, dimensions));

            Assert.That(error.ParamName, Is.EqualTo(paramName));
        }

        /// <summary>接続先が返した誤りは、文章を頼むときと同じ種類に分かれる。</summary>
        [Test]
        public async Task EmbedAsync_InvalidKey_NeedsUserAction()
        {
            using var server = new FakeServer(call => call.SendAsync(401, @"{""error"":{""code"":""invalid_api_key""}}"));
            using var connection = LlmSamples.Connect(server);

            var error = await AsyncAssert.ThrowsAsync<LlmException>(async () =>
                await connection.CreateEmbeddingModel("test-embedding", 2).EmbedAsync(Texts, CancellationToken.None));

            Assert.That(error.Kind, Is.EqualTo(LlmFailureKind.NeedsUserAction));
        }

        /// <summary>本文の途中で接続が切れると、待てば直る失敗になる。</summary>
        [Test]
        public async Task EmbedAsync_ConnectionCut_IsTemporary()
        {
            using var server = new FakeServer(async call =>
            {
                await call.SendPartAsync("{\"data\":[");
                call.Cut();
            });
            using var connection = LlmSamples.Connect(server);

            var error = await AsyncAssert.ThrowsAsync<LlmException>(async () =>
                await connection.CreateEmbeddingModel("test-embedding", 2).EmbedAsync(Texts, CancellationToken.None));

            Assert.That(error.Kind, Is.EqualTo(LlmFailureKind.Temporary));
        }

        /// <summary>取り消し済み、別のスレッド、閉じた接続のどれでも、何も送らずに断る。</summary>
        [Test]
        public async Task EmbedAsync_CannotStart_SendsNothing()
        {
            using var server = new FakeServer(FakeEmbeddings.AnswerAsync);
            var connection = LlmSamples.Connect(server);
            var model = connection.CreateEmbeddingModel("test-embedding", FakeEmbeddings.Dimensions);

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await model.EmbedAsync(Texts, new CancellationToken(true)));
            await AsyncAssert.ThrowsAsync<InvalidOperationException>(() => UniTask.RunOnThreadPool(async () =>
                await model.EmbedAsync(Texts, CancellationToken.None)));
            connection.Dispose();
            await AsyncAssert.ThrowsAsync<ObjectDisposedException>(async () => await model.EmbedAsync(Texts, CancellationToken.None));

            Assert.That(server.Calls, Is.Empty);
        }

        static string[] MismatchedBodies()
        {
            return new[]
            {
                FakeEmbeddings.Body(FakeEmbeddings.Vector(0, 1f, 0f)),
                FakeEmbeddings.Body(FakeEmbeddings.Vector(0, 1f, 0f), FakeEmbeddings.Vector(0, 1f, 0f)),
                FakeEmbeddings.Body(FakeEmbeddings.Vector(0, 1f, 0f), FakeEmbeddings.Vector(2, 1f, 0f)),
                FakeEmbeddings.Body(FakeEmbeddings.Vector(0, 1f, 0f), FakeEmbeddings.Vector(1, 1f, 0f), FakeEmbeddings.Vector(2, 1f, 0f)),
                FakeEmbeddings.Body(FakeEmbeddings.Vector(0, 1f, 0f), FakeEmbeddings.Vector(1, 1f)),
                @"{""data"":[{""index"":0,""embedding"":[""a"",""b""]},{""index"":1,""embedding"":[1,0]}]}",
                @"{""data"":[{""index"":0,""embedding"":[1,0]},{""index"":""second"",""embedding"":[1,0]}]}",
                @"{""data"":[{""index"":0,""embedding"":[1,0]},{""index"":99999999999,""embedding"":[1,0]}]}",
                @"{""data"":null,""usage"":{""prompt_tokens"":""many""}}",
                "<html></html>"
            };
        }
    }
}
