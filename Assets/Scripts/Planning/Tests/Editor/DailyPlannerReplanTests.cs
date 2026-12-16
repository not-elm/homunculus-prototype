using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Hmcs.Llm;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Planning.Tests.Editor
{
    /// <summary>今日の計画の、今の時刻より後だけが作り直され、同じ日の計画として残ることを確かめる。</summary>
    public sealed class DailyPlannerReplanTests
    {
        PlanningSandbox sandbox;

        /// <summary>テストごとに、空のデータベースを用意する。</summary>
        [SetUp]
        public async Task SetUp()
        {
            sandbox = await PlanningSandbox.CreateAsync();
        }

        /// <summary>データベースを片付ける。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await sandbox.DisposeAsync();
        }

        /// <summary>昼に作り直すと、前に始まった予定は残り、頼んだ時刻（秒は切り捨てる）からが新しい予定になる。</summary>
        [Test]
        public async Task ReplanAsync_InAfternoon_KeepsEarlierEntriesAndReplacesRest()
        {
            var before = await sandbox.SaveAsync((At(13, 9), "本を読む"), (At(13, 12), "昼食を作る"), (At(13, 15), "散歩する"));
            sandbox.Model.Reply(("13:20", "絵を描く準備をする"), ("16:00", "絵を描く"));

            var plan = await sandbox.ReplanAsync(At(13, 13, 20).AddSeconds(40));

            Assert.That(plan.Date, Is.EqualTo(before.Date));
            Assert.That(ToPairs(plan), Is.EqualTo(new[]
            {
                (At(13, 9), "本を読む"),
                (At(13, 12), "昼食を作る"),
                (At(13, 13, 20), "絵を描く準備をする"),
                (At(13, 16), "絵を描く")
            }));
        }

        /// <summary>最初の予定が遅れて始まる答えでも、新しい予定は、頼んだ時刻に始まる。</summary>
        [Test]
        public async Task ReplanAsync_FirstEntryStartsLate_IsMovedToRequestedTime()
        {
            await sandbox.SaveAsync((At(13, 9), "本を読む"), (At(13, 15), "散歩する"));
            sandbox.Model.Reply(("14:00", "絵を描く"));

            var plan = await sandbox.ReplanAsync(At(13, 13, 20));

            Assert.That(ToPairs(plan), Is.EqualTo(new[] { (At(13, 9), "本を読む"), (At(13, 13, 20), "絵を描く") }));
        }

        /// <summary>予定がちょうど始まる時刻に作り直すと、その予定から置き換わる。</summary>
        [Test]
        public async Task ReplanAsync_AtEntryStart_ReplacesThatEntry()
        {
            await sandbox.SaveAsync((At(13, 9), "本を読む"), (At(13, 12), "昼食を作る"), (At(13, 15), "散歩する"));
            sandbox.Model.Reply(("12:00", "絵を描く"));

            var plan = await sandbox.ReplanAsync(At(13, 12));

            Assert.That(ToPairs(plan), Is.EqualTo(new[] { (At(13, 9), "本を読む"), (At(13, 12), "絵を描く") }));
        }

        /// <summary>夜中に作り直すと、前の日の計画の、その時刻から午前 4 時までが作り直される。</summary>
        [Test]
        public async Task ReplanAsync_AfterMidnight_RemakesPreviousDatePlan()
        {
            await sandbox.SaveAsync((At(13, 9), "本を読む"), (At(13, 23), "眠る"));
            sandbox.Model.Reply(("01:30", "本を読む"), ("03:00", "眠る"));

            var plan = await sandbox.ReplanAsync(At(14, 1, 30));

            Assert.That(plan.Date, Is.EqualTo(At(13, 0)));
            Assert.That(ToPairs(plan), Is.EqualTo(new[]
            {
                (At(13, 9), "本を読む"), (At(13, 23), "眠る"), (At(14, 1, 30), "本を読む"), (At(14, 3), "眠る")
            }));
        }

        /// <summary>残した予定は、作り直す前と同じ時刻と文のままである。答えが前の時刻の予定を返しても、変わらない。</summary>
        [Test]
        public async Task ReplanAsync_KeptEntries_AreUnchanged()
        {
            var before = await sandbox.SaveAsync((At(13, 9), "本を読む"), (At(13, 12), "昼食を作る"), (At(13, 15), "散歩する"));
            sandbox.Model.Reply(("09:00", "絵を描く"), ("13:20", "眠る"));

            var plan = await sandbox.ReplanAsync(At(13, 13, 20));

            Assert.That(ToPairs(plan).Take(2), Is.EqualTo(ToPairs(before).Take(2)));
            Assert.That(ToPairs(plan).Skip(2), Is.EqualTo(new[] { (At(13, 13, 20), "眠る") }));
        }

        /// <summary>作り直した計画は、開き直しても残り、今日の計画を頼むと、AI に頼まずに返る。</summary>
        [Test]
        public async Task ReplanAsync_ThenReopen_ReturnsRemadePlanWithoutAsking()
        {
            await sandbox.SaveAsync((At(13, 9), "本を読む"), (At(13, 15), "散歩する"));
            sandbox.Model.Reply(("13:20", "絵を描く"));
            var remade = await sandbox.ReplanAsync(At(13, 13, 20));

            await sandbox.ReopenAsync();
            var plan = await sandbox.AskAsync(At(13, 14));

            Assert.That(ToPairs(plan), Is.EqualTo(ToPairs(remade)));
            Assert.That(sandbox.Model.Calls, Has.Count.EqualTo(1));
        }

        /// <summary>計画が 1 つもなければ、AI に頼まず、何も保存せずに、作り直さなかったことを返す。</summary>
        [Test]
        public async Task ReplanAsync_NoPlan_ReturnsNullWithoutAsking()
        {
            Assert.That(await sandbox.ReplanAsync(At(13, 10)), Is.Null);

            Assert.That(sandbox.Model.Calls, Is.Empty);
            Assert.That(await sandbox.FindSavedAsync(), Is.Null);
        }

        /// <summary>前の日の計画しかなければ、作り直さず、その計画も変えない。</summary>
        [Test]
        public async Task ReplanAsync_OnlyPreviousDayPlan_ReturnsNullAndLeavesIt()
        {
            var previous = await sandbox.SaveAsync((At(12, 9), "本を読む"));

            Assert.That(await sandbox.ReplanAsync(At(13, 10)), Is.Null);

            Assert.That(sandbox.Model.Calls, Is.Empty);
            Assert.That(ToPairs(await sandbox.FindSavedAsync()), Is.EqualTo(ToPairs(previous)));
        }

        /// <summary>使えない予定は取り除き、残りで作り直す。</summary>
        [Test]
        public async Task ReplanAsync_PartlyUnusableAnswer_UsesOnlyUsableEntries()
        {
            await sandbox.SaveAsync((At(13, 9), "本を読む"), (At(13, 15), "散歩する"));
            sandbox.Model.Reply(("夕方", "夕食を作る"), ("16:00", "絵を描く"), ("18:00", "　"));

            var plan = await sandbox.ReplanAsync(At(13, 13, 20));

            Assert.That(ToPairs(plan), Is.EqualTo(new[] { (At(13, 9), "本を読む"), (At(13, 13, 20), "絵を描く") }));
        }

        /// <summary>使える予定が 1 つもなければ、使えない答えだったと分かる失敗になり、計画は変わらない。</summary>
        [Test]
        public async Task ReplanAsync_NoUsableEntry_FailsAndKeepsPlan()
        {
            var before = await sandbox.SaveAsync((At(13, 9), "本を読む"), (At(13, 15), "散歩する"));
            sandbox.Model.Reply();

            var error = await AsyncAssert.ThrowsAsync<LlmException>(async () => await sandbox.ReplanAsync(At(13, 13, 20)));

            Assert.That(error.Kind, Is.EqualTo(LlmFailureKind.UnusableAnswer));
            Assert.That(ToPairs(await sandbox.FindSavedAsync()), Is.EqualTo(ToPairs(before)));
        }

        /// <summary>AI の失敗は、種類を変えずに返し、頼み直さず、計画を変えない。</summary>
        [Test]
        public async Task ReplanAsync_ModelFails_PassesFailureThroughAndKeepsPlan()
        {
            var before = await sandbox.SaveAsync((At(13, 9), "本を読む"), (At(13, 15), "散歩する"));
            var failure = new LlmException(LlmFailureKind.Temporary, "つながりません。");
            sandbox.Model.Fail(failure);

            var error = await AsyncAssert.ThrowsAsync<LlmException>(async () => await sandbox.ReplanAsync(At(13, 13, 20)));

            Assert.That(error, Is.SameAs(failure));
            Assert.That(sandbox.Model.Calls, Has.Count.EqualTo(1));
            Assert.That(ToPairs(await sandbox.FindSavedAsync()), Is.EqualTo(ToPairs(before)));
        }

        /// <summary>答えが届いても保存できなければ、保存できなかったと知らせ、計画を変えない。</summary>
        [Test]
        public async Task ReplanAsync_CannotSave_FailsAndKeepsPlan()
        {
            var before = await sandbox.SaveAsync((At(13, 9), "本を読む"), (At(13, 15), "散歩する"));
            await sandbox.ExecuteAsync(
                "CREATE TRIGGER refuse BEFORE INSERT ON plan_entries BEGIN SELECT RAISE(ABORT, 'refused'); END");
            sandbox.Model.Reply(("13:20", "絵を描く"));

            await AsyncAssert.ThrowsAsync<IOException>(async () => await sandbox.ReplanAsync(At(13, 13, 20)));

            Assert.That(ToPairs(await sandbox.FindSavedAsync()), Is.EqualTo(ToPairs(before)));
        }

        /// <summary>失敗の知らせに、AI に渡した文と AI の答えを入れない。</summary>
        [Test]
        public async Task ReplanAsync_UnusableAnswer_DoesNotExposeText()
        {
            await sandbox.SaveAsync((At(13, 9), "図鑑を読む"), (At(13, 15), "散歩する"));
            sandbox.Model.ReplyText("AIの答え");

            var error = await AsyncAssert.ThrowsAsync<LlmException>(
                async () => await sandbox.ReplanAsync(At(13, 13, 20), "絵を描く約束をした"));

            foreach (var text in new[] { "AIの答え", "図鑑を読む", "散歩する", "絵を描く約束をした", sandbox.Persona.Name })
            {
                Assert.That(error.ToString(), Does.Not.Contain(text));
            }
        }
    }
}
