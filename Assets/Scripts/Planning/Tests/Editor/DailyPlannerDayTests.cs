using System.Threading;
using System.Threading.Tasks;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Planning.Tests.Editor
{
    /// <summary>1 日の区切りと、計画を作るか、あるものを返すかを確かめる。</summary>
    public sealed class DailyPlannerDayTests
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

        /// <summary>午前 4 時より前に頼むと、前の日の計画になる。</summary>
        [Test]
        public async Task GetOrCreateAsync_BeforeDayBoundary_PlansPreviousDate()
        {
            sandbox.Model.Reply(("03:59", "眠る"));

            var plan = await sandbox.AskAsync(At(14, 3, 59));

            Assert.That(plan.Date, Is.EqualTo(At(13, 0)));
            Assert.That(plan.End, Is.EqualTo(At(14, 4)));
        }

        /// <summary>ちょうど午前 4 時に頼むと、その日の計画になる。</summary>
        [Test]
        public async Task GetOrCreateAsync_AtDayBoundary_PlansThatDate()
        {
            sandbox.Model.Reply(("04:00", "眠る"));

            Assert.That((await sandbox.AskAsync(At(14, 4))).Date, Is.EqualTo(At(14, 0)));
        }

        /// <summary>昼に初めて頼むと、頼んだ時刻から次の午前 4 時までの計画になる。秒は切り捨てる。</summary>
        [Test]
        public async Task GetOrCreateAsync_FirstTimeInAfternoon_PlansFromNow()
        {
            sandbox.Model.Reply(("14:20", "本を読む"), ("01:00", "眠る"));

            var plan = await sandbox.AskAsync(At(13, 14, 20).AddSeconds(45));

            Assert.That(plan.PersonaId, Is.EqualTo(sandbox.Persona.Id));
            Assert.That(plan.End, Is.EqualTo(At(14, 4)));
            Assert.That(ToPairs(plan), Is.EqualTo(new[] { (At(13, 14, 20), "本を読む"), (At(14, 1), "眠る") }));
        }

        /// <summary>作った計画は、データベースを開き直しても残っている。</summary>
        [Test]
        public async Task GetOrCreateAsync_NewPlan_IsSaved()
        {
            sandbox.Model.Reply(("09:00", "本を読む"), ("23:00", "眠る"));
            var plan = await sandbox.AskAsync(At(13, 9));

            await sandbox.ReopenAsync();
            var saved = await sandbox.Plans.FindLatestAsync(sandbox.Persona.Id, plan.Date, CancellationToken.None);

            Assert.That(saved.Date, Is.EqualTo(plan.Date));
            Assert.That(ToPairs(saved), Is.EqualTo(ToPairs(plan)));
        }

        /// <summary>同じ日にアプリを開き直して頼むと、AI を呼ばずに同じ計画を返す。夜中の 3 時台まで同じである。</summary>
        [Test]
        public async Task GetOrCreateAsync_SameDayAfterRestart_ReturnsSamePlan()
        {
            sandbox.Model.Reply(("09:00", "本を読む"), ("23:00", "眠る"));
            var plan = await sandbox.AskAsync(At(13, 9));
            await sandbox.ReopenAsync();

            foreach (var now in new[] { At(13, 18), At(14, 3, 59) })
            {
                Assert.That(ToPairs(await sandbox.AskAsync(now)), Is.EqualTo(ToPairs(plan)));
            }

            Assert.That(sandbox.Model.Calls, Has.Count.EqualTo(1));
        }

        /// <summary>途中でペルソナとできることを変えても、その日の計画は変わらない。</summary>
        [Test]
        public async Task GetOrCreateAsync_PersonaChangedLater_ReturnsSamePlan()
        {
            sandbox.Model.Reply(("09:00", "本を読む"));
            var plan = await sandbox.AskAsync(At(13, 9));
            var changed = PersonaSamples.Create(id: sandbox.Persona.Id, currentGoal: "歌を覚える");

            var later = await sandbox.AskAsync(At(13, 18), changed, new[] { "歌う" });

            Assert.That(ToPairs(later), Is.EqualTo(ToPairs(plan)));
            Assert.That(sandbox.Model.Calls, Has.Count.EqualTo(1));
        }

        /// <summary>日が変わると新しい計画を作り、前の日の計画も残す。</summary>
        [Test]
        public async Task GetOrCreateAsync_NextDay_CreatesNewPlan()
        {
            sandbox.Model.Reply(("09:00", "本を読む"));
            sandbox.Model.Reply(("04:00", "眠る"), ("08:00", "絵を描く"));
            var first = await sandbox.AskAsync(At(13, 9));

            var second = await sandbox.AskAsync(At(14, 4));
            var kept = await sandbox.Plans.FindLatestAsync(sandbox.Persona.Id, At(13, 0), CancellationToken.None);

            Assert.That(ToPairs(second), Is.EqualTo(new[] { (At(14, 4), "眠る"), (At(14, 8), "絵を描く") }));
            Assert.That(ToPairs(kept), Is.EqualTo(ToPairs(first)));
        }

        /// <summary>PC の時計を進めて作った計画があっても、時計を戻せば、その日の計画を返す。</summary>
        [Test]
        public async Task GetOrCreateAsync_ClockMovedBack_ReturnsPlanOfToday()
        {
            sandbox.Model.Reply(("09:00", "本を読む"));
            sandbox.Model.Reply(("09:00", "絵を描く"));
            var today = await sandbox.AskAsync(At(13, 9));
            await sandbox.AskAsync(At(20, 9));

            Assert.That(ToPairs(await sandbox.AskAsync(At(13, 10))), Is.EqualTo(ToPairs(today)));
            Assert.That(sandbox.Model.Calls, Has.Count.EqualTo(2));
        }
    }
}
