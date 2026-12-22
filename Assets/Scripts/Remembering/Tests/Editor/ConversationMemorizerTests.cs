using System;
using System.Linq;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Remembering.Tests.Editor
{
    /// <summary>
    /// 返事のあとの判断で区切られた会話と、起動のときに閉じた会話をまとめて、会話の観察を足すことを確かめる。
    /// どのテストも、1 日を回す部品なしで動かす。
    /// </summary>
    public sealed class ConversationMemorizerTests
    {
        /// <summary>14 時から 14 時 5 分までの会話の文。</summary>
        static readonly string[] StarTalk = { "星が好きなんだ", "どの星が好き？", "明日はオリオン座を見る", "晴れるといいね" };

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
        /// 14 時から 14 時 5 分まで話し、14 時 5 分の返事で会話が終わったと判断されると、その会話をまとめた観察が 1 件足され、
        /// 作った時刻は 14 時 5 分である。重要度と埋め込みも付き、まとめた発言をたどれる。
        /// </summary>
        [Test]
        public async Task ConversationEnded_AddsConversationObservation()
        {
            sandbox.Model.ReplySummary("利用者と星の話をした。明日オリオン座を見るらしい。");
            await sandbox.StartMemorizerAsync();

            await sandbox.JudgeAsync(await TalkFrom1400To1405Async(), false, true);

            var memory = (await sandbox.ReadMemoriesAsync()).Single();
            Assert.That(
                (memory.Kind, memory.Source, memory.Text, memory.Created),
                Is.EqualTo((MemoryKind.Observation, MemorySource.Conversation, "利用者と星の話をした。明日オリオン座を見るらしい。", At(16, 14, 5))));
            Assert.That((memory.Importance, memory.Embedding?.ModelName), Is.EqualTo(((int?)3, FakeEmbeddingModel.ModelName)));
            Assert.That(await sandbox.ReadSummarizedTextsAsync(memory), Is.EqualTo(StarTalk));
            Assert.That(await sandbox.ReadUnsummarizedTextsAsync(), Is.Empty);
        }

        /// <summary>まとめの頼みに、会話のすべての発言が入り、重要度の頼みには、会話の基準の例が入る。</summary>
        [Test]
        public async Task ConversationEnded_AsksWithUtterancesAndConversationExamples()
        {
            sandbox.Model.ReplySummary("利用者と星の話をした。");
            await sandbox.StartMemorizerAsync();

            await sandbox.JudgeAsync(await TalkFrom1400To1405Async(), false, true);

            var summaryMaterial = FakeMemoryModel.MaterialOf(sandbox.Model.SummaryCalls.Single());
            Assert.That(
                summaryMaterial,
                Does.Contain("14:00 利用者: 星が好きなんだ\n14:01 ミナ: どの星が好き？\n14:04 利用者: 明日はオリオン座を見る\n14:05 ミナ: 晴れるといいね"));
            Assert.That(FakeMemoryModel.MaterialOf(sandbox.Model.ImportanceCalls.Single()), Does.Contain("朝のあいさつ"));
        }

        /// <summary>
        /// 14 時から 14 時 5 分まで話し、区切られないまま、18 時に話しかけて、その返事で新しい会話が始まったと判断されると、
        /// 14 時 5 分までの会話をまとめた観察が 1 件足され、18 時の発言は、まだ記憶にしていないままである。
        /// </summary>
        [Test]
        public async Task NewConversationStarted_SummarizesPreviousConversation()
        {
            sandbox.Model.ReplySummary("星の話をした。");
            await sandbox.StartMemorizerAsync();
            await sandbox.JudgeAsync(await TalkFrom1400To1405Async(), false, false);

            var reply = await sandbox.TalkAsync(("ただいま", At(16, 18, 0)), ("おかえり", At(16, 18, 0)));
            await sandbox.JudgeAsync(reply, true, false);

            var memory = (await sandbox.ReadMemoriesAsync()).Single();
            Assert.That(memory.Created, Is.EqualTo(At(16, 14, 5)));
            Assert.That(await sandbox.ReadSummarizedTextsAsync(memory), Is.EqualTo(StarTalk));
            Assert.That(await sandbox.ReadUnsummarizedTextsAsync(), Is.EqualTo(new[] { "ただいま", "おかえり" }));
        }

        /// <summary>返事で、新しい会話も始まらず、会話も終わっていないと判断されると、会話の観察は足されず、まとめも頼まない。</summary>
        [Test]
        public async Task NoBoundary_AddsNothing()
        {
            await sandbox.StartMemorizerAsync();

            await sandbox.JudgeAsync(await TalkFrom1400To1405Async(), false, false);

            Assert.That(await sandbox.ReadMemoriesAsync(), Is.Empty);
            Assert.That(sandbox.Model.SummaryCalls, Is.Empty);
            Assert.That(await sandbox.ReadUnsummarizedTextsAsync(), Is.EqualTo(StarTalk));
        }

        /// <summary>
        /// 14 時の返事の判断が失敗して答えが届かず、14 時 2 分の返事で会話が終わったと判断されると、
        /// 14 時から 14 時 2 分までの発言をまとめた観察が 1 件足される。
        /// </summary>
        [Test]
        public async Task EndedOnLaterJudgement_SummarizesWholeConversation()
        {
            sandbox.Model.ReplySummary("あいさつをした。");
            await sandbox.StartMemorizerAsync();
            await sandbox.TalkAsync(("こんにちは", At(16, 14, 0)), ("こんにちは。", At(16, 14, 0)));

            var reply = await sandbox.TalkAsync(("またね", At(16, 14, 2)), ("またね。", At(16, 14, 2)));
            await sandbox.JudgeAsync(reply, false, true);

            var memory = (await sandbox.ReadMemoriesAsync()).Single();
            Assert.That(await sandbox.ReadSummarizedTextsAsync(memory), Is.EqualTo(new[] { "こんにちは", "こんにちは。", "またね", "またね。" }));
        }

        /// <summary>14 時の会話が記憶になったあと、14 時 20 分にまた話し、その会話も区切られると、足される観察は、14 時 20 分からの発言だけをまとめたものである。</summary>
        [Test]
        public async Task TalkAgainAfterSummary_SummarizesOnlyNewUtterances()
        {
            sandbox.Model.ReplySummary("星の話をした。");
            sandbox.Model.ReplySummary("帰ってきた話をした。");
            await sandbox.StartMemorizerAsync();
            await sandbox.JudgeAsync(await TalkFrom1400To1405Async(), false, true);

            await sandbox.JudgeAsync(await TalkFrom1420To1421Async(), false, true);

            var memories = await sandbox.ReadMemoriesAsync();
            Assert.That(memories.Select(memory => memory.Text), Is.EqualTo(new[] { "星の話をした。", "帰ってきた話をした。" }));
            Assert.That(await sandbox.ReadSummarizedTextsAsync(memories[1]), Is.EqualTo(new[] { "ただいま", "おかえり" }));
            Assert.That(FakeMemoryModel.MaterialOf(sandbox.Model.SummaryCalls[1]), Does.Not.Contain("星が好きなんだ"));
        }

        /// <summary>会話が記憶になったあとに、アプリを閉じて起動し直しても、同じ会話の観察は、もう一度足されない。</summary>
        [Test]
        public async Task Reopen_DoesNotSummarizeAgain()
        {
            sandbox.Model.ReplySummary("星の話をした。");
            await sandbox.StartMemorizerAsync();
            await sandbox.JudgeAsync(await TalkFrom1400To1405Async(), false, true);

            await sandbox.ReopenAsync();
            await sandbox.StartMemorizerAsync();

            Assert.That((await sandbox.ReadMemoriesAsync()).Count, Is.EqualTo(1));
            Assert.That(sandbox.Model.SummaryCalls.Count, Is.EqualTo(1));
        }

        /// <summary>14 時 5 分まで話し、区切られないままアプリを閉じて起動すると、起動のあとに、14 時 5 分までの会話の観察が足される。</summary>
        [Test]
        public async Task StartWithOpenConversation_SummarizesAtStart()
        {
            await sandbox.StartMemorizerAsync();
            await sandbox.JudgeAsync(await TalkFrom1400To1405Async(), false, false);
            await sandbox.ReopenAsync();
            sandbox.Model.ReplySummary("星の話をした。");

            await sandbox.StartMemorizerAsync();

            var memory = (await sandbox.ReadMemoriesAsync()).Single();
            Assert.That(memory.Created, Is.EqualTo(At(16, 14, 5)));
            Assert.That(await sandbox.ReadSummarizedTextsAsync(memory), Is.EqualTo(StarTalk));
        }

        /// <summary>区切られないまま残った会話があるアプリを起動し、すぐに話しかけると、起動の前の会話の観察に、起動のあとの発言は入っていない。</summary>
        [Test]
        public async Task TalkRightAfterStart_KeepsNewUtteranceOutOfOldConversation()
        {
            await TalkFrom1400To1405Async();
            await sandbox.ReopenAsync();
            sandbox.Model.ReplySummary("星の話をした。");

            sandbox.StartMemorizer();
            await sandbox.TalkAsync(("また来たよ", At(16, 15, 0)));
            await sandbox.SettleAsync();

            var memory = (await sandbox.ReadMemoriesAsync()).Single();
            Assert.That(await sandbox.ReadSummarizedTextsAsync(memory), Is.EqualTo(StarTalk));
            Assert.That(await sandbox.ReadUnsummarizedTextsAsync(), Is.EqualTo(new[] { "また来たよ" }));
        }

        /// <summary>起動したときに、区切られないまま残った会話がなければ、まとめを頼まない。</summary>
        [Test]
        public async Task StartWithoutUtterances_AsksNothing()
        {
            await sandbox.StartMemorizerAsync();

            Assert.That(await sandbox.ReadMemoriesAsync(), Is.Empty);
            Assert.That(sandbox.Model.SummaryCalls, Is.Empty);
        }

        /// <summary>まとめている間に、次の会話が区切られても、前の会話のまとめが終わったあとに、その会話もまとめる。</summary>
        [Test]
        public async Task NextConversationEndedWhileSummarizing_SummarizesItAfter()
        {
            var gate = sandbox.Model.ReplySummaryLater("星の話をした。");
            sandbox.Model.ReplySummary("帰ってきた話をした。");
            await sandbox.StartMemorizerAsync();
            sandbox.Memorizer.NoteJudgement(await TalkFrom1400To1405Async(), false, true);
            await MemorySandbox.UntilAsync(() => sandbox.Model.SummaryCalls.Count == 1);

            sandbox.Memorizer.NoteJudgement(await TalkFrom1420To1421Async(), false, true);
            await sandbox.ReadUnsummarizedTextsAsync();
            gate.TrySetResult();
            await sandbox.SettleAsync();

            var memories = await sandbox.ReadMemoriesAsync();
            Assert.That(memories.Select(memory => memory.Text), Is.EqualTo(new[] { "星の話をした。", "帰ってきた話をした。" }));
        }

        /// <summary>AI が空白だけの文を返すと、観察は足されず、その会話の発言は、まだ記憶にしていないままである。ログには種類だけが出る。</summary>
        [Test]
        public async Task BlankSummary_KeepsUtterancesUnsummarized()
        {
            sandbox.Model.ReplySummaryText("{\"summary\": \"   \"}");
            await sandbox.StartMemorizerAsync();

            await sandbox.JudgeAsync(await TalkFrom1400To1405Async(), false, true);

            Assert.That(await sandbox.ReadMemoriesAsync(), Is.Empty);
            Assert.That(await sandbox.ReadUnsummarizedTextsAsync(), Is.EqualTo(StarTalk));
            Assert.That(sandbox.Logs, Does.Contain("[Memory] 会話をまとめられなかった（LlmException: UnusableAnswer）。"));
            Assert.That(sandbox.Logs, Has.None.Contains("星"));
        }

        /// <summary>まとめの頼みが通信の失敗で終わると、観察は足されず、次の会話が区切られても、まとめは頼まれない。</summary>
        [Test]
        public async Task SummaryFails_DoesNotAskOnLaterEnds()
        {
            sandbox.Model.FailSummary(new LlmException(LlmFailureKind.Temporary, "混んでいます。"));
            await sandbox.StartMemorizerAsync();
            await sandbox.JudgeAsync(await TalkFrom1400To1405Async(), false, true);

            await sandbox.JudgeAsync(await TalkFrom1420To1421Async(), false, true);

            Assert.That(sandbox.Model.SummaryCalls.Count, Is.EqualTo(1));
            Assert.That(await sandbox.ReadMemoriesAsync(), Is.Empty);
            Assert.That(sandbox.Logs, Does.Contain("[Memory] 会話をまとめられなかった（LlmException: Temporary）。"));
        }

        /// <summary>まとめに失敗した会話があるときに、行動を始め、その観察を保存すると、そのあとに、失敗した会話のまとめが頼まれ、会話の観察が足される。</summary>
        [Test]
        public async Task SummaryFailed_ActionObservationSaved_SummarizesAgain()
        {
            sandbox.Model.FailSummary(new LlmException(LlmFailureKind.Temporary, "混んでいます。"));
            sandbox.Model.ReplySummary("星の話をした。");
            await sandbox.StartMemorizerAsync();
            await sandbox.JudgeAsync(await TalkFrom1400To1405Async(), false, true);

            sandbox.Keeper.AddObservation(MemorySource.Action, "本を読む", At(16, 14, 17));
            await sandbox.SettleAsync();

            var memories = await sandbox.ReadMemoriesAsync();
            Assert.That(memories.Select(memory => memory.Source), Is.EqualTo(new[] { MemorySource.Conversation, MemorySource.Action }));
            Assert.That(sandbox.Model.SummaryCalls.Count, Is.EqualTo(2));
        }

        /// <summary>
        /// 14 時の会話のまとめに失敗したあと、14 時 20 分からの会話も区切られ、そのあとで行動を始めると、
        /// 2 つの会話が、別々の観察として、作った時刻の順に足される。
        /// </summary>
        [Test]
        public async Task SummaryFailed_NextConversationEnded_ThenAction_AddsBothSeparately()
        {
            sandbox.Model.FailSummary(new LlmException(LlmFailureKind.Temporary, "混んでいます。"));
            sandbox.Model.ReplySummary("星の話をした。");
            sandbox.Model.ReplySummary("帰ってきた話をした。");
            await sandbox.StartMemorizerAsync();
            await sandbox.JudgeAsync(await TalkFrom1400To1405Async(), false, true);
            await sandbox.JudgeAsync(await TalkFrom1420To1421Async(), false, true);

            sandbox.Keeper.AddObservation(MemorySource.Action, "本を読む", At(16, 14, 30));
            await sandbox.SettleAsync();

            var memories = await sandbox.ReadMemoriesAsync();
            Assert.That(memories.Select(memory => (memory.Text, memory.Created)), Is.EqualTo(new[]
            {
                ("星の話をした。", At(16, 14, 5)), ("帰ってきた話をした。", At(16, 14, 21)), ("本を読む", At(16, 14, 30))
            }));
            Assert.That(await sandbox.ReadSummarizedTextsAsync(memories[0]), Is.EqualTo(StarTalk));
            Assert.That(await sandbox.ReadSummarizedTextsAsync(memories[1]), Is.EqualTo(new[] { "ただいま", "おかえり" }));
        }

        /// <summary>区切られた 2 つの会話をまとめられないまま、アプリを閉じて起動すると、2 つの会話が、別々の観察として足される。</summary>
        [Test]
        public async Task SummaryFailed_TwoEnded_Reopen_AddsBothSeparately()
        {
            sandbox.Model.FailSummary(new LlmException(LlmFailureKind.Temporary, "混んでいます。"));
            await sandbox.StartMemorizerAsync();
            await sandbox.JudgeAsync(await TalkFrom1400To1405Async(), false, true);
            await sandbox.JudgeAsync(await TalkFrom1420To1421Async(), false, true);
            sandbox.Model.ReplySummary("星の話をした。");
            sandbox.Model.ReplySummary("帰ってきた話をした。");

            await sandbox.ReopenAsync();
            await sandbox.StartMemorizerAsync();

            var memories = await sandbox.ReadMemoriesAsync();
            Assert.That(memories.Select(memory => memory.Text), Is.EqualTo(new[] { "星の話をした。", "帰ってきた話をした。" }));
            Assert.That(await sandbox.ReadSummarizedTextsAsync(memories[0]), Is.EqualTo(StarTalk));
            Assert.That(await sandbox.ReadSummarizedTextsAsync(memories[1]), Is.EqualTo(new[] { "ただいま", "おかえり" }));
        }

        /// <summary>会話の観察を保存できないと、その会話の発言は、まだ記憶にしていないままで、次の会話が区切られても、まとめを頼まない。</summary>
        [Test]
        public async Task CannotSaveConversation_KeepsUtterancesAndHolds()
        {
            await sandbox.RefuseMemoryRowsAsync();
            sandbox.Model.ReplySummary("星の話をした。");
            await sandbox.StartMemorizerAsync();
            await sandbox.JudgeAsync(await TalkFrom1400To1405Async(), false, true);

            await sandbox.JudgeAsync(await TalkFrom1420To1421Async(), false, true);

            Assert.That(await sandbox.ReadUnsummarizedTextsAsync(), Has.Length.EqualTo(6));
            Assert.That(sandbox.Model.SummaryCalls.Count, Is.EqualTo(1));
            Assert.That(sandbox.Logs, Does.Contain("[Memory] 会話の記憶を保存できなかった（IOException）。"));
        }

        /// <summary>記憶の表がない版 4 のデータベースにあった発言は、区切られないまま残っていても、起動のときに記憶にしない。</summary>
        [Test]
        public async Task UtterancesBeforeMigration_AreNotSummarized()
        {
            await TalkFrom1400To1405Async();
            await sandbox.ReopenAsync(
                "DROP TABLE memories", "DROP TABLE memory_chat_marks", "DROP TABLE conversation_ends",
                "DROP TABLE relationship_summaries", "DROP TABLE reflection_evidence", "DROP TABLE reflection_marks",
                "DROP TABLE goal_revisions", "DROP TABLE goal_revision_evidence", "PRAGMA user_version = 4");

            await sandbox.StartMemorizerAsync();

            Assert.That(await sandbox.ReadMemoriesAsync(), Is.Empty);
            Assert.That(sandbox.Model.SummaryCalls, Is.Empty);
        }

        /// <summary>返事がないか、利用者の発言か、ほかのキャラクターの返事なら、断る。</summary>
        [Test]
        public async Task NoteJudgement_NotOwnReply_IsRefused()
        {
            await sandbox.StartMemorizerAsync();
            var memorizer = sandbox.Memorizer;
            var user = new ChatUtterance(sandbox.Persona.Id, ChatSpeaker.User, "こんにちは", At(16, 14));
            var other = new ChatUtterance(PersonaSamples.Create().Id, ChatSpeaker.Character, "こんにちは。", At(16, 14));

            Assert.Throws<ArgumentNullException>(() => memorizer.NoteJudgement(null, false, true));
            Assert.That(Assert.Throws<ArgumentException>(() => memorizer.NoteJudgement(user, false, true)).ParamName, Is.EqualTo("reply"));
            Assert.That(Assert.Throws<ArgumentException>(() => memorizer.NoteJudgement(other, true, false)).ParamName, Is.EqualTo("reply"));
        }

        /// <summary>2 度は始められない。</summary>
        [Test]
        public async Task Start_Twice_IsRefused()
        {
            await sandbox.StartMemorizerAsync();

            Assert.Throws<InvalidOperationException>(() => sandbox.Memorizer.Start());
        }

        /// <summary>利用者の発言から始めて、14 時から 14 時 5 分まで 4 つ話し、14 時 5 分の返事を返す。</summary>
        UniTask<ChatUtterance> TalkFrom1400To1405Async()
        {
            return sandbox.TalkAsync(
                (StarTalk[0], At(16, 14, 0)), (StarTalk[1], At(16, 14, 1)), (StarTalk[2], At(16, 14, 4)), (StarTalk[3], At(16, 14, 5)));
        }

        /// <summary>14 時 20 分と 14 時 21 分に 1 往復話し、14 時 21 分の返事を返す。</summary>
        UniTask<ChatUtterance> TalkFrom1420To1421Async()
        {
            return sandbox.TalkAsync(("ただいま", At(16, 14, 20)), ("おかえり", At(16, 14, 21)));
        }
    }
}
