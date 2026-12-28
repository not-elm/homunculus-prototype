using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hmcs.Llm.Ruri.Tests.Editor
{
    /// <summary>モデルを使えないときと、使い方が決まりに合わないときの失敗を確かめる。本物のモデルは使わない。</summary>
    public sealed class RuriFailureTests
    {
        const string SecretText = "だれにも言えない話";

        readonly List<string> logs = new List<string>();
        string folderPath;
        RuriEmbeddings embeddings;

        /// <summary>空のフォルダーを作り、ログを集め始める。</summary>
        [SetUp]
        public void SetUp()
        {
            logs.Clear();
            folderPath = Path.Combine(Path.GetTempPath(), "hmcs-ruri-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folderPath);
            Application.logMessageReceived += CollectLog;
        }

        /// <summary>モデルを捨てて、フォルダーを消す。</summary>
        [TearDown]
        public void TearDown()
        {
            Application.logMessageReceived -= CollectLog;
            embeddings?.Dispose();
            Directory.Delete(folderPath, true);
        }

        /// <summary>ファイルがなければ、何度頼んでも、利用者の手当てが要る失敗になる。読めなかったことのログは 1 回だけ出る。</summary>
        [Test]
        public async Task EmbedAsync_NoFile_FailsEveryTimeAndLogsOnce()
        {
            embeddings = new RuriEmbeddings(folderPath);

            var errors = new List<LlmException>();
            for (var i = 0; i < 3; i++) errors.Add(await CatchAsync<LlmException>(embeddings.Documents, SecretText));

            Assert.That(errors.Select(error => error.Kind), Is.All.EqualTo(LlmFailureKind.NeedsUserAction));
            Assert.That(logs.Count(log => log.Contains("[Embedding]")), Is.EqualTo(1));
            Assert.That(logs.Concat(errors.Select(error => error.ToString())), Has.None.Contains(SecretText));
        }

        /// <summary>ファイルの中身が途中で切れていれば、利用者の手当てが要る失敗になる。</summary>
        [Test]
        public async Task EmbedAsync_BrokenFile_FailsAsNeedsUserAction()
        {
            // NOTE: 中身が壊れていると、読む部品（com.unity.ai.inference）も、エラーのログを出す。
            LogAssert.Expect(LogType.Error, new Regex("Failed to load serialized .sentis model"));
            File.WriteAllBytes(Path.Combine(folderPath, RuriFiles.Model), new byte[] { 0, 1, 0, 0, 7, 7, 7 });
            embeddings = new RuriEmbeddings(folderPath);

            var error = await CatchAsync<LlmException>(embeddings.Queries, SecretText);

            Assert.That(error.Kind, Is.EqualTo(LlmFailureKind.NeedsUserAction));
        }

        /// <summary>空か、空白だけの文章が混じっていれば、断る。</summary>
        /// <param name="blank">混ぜる文章。</param>
        [TestCase(null)]
        [TestCase("")]
        [TestCase(" \n")]
        public async Task EmbedAsync_BlankText_Throws(string blank)
        {
            embeddings = new RuriEmbeddings(folderPath);

            var error = await CatchAsync<ArgumentException>(embeddings.Documents, "星", blank);

            Assert.That(error.ParamName, Is.EqualTo("texts"));
        }

        /// <summary>文章の並びがなければ、断る。</summary>
        [Test]
        public async Task EmbedAsync_NullTexts_Throws()
        {
            embeddings = new RuriEmbeddings(folderPath);

            var error = await CatchAsync<ArgumentNullException>(embeddings.Documents, null);

            Assert.That(error.ParamName, Is.EqualTo("texts"));
        }

        /// <summary>メインスレッドの外から頼むと、呼び方の誤りになる。</summary>
        [Test]
        public async Task EmbedAsync_OffMainThread_Throws()
        {
            embeddings = new RuriEmbeddings(folderPath);

            var error = await Task.Run(() => CatchAsync<InvalidOperationException>(embeddings.Documents, "星"));

            Assert.That(error, Is.Not.InstanceOf<ObjectDisposedException>());
        }

        /// <summary>閉じたあとに頼むと、閉じていることを示すエラーになる。</summary>
        [Test]
        public async Task EmbedAsync_AfterDispose_Throws()
        {
            embeddings = new RuriEmbeddings(folderPath);
            embeddings.Dispose();

            await CatchAsync<ObjectDisposedException>(embeddings.Queries, "星");
        }

        /// <summary>もう取り消されている合図で頼むと、取り消しとして終わる。</summary>
        [Test]
        public async Task EmbedAsync_AlreadyCanceled_EndsAsCanceled()
        {
            embeddings = new RuriEmbeddings(folderPath);

            try
            {
                await embeddings.Documents.EmbedAsync(new[] { "星" }, new CancellationToken(true));
            }
            catch (OperationCanceledException)
            {
                return;
            }

            Assert.Fail("取り消しになりませんでした。");
        }

        /// <summary>通信の部品を参照していない。</summary>
        [Test]
        public void Assembly_DoesNotReferenceNetworking()
        {
            var references = typeof(RuriEmbeddings).Assembly.GetReferencedAssemblies().Select(name => name.Name);

            Assert.That(references, Has.None.Matches<string>(name => name.Contains("Net.") || name.Contains("UnityWebRequest")));
        }

        static async Task<T> CatchAsync<T>(IEmbeddingModel model, params string[] texts) where T : Exception
        {
            try
            {
                await model.EmbedAsync(texts, CancellationToken.None);
            }
            catch (T error)
            {
                return error;
            }

            throw new AssertionException($"{typeof(T).Name} になりませんでした。");
        }

        void CollectLog(string message, string stackTrace, LogType type)
        {
            logs.Add(message);
        }
    }
}
