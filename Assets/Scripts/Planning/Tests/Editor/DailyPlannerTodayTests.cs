using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Memory;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Planning.Tests.Editor
{
    /// <summary>AI に頼まずに、保存されている今日の計画を探す口を確かめる。</summary>
    public sealed class DailyPlannerTodayTests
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

        /// <summary>今日の計画が保存されていれば、AI を呼ばずに、それを返す。</summary>
        [Test]
        public async Task FindTodayAsync_TodayPlanSaved_ReturnsIt()
        {
            var saved = await sandbox.SaveAsync((At(14, 9), "本を読む"), (At(14, 23), "眠る"));

            var found = await FindTodayAsync(At(14, 15));

            Assert.That((found.PersonaId, found.Date), Is.EqualTo((sandbox.Persona.Id, At(14, 0))));
            Assert.That(ToPairs(found), Is.EqualTo(ToPairs(saved)));
            Assert.That(sandbox.Model.Calls, Is.Empty);
        }

        /// <summary>前の日の計画しか保存されていなければ、AI を呼ばずに、何も保存せずに null を返す。</summary>
        [Test]
        public async Task FindTodayAsync_OnlyPreviousDayPlan_ReturnsNull()
        {
            await sandbox.SaveAsync((At(13, 9), "本を読む"));

            Assert.That(await FindTodayAsync(At(14, 9)), Is.Null);
            Assert.That(sandbox.Model.Calls, Is.Empty);
            Assert.That((await sandbox.FindSavedAsync()).Date, Is.EqualTo(At(13, 0)));
        }

        /// <summary>計画が 1 つも保存されていなければ、null を返す。</summary>
        [Test]
        public async Task FindTodayAsync_NoPlan_ReturnsNull()
        {
            Assert.That(await FindTodayAsync(At(14, 9)), Is.Null);
            Assert.That(sandbox.Model.Calls, Is.Empty);
        }

        /// <summary>午前 4 時より前は前の日の計画を今日の計画とし、ちょうど午前 4 時からは、その日の計画を今日の計画とする。</summary>
        [Test]
        public async Task FindTodayAsync_AroundDayBoundary_UsesFourOClock()
        {
            await sandbox.SaveAsync((At(13, 9), "本を読む"));

            Assert.That((await FindTodayAsync(At(14, 3, 59))).Date, Is.EqualTo(At(13, 0)));
            Assert.That(await FindTodayAsync(At(14, 4)), Is.Null);
        }

        /// <summary>ペルソナがないときと、世界時で渡したときは、引数の誤りとして断る。</summary>
        [Test]
        public async Task FindTodayAsync_InvalidArguments_AreRefused()
        {
            await AsyncAssert.ThrowsAsync<ArgumentNullException>(
                async () => await sandbox.Planner.FindTodayAsync(null, At(14, 9), CancellationToken.None));
            await AsyncAssert.ThrowsAsync<ArgumentException>(
                async () => await FindTodayAsync(DateTime.SpecifyKind(At(14, 9), DateTimeKind.Utc)));
        }

        /// <summary>メインスレッドの外からの頼みは断る。</summary>
        [Test]
        public async Task FindTodayAsync_OutsideMainThread_IsRefused()
        {
            await UniTask.RunOnThreadPool(() => AsyncAssert.ThrowsAsync<InvalidOperationException>(
                async () => await FindTodayAsync(At(14, 9))));
        }

        UniTask<DailyPlan> FindTodayAsync(DateTime now)
        {
            return sandbox.Planner.FindTodayAsync(sandbox.Persona, now, CancellationToken.None);
        }
    }
}
