using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Conversation;
using Hmcs.Llm;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Remembering.Tests.Editor
{
    /// <summary>返事のための記憶を選べなくても、会話ができることを確かめる。</summary>
    public sealed class TalkWhileRecallFailsTests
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

        /// <summary>選べる記憶があれば、本物の取り出しで選んだ記憶が、「覚えていること」として返事の頼みに入る。</summary>
        [Test]
        public async Task RecallWorks_ReplyRequestContainsMemory()
        {
            await sandbox.SaveFilledAsync(MemorySource.Conversation, "利用者と星の話をした。", At(15, 21, 10));
            var conversationalist = await CreateConversationalistAsync();

            await conversationalist.ReplyAsync(sandbox.Persona, "星の話、覚えてる？", null, _ => { }, CancellationToken.None);

            Assert.That(
                sandbox.Model.ChatRequests.Single().Instructions,
                Does.Contain("# 覚えていること\n- 12/15 21:10 会話: 利用者と星の話をした。"));
        }

        /// <summary>返事のための取り出しが、埋め込みの頼みの失敗で終わっても、返事は作られ、覚えていることがないと伝える。</summary>
        [Test]
        public async Task EmbeddingFails_ConversationStillRepliesWithNone()
        {
            await sandbox.SaveFilledAsync(MemorySource.Conversation, "利用者と星の話をした。", At(15, 21, 10));
            var conversationalist = await CreateConversationalistAsync();
            sandbox.Embedder.Fail(new LlmException(LlmFailureKind.Temporary, "混んでいます。"));

            var reply = await conversationalist.ReplyAsync(sandbox.Persona, "星の話、覚えてる？", null, _ => { }, CancellationToken.None);

            Assert.That(reply.Text, Is.EqualTo(sandbox.Model.ChatReply));
            Assert.That(sandbox.Model.ChatRequests.Single().Instructions, Does.Contain("# 覚えていること\nなし"));
        }

        /// <summary>関係をまとめる部品を始めてから、本物の取り出しを渡した会話の部品を作る。</summary>
        async UniTask<Conversationalist> CreateConversationalistAsync()
        {
            await sandbox.StartRelationshipAsync();
            var retriever = new MemoryRetriever(sandbox.Store, FakeEmbeddingModel.ModelName, () => sandbox.Now);
            var recall = new ReplyRecall(sandbox.Embedder, retriever, sandbox.Relationship);
            return new Conversationalist(sandbox.Model, sandbox.ChatHistory, () => sandbox.Now, recall);
        }
    }
}
