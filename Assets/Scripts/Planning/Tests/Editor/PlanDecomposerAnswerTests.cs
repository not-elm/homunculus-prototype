using System.Threading.Tasks;
using Hmcs.Llm;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;
using static Hmcs.Planning.Tests.Editor.DecompositionSandbox;

namespace Hmcs.Planning.Tests.Editor
{
    /// <summary>AI の答えのうち、使えない行動を取り除くことを確かめる。</summary>
    public sealed class PlanDecomposerAnswerTests
    {
        DecompositionSandbox sandbox;

        /// <summary>テストごとに、計画と行動を用意する。</summary>
        [SetUp]
        public void SetUp()
        {
            sandbox = new DecompositionSandbox();
        }

        /// <summary>作った行動を片付ける。</summary>
        [TearDown]
        public void TearDown()
        {
            sandbox.Dispose();
        }

        /// <summary>使えない行動が混じっていても、使える行動だけで並びを作り、範囲の終わりまで続ける。</summary>
        [Test]
        public async Task DecomposeAsync_PartlyUnusableAnswer_KeepsOnlyUsableSteps()
        {
            sandbox.Model.ReplyText(@"{""steps"":[
{""start_time"":""10:10"",""action_id"":""dance"",""detail"":""踊る。""},
{""start_time"":""昼ごろ"",""action_id"":""read"",""detail"":""読む。""},
{""start_time"":""24:00"",""action_id"":""read"",""detail"":""読む。""},
{""start_time"":""13:00"",""action_id"":""read"",""detail"":""読む。""},
{""start_time"":""12:00"",""action_id"":""read"",""detail"":""読む。""},
{""start_time"":""03:00"",""action_id"":""sleep"",""detail"":""眠る。""},
{""start_time"":""10:30"",""action_id"":""read"",""detail"":""　""},
{""start_time"":""10:40"",""action_id"":""read"",""detail"":""""},
{""start_time"":""10:50"",""action_id"":""read"",""detail"":""読む\ud83d""},
{""start_time"":""11:00"",""action_id"":""read"",""detail"":7},
{""start_time"":1100,""action_id"":""read"",""detail"":""読む。""},
{""start_time"":""11:10"",""action_id"":7,""detail"":""読む。""},
{""start_time"":""11:20"",""detail"":""読む。""},
""読む。"",
{""start_time"":""10:00"",""action_id"":""read"",""detail"":""第 1 章を読む。""}]}");

            var schedule = await sandbox.AskAsync(At(13, 10));

            Assert.That(ToTuples(schedule), Is.EqualTo(new[] { (At(13, 10), At(13, 12), "read", "第 1 章を読む。") }));
        }

        /// <summary>識別子は、大文字と小文字、前後の空白まで同じものだけを使う。</summary>
        /// <param name="answeredId">AI が答える、登録された行動とは少し違う識別子。</param>
        [TestCase("Stretch")]
        [TestCase("STRETCH")]
        [TestCase(" stretch")]
        [TestCase("stretch ")]
        [TestCase("立ち上がって、体を伸ばす。")]
        public async Task DecomposeAsync_ActionIdNotExactlySame_IsRemoved(string answeredId)
        {
            sandbox.Model.ReplySteps(("10:00", "read", "第 1 章を読む。"), ("11:00", answeredId, "背伸びをする。"));

            var schedule = await sandbox.AskAsync(At(13, 10));

            Assert.That(ToTuples(schedule), Is.EqualTo(new[] { (At(13, 10), At(13, 12), "read", "第 1 章を読む。") }));
        }

        /// <summary>取り除いた行動の分は、前の行動が続き、隙間は空かない。</summary>
        [Test]
        public async Task DecomposeAsync_RemovedStepInMiddle_PreviousStepContinues()
        {
            sandbox.Model.ReplySteps(("10:00", "read", "第 1 章を読む。"), ("10:30", "dance", "踊る。"), ("11:00", "stretch", "背伸びをする。"));

            var schedule = await sandbox.AskAsync(At(13, 10));

            Assert.That(ToTuples(schedule), Is.EqualTo(new[]
            {
                (At(13, 10), At(13, 11), "read", "第 1 章を読む。"),
                (At(13, 11), At(13, 12), "stretch", "背伸びをする。")
            }));
        }

        /// <summary>日付の形をした文も、具体的にすることの文として、変わらずに残る。</summary>
        [Test]
        public async Task DecomposeAsync_DetailLooksLikeDate_IsKeptAsText()
        {
            sandbox.Model.ReplySteps(("10:00", "read", "2026-12-13T09:00:00+09:00"));

            var schedule = await sandbox.AskAsync(At(13, 10));

            Assert.That(schedule.Steps[0].Detail, Is.EqualTo("2026-12-13T09:00:00+09:00"));
        }

        /// <summary>次の日にかかる範囲では、0 時を過ぎた時刻を、次の日の時刻として読む。</summary>
        [Test]
        public async Task DecomposeAsync_RangeOverMidnight_ReadsEarlyHoursAsNextDay()
        {
            sandbox.Model.ReplySteps(("23:30", "stretch", "寝る前に体を伸ばす。"), ("00:10", "sleep", "ぐっすり眠る。"), ("04:00", "read", "朝の本を読む。"));

            var schedule = await sandbox.AskAsync(At(13, 23, 30));

            Assert.That(ToTuples(schedule), Is.EqualTo(new[]
            {
                (At(13, 23, 30), At(14, 0, 10), "stretch", "寝る前に体を伸ばす。"),
                (At(14, 0, 10), At(14, 4), "sleep", "ぐっすり眠る。")
            }));
        }

        /// <summary>使える行動が 1 つもない答えは、使えない答えだったと分かる失敗にする。使った量も知らせる。</summary>
        /// <param name="answer">使える行動のない答えの文。</param>
        [TestCase(@"{""steps"":[]}")]
        [TestCase(@"{""steps"":[{""start_time"":""10:00"",""action_id"":""ひみつ"",""detail"":""ひみつ""}]}")]
        [TestCase(@"{""steps"":[{""start_time"":""12:00"",""action_id"":""read"",""detail"":""ひみつ""}]}")]
        [TestCase(@"{""steps"":""ひみつ""}")]
        [TestCase(@"{""entries"":[{""start_time"":""10:00"",""activity"":""ひみつ""}]}")]
        [TestCase(@"[""ひみつ""]")]
        [TestCase("ひみつ")]
        public async Task DecomposeAsync_NoUsableStep_Fails(string answer)
        {
            var usage = new TokenUsage(100, 20);
            sandbox.Model.ReplyText(answer, usage);

            var error = await AsyncAssert.ThrowsAsync<LlmException>(async () => await sandbox.AskAsync(At(13, 10)));

            Assert.That(error.Kind, Is.EqualTo(LlmFailureKind.UnusableAnswer));
            Assert.That(error.Usage, Is.SameAs(usage));
            Assert.That(error.ToString(), Does.Not.Contain("ひみつ"));
        }
    }
}
