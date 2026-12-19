using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Remembering.Tests.Editor
{
    /// <summary>会話の記憶ができたら、利用者との関係をまとめ直して残し、失敗したら前のまとめを使い続けることを確かめる。</summary>
    public sealed class RelationshipKeeperTests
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

        /// <summary>
        /// 会話の記憶に重要度と埋め込みが付くと、関係のまとめの頼みが 1 回され、まとめが残り、手元のまとめにもなる。
        /// 残したまとめには、候補にあった会話の記憶のいちばん大きい番号が入る。
        /// </summary>
        [Test]
        public async Task ConversationMemoryFilled_MakesAndSavesSummary()
        {
            await sandbox.StartRelationshipAsync();
            sandbox.Model.ReplyRelationship("利用者は星が好きな人だ。");

            sandbox.Keeper.AddObservation(MemorySource.Conversation, "利用者と星の話をした。", At(16, 13));
            await sandbox.SettleAsync();

            var memory = (await sandbox.ReadMemoriesAsync()).Single();
            var stored = await ReadStoredAsync();
            Assert.That(sandbox.Model.RelationshipCalls.Count, Is.EqualTo(1));
            Assert.That(
                (stored.Text, stored.Created, stored.LastConversationSeq),
                Is.EqualTo(("利用者は星が好きな人だ。", sandbox.Now, memory.Seq)));
            Assert.That(sandbox.Relationship.Summary.Text, Is.EqualTo("利用者は星が好きな人だ。"));
        }

        /// <summary>行動の記憶に重要度と埋め込みが付いても、関係のまとめは頼まない。</summary>
        [Test]
        public async Task ActionMemoryFilled_DoesNotAsk()
        {
            await sandbox.StartRelationshipAsync();

            sandbox.Keeper.AddObservation(MemorySource.Action, "本を読み始めた", At(16, 13));
            await sandbox.SettleAsync();

            Assert.That(sandbox.Model.RelationshipCalls, Is.Empty);
            Assert.That(await ReadStoredAsync(), Is.Null);
        }

        /// <summary>まとめの頼みには、人物像と、選んだ記憶の行が、作った時刻の古い順に入る。</summary>
        [Test]
        public async Task Request_ContainsPersonaAndMemoriesOldestFirst()
        {
            await sandbox.SaveFilledAsync(MemorySource.Action, "本を読み始めた", At(16, 9));
            await sandbox.SaveFilledAsync(MemorySource.Conversation, "利用者と朝のあいさつをした。", At(16, 10));
            await sandbox.StartRelationshipAsync();

            var material = FakeMemoryModel.MaterialOf(sandbox.Model.RelationshipCalls.Single());

            Assert.That(material, Does.Contain($"名前: {sandbox.Persona.Name}"));
            Assert.That(material, Does.Contain("- 12/16 09:00 始めたこと: 本を読み始めた\n- 12/16 10:00 会話: 利用者と朝のあいさつをした。"));
        }

        /// <summary>候補が 60 件あっても、まとめの頼みに入る記憶は 50 件である。</summary>
        [Test]
        public async Task ManyCandidates_AsksWithFifty()
        {
            for (var i = 0; i < 59; i++) await sandbox.SaveFilledAsync(MemorySource.Action, $"行動 {i}", At(15, 0).AddMinutes(i * 10));
            await sandbox.SaveFilledAsync(MemorySource.Conversation, "利用者と話した。", At(16, 9));

            await sandbox.StartRelationshipAsync();

            var material = sandbox.Model.RelationshipCalls.Single().Messages[0].Text;
            Assert.That(material.Split('\n').Count(line => line.StartsWith("- ")), Is.EqualTo(50));
        }

        /// <summary>AI が空白だけの文を返したら、関係のまとめは変わらない。</summary>
        [Test]
        public async Task BlankAnswer_KeepsSummary()
        {
            await sandbox.StartRelationshipAsync();
            sandbox.Keeper.AddObservation(MemorySource.Conversation, "利用者と星の話をした。", At(16, 13));
            await sandbox.SettleAsync();

            sandbox.Model.ReplyRelationshipText("{\"summary\": \"  \"}");
            sandbox.Keeper.AddObservation(MemorySource.Conversation, "利用者と月の話をした。", At(16, 13, 30));
            await sandbox.SettleAsync();

            Assert.That(sandbox.Model.RelationshipCalls.Count, Is.EqualTo(2));
            Assert.That((await ReadStoredAsync()).Text, Is.EqualTo(FakeMemoryModel.DefaultRelationship));
            Assert.That(sandbox.Relationship.Summary.Text, Is.EqualTo(FakeMemoryModel.DefaultRelationship));
        }

        /// <summary>
        /// 作っている間に次の会話の記憶に付いたら、作り終えたあとに、もう一度作る。
        /// 2 回作っても、問い「利用者」の埋め込みは 1 回だけ頼む。
        /// </summary>
        [Test]
        public async Task FilledWhileMaking_MakesAgainAfter()
        {
            await sandbox.StartRelationshipAsync();
            var gate = sandbox.Model.ReplyRelationshipLater("1 回目のまとめ");
            sandbox.Model.ReplyRelationship("2 回目のまとめ");
            sandbox.Keeper.AddObservation(MemorySource.Conversation, "利用者と星の話をした。", At(16, 13));
            await MemorySandbox.UntilAsync(() => sandbox.Model.RelationshipCalls.Count == 1);

            sandbox.Keeper.AddObservation(MemorySource.Conversation, "利用者と月の話をした。", At(16, 13, 30));
            await sandbox.Keeper.WaitUntilIdleAsync();
            Assert.That(sandbox.Model.RelationshipCalls.Count, Is.EqualTo(1));
            gate.TrySetResult();
            await sandbox.SettleAsync();

            Assert.That(sandbox.Model.RelationshipCalls.Count, Is.EqualTo(2));
            Assert.That((await ReadStoredAsync()).Text, Is.EqualTo("2 回目のまとめ"));
            Assert.That(sandbox.Embedder.Texts.Count(text => text == "利用者"), Is.EqualTo(1));
        }

        /// <summary>重要度と埋め込みの付いた会話の記憶が 2 件あり、まとめがないまま起動すると、起動のあとに、まとめを作る。</summary>
        [Test]
        public async Task Start_NoSummary_Makes()
        {
            await sandbox.SaveFilledAsync(MemorySource.Conversation, "利用者と星の話をした。", At(16, 10));
            var latest = await sandbox.SaveFilledAsync(MemorySource.Conversation, "利用者と月の話をした。", At(16, 11));

            await sandbox.StartRelationshipAsync();

            Assert.That(sandbox.Model.RelationshipCalls.Count, Is.EqualTo(1));
            Assert.That((await ReadStoredAsync()).LastConversationSeq, Is.EqualTo(latest.Seq));
        }

        /// <summary>すべての会話の記憶を入れてまとめを作ったあとで、閉じて起動しても、まとめは頼まず、残したまとめを手元に持つ。</summary>
        [Test]
        public async Task Start_SummaryUpToDate_DoesNotAskAndLoadsIt()
        {
            await sandbox.SaveFilledAsync(MemorySource.Conversation, "利用者と星の話をした。", At(16, 10));
            await sandbox.StartRelationshipAsync();
            sandbox.Model.ReplyRelationship("ほかの答え");

            await sandbox.ReopenAsync();
            await sandbox.StartRelationshipAsync();

            Assert.That(sandbox.Model.RelationshipCalls.Count, Is.EqualTo(1));
            Assert.That(sandbox.Relationship.Summary.Text, Is.EqualTo(FakeMemoryModel.DefaultRelationship));
        }

        /// <summary>行動の記憶だけがあるキャラクターで起動しても、まとめは頼まない。</summary>
        [Test]
        public async Task Start_NoConversationMemory_DoesNotAsk()
        {
            await sandbox.SaveFilledAsync(MemorySource.Action, "本を読み始めた", At(16, 10));

            await sandbox.StartRelationshipAsync();

            Assert.That(sandbox.Model.RelationshipCalls, Is.Empty);
            Assert.That(sandbox.Relationship.Summary, Is.Null);
        }

        /// <summary>まとめがあるときに、作り直しの頼みが通信の失敗で終わると、前のまとめが残り、頼みは 1 回だけである。</summary>
        [Test]
        public async Task AskFails_KeepsPreviousAndDoesNotRetry()
        {
            await sandbox.StartRelationshipAsync();
            sandbox.Model.ReplyRelationship("前のまとめ");
            sandbox.Keeper.AddObservation(MemorySource.Conversation, "利用者と星の話をした。", At(16, 13));
            await sandbox.SettleAsync();

            sandbox.Model.FailRelationship(new LlmException(LlmFailureKind.Temporary, "混んでいます。"));
            sandbox.Keeper.AddObservation(MemorySource.Conversation, "利用者と月の話をした。", At(16, 13, 30));
            await sandbox.SettleAsync();

            Assert.That(sandbox.Model.RelationshipCalls.Count, Is.EqualTo(2));
            Assert.That((await ReadStoredAsync()).Text, Is.EqualTo("前のまとめ"));
            Assert.That(sandbox.Relationship.Summary.Text, Is.EqualTo("前のまとめ"));
            Assert.That(sandbox.Logs, Does.Contain("[Memory] 利用者との関係をまとめられなかった（LlmException: Temporary）。"));
        }

        /// <summary>作り直しに失敗したあと、次の会話の記憶に付いて AI が答えると、まとめを作り直す。</summary>
        [Test]
        public async Task AfterFailure_NextConversationMemory_Remakes()
        {
            await sandbox.StartRelationshipAsync();
            sandbox.Model.FailRelationship(new LlmException(LlmFailureKind.Temporary, "混んでいます。"));
            sandbox.Keeper.AddObservation(MemorySource.Conversation, "利用者と星の話をした。", At(16, 13));
            await sandbox.SettleAsync();
            Assert.That(sandbox.Relationship.Summary, Is.Null);

            sandbox.Model.ReplyRelationship("作り直したまとめ");
            sandbox.Keeper.AddObservation(MemorySource.Conversation, "利用者と月の話をした。", At(16, 13, 30));
            await sandbox.SettleAsync();

            Assert.That(sandbox.Relationship.Summary.Text, Is.EqualTo("作り直したまとめ"));
            Assert.That((await ReadStoredAsync()).Text, Is.EqualTo("作り直したまとめ"));
        }

        /// <summary>作り直しに失敗したまま、閉じて起動すると、起動のあとに、まとめを作り直す。</summary>
        [Test]
        public async Task AfterFailure_Restart_Remakes()
        {
            await sandbox.StartRelationshipAsync();
            sandbox.Keeper.AddObservation(MemorySource.Conversation, "利用者と星の話をした。", At(16, 13));
            await sandbox.SettleAsync();
            sandbox.Model.FailRelationship(new LlmException(LlmFailureKind.Temporary, "混んでいます。"));
            sandbox.Keeper.AddObservation(MemorySource.Conversation, "利用者と月の話をした。", At(16, 13, 30));
            await sandbox.SettleAsync();

            sandbox.Model.ReplyRelationship("起動のあとのまとめ");
            await sandbox.ReopenAsync();
            await sandbox.StartRelationshipAsync();

            Assert.That(sandbox.Model.RelationshipCalls.Count, Is.EqualTo(3));
            Assert.That(sandbox.Relationship.Summary.Text, Is.EqualTo("起動のあとのまとめ"));
        }

        /// <summary>まとめを保存できなければ、手元のまとめも変わらず、例外は外に出ない。</summary>
        [Test]
        public async Task SaveFails_KeepsSummaryInHand()
        {
            await sandbox.StartRelationshipAsync();
            sandbox.Model.ReplyRelationship("前のまとめ");
            sandbox.Keeper.AddObservation(MemorySource.Conversation, "利用者と星の話をした。", At(16, 13));
            await sandbox.SettleAsync();
            await sandbox.ExecuteAsync(
                "CREATE TRIGGER refuse BEFORE UPDATE ON relationship_summaries BEGIN SELECT RAISE(ABORT, 'refused'); END");

            sandbox.Model.ReplyRelationship("保存できないまとめ");
            sandbox.Keeper.AddObservation(MemorySource.Conversation, "利用者と月の話をした。", At(16, 13, 30));
            await sandbox.SettleAsync();

            Assert.That(sandbox.Relationship.Summary.Text, Is.EqualTo("前のまとめ"));
            Assert.That(sandbox.Logs, Does.Contain("[Memory] 関係のまとめを保存できなかった（IOException）。"));
        }

        /// <summary>失敗したときのログには、AI に渡した文も、AI の答えも出ない。</summary>
        [Test]
        public async Task Failures_DoNotLogTextOrAnswer()
        {
            await sandbox.StartRelationshipAsync();
            sandbox.Model.ReplyRelationshipText("{\"summary\": 3, \"note\": \"ひみつの答え\"}");

            sandbox.Keeper.AddObservation(MemorySource.Conversation, "利用者とひみつの話をした。", At(16, 13));
            await sandbox.SettleAsync();

            Assert.That(sandbox.Logs, Has.Some.StartsWith("[Memory] 利用者との関係をまとめられなかった"));
            Assert.That(sandbox.Logs, Has.None.Contains("ひみつ"));
        }

        /// <summary>2 度目に始めると、断る。</summary>
        [Test]
        public async Task Start_Twice_IsRefused()
        {
            await sandbox.StartRelationshipAsync();

            Assert.Throws<InvalidOperationException>(() => sandbox.Relationship.Start());
        }

        UniTask<RelationshipSummary> ReadStoredAsync()
        {
            return sandbox.Store.ReadRelationshipAsync(sandbox.Persona.Id, CancellationToken.None);
        }
    }
}
