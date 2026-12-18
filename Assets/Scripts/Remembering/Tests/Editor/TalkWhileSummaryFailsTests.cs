using System.Threading;
using System.Threading.Tasks;
using Hmcs.Conversation;
using Hmcs.Llm;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Remembering.Tests.Editor
{
    /// <summary>会話のまとめに失敗しても、会話ができることを確かめる。</summary>
    public sealed class TalkWhileSummaryFailsTests
    {
        MemorySandbox sandbox;

        /// <summary>テストごとに、空のデータベースと、記憶を足す部品を用意する。</summary>
        [SetUp]
        public async Task SetUp()
        {
            sandbox = await MemorySandbox.CreateAsync();
        }

        /// <summary>片付ける。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await sandbox.DisposeAsync();
        }

        /// <summary>1 日を回していないときに、会話のまとめに失敗しても、同じデータベースで話しかけると、返事を受け取れる。</summary>
        [Test]
        public async Task SummaryFails_ConversationStillReplies()
        {
            var conversationalist = new Conversationalist(sandbox.Model, sandbox.ChatHistory, () => At(16, 14));
            sandbox.Model.FailSummary(new LlmException(LlmFailureKind.Temporary, "混んでいます。"));
            await sandbox.StartMemorizerAsync();
            var first = await conversationalist.ReplyAsync(sandbox.Persona, "星が好きなんだ", null, _ => { }, CancellationToken.None);

            await sandbox.JudgeAsync(first, false, true);
            Assert.That(sandbox.Model.SummaryCalls.Count, Is.EqualTo(1));
            var reply = await conversationalist.ReplyAsync(sandbox.Persona, "また来たよ", null, _ => { }, CancellationToken.None);

            Assert.That(reply.Text, Is.EqualTo(sandbox.Model.ChatReply));
            Assert.That(sandbox.Model.ChatCalls, Is.EqualTo(2));
            Assert.That(await sandbox.ReadUnsummarizedTextsAsync(), Has.Length.EqualTo(4));
        }
    }
}
