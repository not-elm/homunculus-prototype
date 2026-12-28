using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Hmcs.Llm;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Remembering.Tests.Editor
{
    /// <summary>記憶の文を保存してから、重要度と埋め込みを付けることと、付けられなかった分をあとで埋めることを確かめる。</summary>
    public sealed class MemoryKeeperTests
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

        /// <summary>行動の観察を足し、AI が重要度 3 を返すと、その記憶に、重要度 3 と、決めた長さの埋め込みが付く。</summary>
        [Test]
        public async Task AddObservation_AiAnswers_AttachesImportanceAndEmbedding()
        {
            sandbox.Model.ReplyImportance(3);

            sandbox.Keeper.AddObservation(MemorySource.Action, "星座の本を開く", At(16, 9, 20));
            await sandbox.SettleAsync();

            var memory = (await sandbox.ReadMemoriesAsync()).Single();
            Assert.That(
                (memory.Kind, memory.Source, memory.Text, memory.Created, memory.LastUsed, memory.Importance),
                Is.EqualTo((MemoryKind.Observation, MemorySource.Action, "星座の本を開く", At(16, 9, 20), At(16, 9, 20), (int?)3)));
            Assert.That(memory.Embedding.Vector, Is.EqualTo(FakeEmbeddingModel.VectorOf("星座の本を開く")));
            Assert.That(memory.Embedding.Vector.Count, Is.EqualTo(FakeEmbeddingModel.Dimensions));
            Assert.That(memory.Embedding.ModelName, Is.EqualTo(FakeEmbeddingModel.ModelName));
        }

        /// <summary>重要度の頼みには、記憶を持つペルソナの人物像と、記憶の文と、出どころの基準の例が入る。</summary>
        [Test]
        public async Task AddObservation_ConversationSource_AsksWithConversationExamples()
        {
            sandbox.Keeper.AddObservation(MemorySource.Conversation, "利用者と星の話をした。", At(16, 14, 5));
            await sandbox.SettleAsync();

            var material = FakeMemoryModel.MaterialOf(sandbox.Model.ImportanceCalls.Single());
            Assert.That(material, Does.Contain($"名前: {sandbox.Persona.Name}"));
            Assert.That(material, Does.Contain("利用者と星の話をした。"));
            Assert.That(material, Does.Contain("朝のあいさつ"));
        }

        /// <summary>
        /// 行動の間の考えを足すと、種類が考え、出どころが行動の記憶になり、重要度と埋め込みが付いて、付けた記憶と一緒に知らせる。
        /// 開き直しても、種類は考えのままである。
        /// </summary>
        [Test]
        public async Task AddThought_AiAnswers_SavesThoughtAndNotifies()
        {
            var filled = CollectFilled();
            sandbox.Model.ReplyImportance(6);

            sandbox.Keeper.AddThought("環が氷だと知って、少し身近に感じた", At(29, 14));
            await sandbox.SettleAsync();
            await sandbox.ReopenAsync();

            var memory = (await sandbox.ReadMemoriesAsync()).Single();
            Assert.That(
                (memory.Kind, memory.Source, memory.Text, memory.Created, memory.LastUsed, memory.Importance),
                Is.EqualTo((
                    MemoryKind.Thought, MemorySource.Action, "環が氷だと知って、少し身近に感じた", At(29, 14), At(29, 14), (int?)6)));
            Assert.That(memory.Embedding, Is.Not.Null);
            Assert.That(filled.Select(item => (item.Kind, item.Text)), Is.EqualTo(new[] { (MemoryKind.Thought, memory.Text) }));
        }

        /// <summary>決まりに合わない文の考えは、例外を外に出さずに捨てる。</summary>
        /// <param name="text">決まりに合わない文。</param>
        [TestCase(null)]
        [TestCase("   ")]
        [TestCase("土星の\0環")]
        public async Task AddThought_TextAgainstRule_IsDroppedQuietly(string text)
        {
            Assert.DoesNotThrow(() => sandbox.Keeper.AddThought(text, At(29, 14)));
            await sandbox.SettleAsync();

            Assert.That(await sandbox.ReadMemoriesAsync(), Is.Empty);
            Assert.That(sandbox.Logs.Any(log => log.StartsWith("[Memory] 記憶を作れなかった（出どころ: Action、")), Is.True);
        }

        /// <summary>考えを保存できなくても、例外は外に出ない。ログには種類だけが出る。</summary>
        [Test]
        public async Task AddThought_CannotSave_DoesNotThrow()
        {
            await sandbox.RefuseMemoryRowsAsync();

            Assert.DoesNotThrow(() => sandbox.Keeper.AddThought("環が氷だと知って、少し身近に感じた", At(29, 14)));
            await sandbox.SettleAsync();

            Assert.That(sandbox.Logs, Does.Contain("[Memory] 記憶を保存できなかった（IOException）。"));
            Assert.That(await sandbox.ReadMemoriesAsync(), Is.Empty);
        }

        /// <summary>重要度の答えが範囲の外なら、重要度も埋め込みも付かないままで、記憶の文は残る。</summary>
        [Test]
        public async Task AddObservation_ImportanceOutOfRange_KeepsTextOnly()
        {
            sandbox.Model.ReplyImportance(0);

            sandbox.Keeper.AddObservation(MemorySource.Action, "星座の本を開く", At(16, 9));
            await sandbox.SettleAsync();

            var memory = (await sandbox.ReadMemoriesAsync()).Single();
            Assert.That(memory.Text, Is.EqualTo("星座の本を開く"));
            Assert.That(memory.Importance, Is.Null);
            Assert.That(memory.Embedding, Is.Null);
            Assert.That(sandbox.Embedder.Texts, Is.Empty);
        }

        /// <summary>重要度の頼みが通信の失敗で終わっても、観察の文は残り、重要度と埋め込みは付いていない。ログには種類だけが出る。</summary>
        [Test]
        public async Task AddObservation_ImportanceFails_KeepsTextAndLogsKind()
        {
            sandbox.Model.FailImportance(new LlmException(LlmFailureKind.Temporary, "星座の本を開く を送れませんでした。"));

            sandbox.Keeper.AddObservation(MemorySource.Action, "星座の本を開く", At(16, 9));
            await sandbox.SettleAsync();

            var memory = (await sandbox.ReadMemoriesAsync()).Single();
            Assert.That((memory.Text, memory.Importance, memory.Embedding), Is.EqualTo(("星座の本を開く", (int?)null, (MemoryEmbedding)null)));
            Assert.That(sandbox.Logs, Does.Contain("[Memory] 記憶に重要度を付けられなかった（LlmException: Temporary）。"));
        }

        /// <summary>重要度が付いていない観察があるときに、新しい観察を足し、AI が答えると、前の観察にも新しい観察にも、古い順に付く。</summary>
        [Test]
        public async Task AddObservation_EarlierUnfilled_FillsBothOldestFirst()
        {
            sandbox.Model.FailImportance(new LlmException(LlmFailureKind.Temporary, "混んでいます。"));
            sandbox.Keeper.AddObservation(MemorySource.Action, "星座の本を開く", At(16, 9));
            await sandbox.SettleAsync();

            sandbox.Keeper.AddObservation(MemorySource.Action, "体を伸ばす", At(16, 9, 30));
            await sandbox.SettleAsync();

            var memories = await sandbox.ReadMemoriesAsync();
            Assert.That(memories.Select(memory => memory.Importance), Is.EqualTo(new int?[] { 3, 3 }));
            Assert.That(memories.Select(memory => memory.Embedding?.ModelName), Is.EqualTo(new[] { "fake-embedding", "fake-embedding" }));
            Assert.That(sandbox.Model.ImportanceTexts, Is.EqualTo(new[] { "星座の本を開く", "星座の本を開く", "体を伸ばす" }));
        }

        /// <summary>
        /// 重要度が付いていない観察が 3 件あり、2 件目の重要度の頼みが失敗すると、1 件目にだけ付き、2 件目と 3 件目は付いていないままで、
        /// その間に AI に頼むことはない。
        /// </summary>
        [Test]
        public async Task FillPending_FailsOnSecond_StopsThere()
        {
            await sandbox.SaveObservationAsync("1 件目", At(16, 9));
            await sandbox.SaveObservationAsync("2 件目", At(16, 10));
            await sandbox.SaveObservationAsync("3 件目", At(16, 11));
            sandbox.Model.ReplyImportance(4);
            sandbox.Model.FailImportance(new LlmException(LlmFailureKind.Temporary, "混んでいます。"));

            sandbox.Keeper.FillPending();
            await sandbox.SettleAsync();

            var memories = await sandbox.ReadMemoriesAsync();
            Assert.That(memories.Select(memory => memory.Importance), Is.EqualTo(new int?[] { 4, null, null }));
            Assert.That(memories.Select(memory => memory.Embedding != null), Is.EqualTo(new[] { true, false, false }));
            Assert.That(sandbox.Model.ImportanceTexts, Is.EqualTo(new[] { "1 件目", "2 件目" }));
            Assert.That(sandbox.Embedder.Texts, Is.EqualTo(new[] { "1 件目" }));
        }

        /// <summary>重要度が付いていない観察を残して閉じ、起動して片付けを始めると、その観察に重要度と埋め込みが付く。</summary>
        [Test]
        public async Task FillPending_AfterReopen_FillsLeftover()
        {
            await sandbox.SaveObservationAsync("星座の本を開く", At(16, 9));
            await sandbox.ReopenAsync();

            sandbox.Keeper.FillPending();
            await sandbox.SettleAsync();

            var memory = (await sandbox.ReadMemoriesAsync()).Single();
            Assert.That(memory.Importance, Is.EqualTo(FakeMemoryModel.DefaultImportance));
            Assert.That(memory.Embedding, Is.Not.Null);
        }

        /// <summary>埋め込みだけ付けられなかった記憶は、次の機会に、埋め込みだけを頼む。</summary>
        [Test]
        public async Task FillPending_EmbeddingFailedBefore_AsksOnlyEmbedding()
        {
            sandbox.Embedder.Fail(new LlmException(LlmFailureKind.Temporary, "混んでいます。"));
            sandbox.Keeper.AddObservation(MemorySource.Action, "星座の本を開く", At(16, 9));
            await sandbox.SettleAsync();
            Assert.That((await sandbox.ReadMemoriesAsync()).Single().Importance, Is.EqualTo(3));

            sandbox.Keeper.FillPending();
            await sandbox.SettleAsync();

            var memory = (await sandbox.ReadMemoriesAsync()).Single();
            Assert.That(memory.Embedding, Is.Not.Null);
            Assert.That(sandbox.Model.ImportanceCalls.Count, Is.EqualTo(1));
            Assert.That(sandbox.Embedder.Texts, Is.EqualTo(new[] { "星座の本を開く", "星座の本を開く" }));
            Assert.That(sandbox.Logs, Does.Contain("[Memory] 記憶に埋め込みを付けられなかった（LlmException: Temporary）。"));
        }

        /// <summary>待たずに続けて 2 つ足しても、同じ記憶に 2 度は頼まない。</summary>
        [Test]
        public async Task AddObservation_TwiceWithoutWaiting_AsksEachOnce()
        {
            sandbox.Keeper.AddObservation(MemorySource.Action, "星座の本を開く", At(16, 9));
            sandbox.Keeper.AddObservation(MemorySource.Action, "体を伸ばす", At(16, 9, 30));
            await sandbox.SettleAsync();

            Assert.That(sandbox.Model.ImportanceTexts, Is.EqualTo(new[] { "星座の本を開く", "体を伸ばす" }));
            Assert.That(sandbox.Embedder.Texts, Is.EqualTo(new[] { "星座の本を開く", "体を伸ばす" }));
            Assert.That((await sandbox.ReadMemoriesAsync()).All(memory => memory.Importance != null && memory.Embedding != null), Is.True);
        }

        /// <summary>
        /// 記憶の保存先に書けなくても、例外は外に出ず、AI に頼まない。ログには種類だけが出る。
        /// 保存できたという知らせは、起きない。
        /// </summary>
        [Test]
        public async Task AddObservation_CannotSave_DoesNotThrowOrNotify()
        {
            await sandbox.RefuseMemoryRowsAsync();

            Assert.DoesNotThrow(() => sandbox.Keeper.AddObservation(MemorySource.Action, "星座の本を開く", At(16, 9)));
            await sandbox.SettleAsync();

            Assert.That(sandbox.Logs, Does.Contain("[Memory] 記憶を保存できなかった（IOException）。"));
            Assert.That(sandbox.Model.ImportanceCalls, Is.Empty);
            Assert.That(sandbox.SavedCount, Is.Zero);
            Assert.That(await sandbox.ReadMemoriesAsync(), Is.Empty);
        }

        /// <summary>記憶の文を保存できるたびに、1 回ずつ知らせる。片付けを始めるだけでは知らせない。</summary>
        [Test]
        public async Task Saved_RaisedOncePerSavedText()
        {
            sandbox.Keeper.AddObservation(MemorySource.Action, "星座の本を開く", At(16, 9));
            sandbox.Keeper.AddObservation(MemorySource.Action, "体を伸ばす", At(16, 9, 30));
            sandbox.Keeper.FillPending();
            await sandbox.SettleAsync();

            Assert.That(sandbox.SavedCount, Is.EqualTo(2));
        }

        /// <summary>決まりに合わない文の観察は、例外を外に出さずに捨て、ログに出所だけを出す。</summary>
        /// <param name="text">決まりに合わない文。</param>
        [TestCase(null)]
        [TestCase("   ")]
        [TestCase("星座の\0本")]
        public async Task AddObservation_TextAgainstRule_IsDroppedQuietly(string text)
        {
            Assert.DoesNotThrow(() => sandbox.Keeper.AddObservation(MemorySource.Action, text, At(16, 9)));
            await sandbox.SettleAsync();

            Assert.That(await sandbox.ReadMemoriesAsync(), Is.Empty);
            Assert.That(sandbox.Logs.Any(log => log.StartsWith("[Memory] 記憶を作れなかった（出どころ: Action、")), Is.True);
            Assert.That(sandbox.SavedCount, Is.Zero);
        }

        /// <summary>失敗したときのログには、AI に渡した文も、AI の答えも出ない。</summary>
        [Test]
        public async Task Failures_DoNotLogTextOrAnswer()
        {
            sandbox.Model.ReplyImportanceText("{\"importance\": \"とても大事な秘密の答え\"}");
            sandbox.Keeper.AddObservation(MemorySource.Action, "秘密の観察の文", At(16, 9));
            await sandbox.SettleAsync();
            sandbox.Embedder.Fail(new InvalidOperationException("秘密の観察の文 を埋め込めません。"));
            sandbox.Keeper.FillPending();
            await sandbox.SettleAsync();

            Assert.That(sandbox.Logs.Count(log => log.StartsWith("[Memory]")), Is.EqualTo(2));
            Assert.That(sandbox.Logs, Has.None.Contains("秘密"));
        }

        /// <summary>止めたあとに頼まれた観察は、保存しない。</summary>
        [Test]
        public async Task AddObservation_AfterReopen_OldKeeperSavesNothing()
        {
            var old = sandbox.Keeper;
            await sandbox.ReopenAsync();

            old.AddObservation(MemorySource.Action, "止めたあとの観察", At(16, 9));
            await old.WaitUntilIdleAsync();

            Assert.That(await sandbox.ReadMemoriesAsync(), Is.Empty);
            Assert.That(sandbox.Logs, Has.None.StartsWith("[Memory]"));
        }

        /// <summary>重要度と埋め込みの両方を付けて書けたら、付けた記憶と一緒に、1 回だけ知らせる。</summary>
        [Test]
        public async Task Filled_BothAttached_RaisedOnceWithFilledMemory()
        {
            var filled = CollectFilled();
            sandbox.Model.ReplyImportance(6);

            sandbox.Keeper.AddObservation(MemorySource.Conversation, "利用者と星の話をした。", At(16, 14));
            await sandbox.SettleAsync();

            var memory = filled.Single();
            Assert.That(
                (memory.Source, memory.Text, memory.Importance, memory.Embedding?.ModelName),
                Is.EqualTo((MemorySource.Conversation, "利用者と星の話をした。", (int?)6, FakeEmbeddingModel.ModelName)));
            Assert.That(memory.Seq, Is.EqualTo((await sandbox.ReadMemoriesAsync()).Single().Seq));
        }

        /// <summary>重要度か埋め込みの頼みが失敗したら、知らせない。あとで埋め残しを付け終えたら、そのときに 1 回だけ知らせる。</summary>
        [Test]
        public async Task Filled_AttachFails_RaisedOnlyAfterLaterFill()
        {
            var filled = CollectFilled();
            sandbox.Model.FailImportance(new LlmException(LlmFailureKind.Temporary, "混んでいます。"));
            sandbox.Keeper.AddObservation(MemorySource.Action, "星座の本を開く", At(16, 9));
            await sandbox.SettleAsync();
            sandbox.Embedder.Fail(new LlmException(LlmFailureKind.Temporary, "混んでいます。"));
            sandbox.Keeper.FillPending();
            await sandbox.SettleAsync();
            Assert.That(filled, Is.Empty);

            sandbox.Keeper.FillPending();
            await sandbox.SettleAsync();

            Assert.That(filled.Select(memory => memory.Text), Is.EqualTo(new[] { "星座の本を開く" }));
        }

        List<MemoryRecord> CollectFilled()
        {
            var filled = new List<MemoryRecord>();
            sandbox.Keeper.Filled += filled.Add;
            return filled;
        }
    }
}
