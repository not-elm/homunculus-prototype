using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hmcs.Memory;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Remembering.Tests.Editor
{
    /// <summary>キャラクターから話しかけたときの、会話の区切りと、返事がなかった話しかけの記憶を確かめる。</summary>
    public sealed class SpokenConversationTests
    {
        const string BookSpeech = "星座の本、半分まで読めたよ。";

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
        /// 14 時から 14 時 5 分まで話し、区切られないまま、15 時 10 分に話しかけると、14 時 5 分までの会話の観察が 1 件足され、
        /// 話しかけた文は、まだ記憶にしていないままである。
        /// </summary>
        [Test]
        public async Task CloseOpenConversation_BeforeSpeech_SummarizesPreviousConversation()
        {
            sandbox.Model.ReplySummary("星の話をした。");
            await sandbox.StartMemorizerAsync();
            await sandbox.TalkAsync(("星が好き", At(16, 14, 0)), ("いいね", At(16, 14, 5)));

            await sandbox.SpeakAsync(BookSpeech, At(16, 15, 10));

            var memory = (await sandbox.ReadMemoriesAsync()).Single();
            Assert.That((memory.Text, memory.Created), Is.EqualTo(("星の話をした。", At(16, 14, 5))));
            Assert.That(await sandbox.ReadUnsummarizedTextsAsync(), Is.EqualTo(new[] { BookSpeech }));
        }

        /// <summary>
        /// 9 時の話しかけに返事がないまま、11 時にまた話しかけると、9 時に、決まった文の観察が 1 件足される。
        /// まとめは AI に頼まれず、重要度は、ほかの会話の観察と同じように頼まれる。
        /// </summary>
        [Test]
        public async Task SpeakAgain_WithoutAnswer_AddsFixedObservation()
        {
            await sandbox.StartMemorizerAsync();
            await sandbox.SpeakAsync(BookSpeech, At(16, 9));

            await sandbox.SpeakAsync("お茶をいれたよ。", At(16, 11));

            var memory = (await sandbox.ReadMemoriesAsync()).Single();
            Assert.That(
                (memory.Kind, memory.Source, memory.Text, memory.Created),
                Is.EqualTo((MemoryKind.Observation, MemorySource.Conversation, $"利用者に「{BookSpeech}」と話しかけたが、返事はなかった。", At(16, 9))));
            Assert.That(memory.Importance, Is.EqualTo(FakeMemoryModel.DefaultImportance));
            Assert.That(await sandbox.ReadSummarizedTextsAsync(memory), Is.EqualTo(new[] { BookSpeech }));
            Assert.That(sandbox.Model.SummaryCalls, Is.Empty);
        }

        /// <summary>話しかけに返事がないままアプリを閉じて起動すると、起動のあとに、返事がなかったという観察が 1 件足される。</summary>
        [Test]
        public async Task Reopen_WithoutAnswer_AddsFixedObservation()
        {
            await sandbox.StartMemorizerAsync();
            await sandbox.SpeakAsync(BookSpeech, At(16, 9));

            await sandbox.ReopenAsync();
            await sandbox.StartMemorizerAsync();

            var memory = (await sandbox.ReadMemoriesAsync()).Single();
            Assert.That((memory.Text, memory.Created), Is.EqualTo(($"利用者に「{BookSpeech}」と話しかけたが、返事はなかった。", At(16, 9))));
            Assert.That(sandbox.Model.SummaryCalls, Is.Empty);
        }

        /// <summary>区切れないまま 2 回話しかけて、どちらにも返事がなければ、1 件の観察に、2 つの文が並ぶ。</summary>
        [Test]
        public async Task TwoSpeechesInOneConversation_AreListedTogether()
        {
            await sandbox.AppendSpeechAsync(BookSpeech, At(16, 9));
            await sandbox.AppendSpeechAsync("お茶をいれたよ。", At(16, 11));

            await sandbox.StartMemorizerAsync();

            var memory = (await sandbox.ReadMemoriesAsync()).Single();
            Assert.That(
                (memory.Text, memory.Created),
                Is.EqualTo(($"利用者に「{BookSpeech}」「お茶をいれたよ。」と話しかけたが、返事はなかった。", At(16, 11))));
        }

        /// <summary>
        /// 10 時に話しかけ、12 時に利用者が答え、返事のあとの判断が、会話が終わったと答えると、
        /// 話しかけから返事までをまとめた観察が 1 件足される。
        /// </summary>
        [Test]
        public async Task Answered_SummarizesFromSpeech()
        {
            sandbox.Model.ReplySummary("本の話をした。");
            await sandbox.StartMemorizerAsync();
            await sandbox.SpeakAsync(BookSpeech, At(16, 10));
            var reply = await sandbox.TalkAsync(("どうだった？", At(16, 12)), ("面白かったよ", At(16, 12, 1)));

            await sandbox.JudgeAsync(reply, false, true);

            var memory = (await sandbox.ReadMemoriesAsync()).Single();
            Assert.That((memory.Text, memory.Created), Is.EqualTo(("本の話をした。", At(16, 12, 1))));
            Assert.That(await sandbox.ReadSummarizedTextsAsync(memory), Is.EqualTo(new[] { BookSpeech, "どうだった？", "面白かったよ" }));
        }

        /// <summary>10 時に話しかけ、12 時に利用者が別の話を始めたと判断されると、10 時の話しかけだけが、返事がなかった観察になる。</summary>
        [Test]
        public async Task AnotherTopic_LeavesSpeechAsUnanswered()
        {
            await sandbox.StartMemorizerAsync();
            await sandbox.SpeakAsync(BookSpeech, At(16, 10));
            var reply = await sandbox.TalkAsync(("明日は雨かな", At(16, 12)), ("晴れるといいね", At(16, 12, 1)));

            await sandbox.JudgeAsync(reply, true, false);

            var memory = (await sandbox.ReadMemoriesAsync()).Single();
            Assert.That((memory.Text, memory.Created), Is.EqualTo(($"利用者に「{BookSpeech}」と話しかけたが、返事はなかった。", At(16, 10))));
            Assert.That(await sandbox.ReadUnsummarizedTextsAsync(), Is.EqualTo(new[] { "明日は雨かな", "晴れるといいね" }));
        }

        /// <summary>区切りを保存できなくても、例外は起きず、話しかけを続けられる。ログには種類だけが出る。</summary>
        [Test]
        public async Task CloseOpenConversation_CannotSave_DoesNotThrow()
        {
            await sandbox.StartMemorizerAsync();
            await sandbox.TalkAsync(("星が好き", At(16, 14, 0)), ("いいね", At(16, 14, 5)));
            await sandbox.ExecuteAsync("DROP TABLE conversation_ends");

            await sandbox.Memorizer.CloseOpenConversationAsync(CancellationToken.None);

            Assert.That(sandbox.Logs, Does.Contain("[Memory] 話しかける前の会話を閉じられなかった（IOException）。"));
        }
    }
}
