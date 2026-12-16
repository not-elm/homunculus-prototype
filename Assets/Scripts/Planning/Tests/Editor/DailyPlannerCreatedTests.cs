using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Planning.Tests.Editor
{
    /// <summary>計画を新しく作って保存できたときにだけ、作ったことが知らされることを確かめる。</summary>
    public sealed class DailyPlannerCreatedTests
    {
        readonly List<DailyPlan> created = new List<DailyPlan>();

        PlanningSandbox sandbox;

        /// <summary>テストごとに、空のデータベースを用意し、知らせを集め始める。</summary>
        [SetUp]
        public async Task SetUp()
        {
            created.Clear();
            sandbox = await PlanningSandbox.CreateAsync();
            sandbox.Planner.PlanCreated += created.Add;
        }

        /// <summary>データベースを片付ける。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await sandbox.DisposeAsync();
        }

        /// <summary>新しく作って保存できたら、その計画と一緒に、1 回だけ知らされる。</summary>
        [Test]
        public async Task GetOrCreateAsync_NewPlan_RaisesPlanCreatedOnce()
        {
            sandbox.Model.Reply(("09:00", "本を読む"), ("23:00", "眠る"));

            var plan = await sandbox.AskAsync(At(13, 9));

            Assert.That(created, Is.EqualTo(new[] { plan }));
        }

        /// <summary>保存されていた計画を返したときは、知らされない。</summary>
        [Test]
        public async Task GetOrCreateAsync_SavedPlan_DoesNotRaisePlanCreated()
        {
            await sandbox.SaveAsync((At(13, 9), "本を読む"));

            await sandbox.AskAsync(At(13, 10));

            Assert.That(created, Is.Empty);
        }

        /// <summary>作るのに失敗したときは、知らされない。</summary>
        [Test]
        public async Task GetOrCreateAsync_ModelFails_DoesNotRaisePlanCreated()
        {
            sandbox.Model.Fail(new LlmException(LlmFailureKind.Temporary, "つながりません。"));

            await AsyncAssert.ThrowsAsync<LlmException>(async () => await sandbox.AskAsync(At(13, 9)));

            Assert.That(created, Is.Empty);
        }

        /// <summary>保存できなかったときは、知らされない。</summary>
        [Test]
        public async Task GetOrCreateAsync_CannotSave_DoesNotRaisePlanCreated()
        {
            await sandbox.ExecuteAsync(
                "CREATE TRIGGER refuse BEFORE INSERT ON plan_entries BEGIN SELECT RAISE(ABORT, 'refused'); END");
            sandbox.Model.Reply(("09:00", "本を読む"));

            await AsyncAssert.ThrowsAsync<IOException>(async () => await sandbox.AskAsync(At(13, 9)));

            Assert.That(created, Is.Empty);
        }

        /// <summary>作り直したときは、知らされない。</summary>
        [Test]
        public async Task ReplanAsync_RemadePlan_DoesNotRaisePlanCreated()
        {
            await sandbox.SaveAsync((At(13, 9), "本を読む"), (At(13, 15), "散歩する"));
            sandbox.Model.Reply(("13:20", "眠る"));

            await sandbox.ReplanAsync(At(13, 13, 20));

            Assert.That(created, Is.Empty);
        }
    }
}
