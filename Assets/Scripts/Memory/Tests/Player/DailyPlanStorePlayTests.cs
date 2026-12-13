using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Memory.Sqlite;
using NUnit.Framework;
using UnityEngine;

namespace Hmcs.Memory.Tests.Player
{
    /// <summary>再生中と、ビルドしたプレイヤーの中で、計画を保存できることを確かめる。</summary>
    public sealed class DailyPlanStorePlayTests
    {
        string folder;

        /// <summary>テストごとに、空のフォルダを用意する。</summary>
        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Application.temporaryCachePath, "Hmcs.Memory.Tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
        }

        /// <summary>フォルダを、中身ごと消す。</summary>
        [TearDown]
        public void TearDown()
        {
            Directory.Delete(folder, true);
        }

        /// <summary>予定が、開き直しても同じ時刻と文で戻る。</summary>
        [Test]
        public async Task SaveAsync_Plan_SurvivesReopen()
        {
            var plan = new DailyPlan(Guid.NewGuid(), new DateTime(2026, 12, 13), new[]
            {
                new PlanEntry(new DateTime(2026, 12, 13, 9, 0, 0), "本を読む📚\n感想を書く"),
                new PlanEntry(new DateTime(2026, 12, 14, 1, 30, 0), "眠る")
            });
            await using (var database = await OpenAsync()) await database.DailyPlans.SaveAsync(plan, CancellationToken.None);

            await using var reopened = await OpenAsync();
            var loaded = await reopened.DailyPlans.FindLatestAsync(plan.PersonaId, plan.Date, CancellationToken.None);

            Assert.That(loaded.Date, Is.EqualTo(plan.Date));
            Assert.That(loaded.Entries.Select(entry => entry.Start), Is.EqualTo(plan.Entries.Select(entry => entry.Start)));
            Assert.That(
                loaded.Entries.Select(entry => entry.Activity), Is.EqualTo(plan.Entries.Select(entry => entry.Activity)));
        }

        async UniTask<MemoryDatabase> OpenAsync()
        {
            return await MemoryDatabase.OpenAsync(Path.Combine(folder, "memory.db"), CancellationToken.None);
        }
    }
}
