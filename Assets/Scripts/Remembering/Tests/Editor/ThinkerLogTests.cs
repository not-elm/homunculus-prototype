using System;
using System.Threading;
using System.Threading.Tasks;
using Hmcs.Llm;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Remembering.Tests.Editor
{
    /// <summary>行動の間に考えたときと、考えられなかったときに、開発用のログに、文を出さないことを確かめる。</summary>
    public sealed class ThinkerLogTests
    {
        MemorySandbox sandbox;

        /// <summary>テストごとに、空のデータベースと、考える部品を用意し、時計を 12 月 29 日 14 時 0 分 に合わせる。</summary>
        [SetUp]
        public async Task SetUp()
        {
            sandbox = await MemorySandbox.CreateAsync();
            sandbox.Now = At(29, 14);
            sandbox.StartThinker();
        }

        /// <summary>片付ける。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await sandbox.DisposeAsync();
        }

        /// <summary>考えたら、選んだ記憶の数と一緒に、考えたことをログに出す。することの文も、考えることも、考えの文も出さない。</summary>
        [Test]
        public async Task ThinkAsync_Thought_LogsCountWithoutText()
        {
            await sandbox.SaveFilledAsync(MemorySource.Action, "ひみつの記憶", At(29, 13));
            sandbox.Model.ReplyThought("ひみつの考え");

            Assert.That(await ThinkSecretlyAsync(), Is.EqualTo("ひみつの考え"));
            await sandbox.SettleAsync();

            Assert.That(sandbox.Logs, Does.Contain("[Memory] 考えた（選んだ記憶 1 件）。"));
            Assert.That(sandbox.Logs, Has.None.Contains("ひみつ"));
        }

        /// <summary>使えない答えなら、失敗の種類だけをログに出す。答えの文は出さない。</summary>
        [Test]
        public async Task ThinkAsync_UnusableAnswer_LogsKindOnly()
        {
            sandbox.Model.ReplyThoughtText("ひみつの答え");

            Assert.That(await ThinkSecretlyAsync(), Is.Null);

            Assert.That(sandbox.Logs, Does.Contain("[Memory] 考えられなかった（LlmException: UnusableAnswer）。"));
            Assert.That(sandbox.Logs, Has.None.Contains("ひみつ"));
        }

        /// <summary>記憶を選ぶことにも、頼むことにも失敗したときに、例外の文に材料が入っていても、ログには種類だけが出る。</summary>
        [Test]
        public async Task ThinkAsync_ErrorsContainText_LogsKindOnly()
        {
            sandbox.Embedder.Fail(new InvalidOperationException("ひみつの題 を埋め込めません。"));
            sandbox.Model.FailThought(new LlmException(LlmFailureKind.Temporary, "ひみつの題 を送れません。"));

            Assert.That(await ThinkSecretlyAsync(), Is.Null);

            Assert.That(sandbox.Logs, Does.Contain("[Memory] 考えのための記憶を選べなかった（InvalidOperationException）。"));
            Assert.That(sandbox.Logs, Does.Contain("[Memory] 考えられなかった（LlmException: Temporary）。"));
            Assert.That(sandbox.Logs, Has.None.Contains("ひみつ"));
        }

        async Task<string> ThinkSecretlyAsync()
        {
            return await sandbox.Thinker.ThinkAsync("ひみつの行動: ひみつの内容", "ひみつの題", CancellationToken.None);
        }
    }
}
