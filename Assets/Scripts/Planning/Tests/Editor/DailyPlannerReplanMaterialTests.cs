using System;
using System.Linq;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Planning.Tests.Editor
{
    /// <summary>作り直しの材料と指示が、AI への頼みに入っていることを確かめる。</summary>
    public sealed class DailyPlannerReplanMaterialTests
    {
        PlanningSandbox sandbox;

        string Instructions => sandbox.Model.Calls.Last().Request.Instructions;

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

        /// <summary>ペルソナの 8 つの項目、日付と曜日、範囲、できること、ここまでの予定、これからの予定が、すべて入る。</summary>
        [Test]
        public async Task ReplanAsync_PlanWithThreeEntries_SendsEveryMaterial()
        {
            await sandbox.SaveAsync((At(13, 9), "星座の本を読む"), (At(13, 12), "昼食を作る"), (At(13, 15), "近所を散歩する"));

            var material = await ReplanForMaterialAsync(At(13, 13, 20), abilities: new[] { "図鑑を読む", "鼻歌を歌う" });

            AssertContainsAll(material, "ミナ", "年齢: 20", "女性", "わたし", "物静か", "星に興味がある", "8時に起きて23時に寝る", "星座を覚える");
            AssertContainsAll(material, "2026年12月13日", "日曜日", "始まり: 13:20", "終わり: 次の日の 04:00");
            AssertContainsAll(material, "図鑑を読む", "鼻歌を歌う");
            AssertContainsAll(
                material,
                "# 今日のここまでの予定\n- 09:00 星座の本を読む\n- 12:00 昼食を作る",
                "# 今日のこれからの予定（作り直す前）\n- 15:00 近所を散歩する");
        }

        /// <summary>これからの予定がなければ、ないことを渡す。</summary>
        [Test]
        public async Task ReplanAsync_NoLaterEntry_SendsNone()
        {
            await sandbox.SaveAsync((At(13, 9), "本を読む"), (At(13, 22), "眠る"));

            var material = await ReplanForMaterialAsync(At(13, 23));

            Assert.That(material, Does.Contain("# 今日のこれからの予定（作り直す前）\nなし"));
        }

        /// <summary>ここまでの予定がなければ、ないことを渡す。</summary>
        [Test]
        public async Task ReplanAsync_NoEarlierEntry_SendsNone()
        {
            await sandbox.SaveAsync((At(13, 9), "本を読む"), (At(13, 22), "眠る"));

            var material = await ReplanForMaterialAsync(At(13, 9));

            Assert.That(material, Does.Contain("# 今日のここまでの予定\nなし"));
        }

        /// <summary>夜中に始まる予定は、次の日の時刻だと分かるように渡す。</summary>
        [Test]
        public async Task ReplanAsync_EntryAfterMidnight_IsSentAsNextDay()
        {
            await sandbox.SaveAsync((At(13, 9), "本を読む"), (At(14, 1), "眠る"));

            var material = await ReplanForMaterialAsync(At(13, 13, 20));

            Assert.That(material, Does.Contain("- 次の日の 01:00 眠る"));
        }

        /// <summary>理由があれば、理由を渡し、変える理由のない予定は残すよう頼む。</summary>
        [Test]
        public async Task ReplanAsync_WithReason_SendsReasonAndAsksToKeepOthers()
        {
            await sandbox.SaveAsync((At(13, 9), "本を読む"), (At(13, 15), "散歩する"));

            var material = await ReplanForMaterialAsync(At(13, 13, 20), "利用者と 16:00 から一緒に絵を描く約束をした");

            Assert.That(material, Does.Contain("# 作り直す理由\n利用者と 16:00 から一緒に絵を描く約束をした"));
            AssertContainsAll(Instructions, "「作り直す理由」に合うように", "変える理由のない予定は、時刻もすることも、そのまま残す");
            Assert.That(Instructions, Does.Not.Contain("違う過ごし方"));
        }

        /// <summary>理由がなければ、利用者に頼まれて考え直すことを渡し、作り直す前とは違う予定にするよう頼む。</summary>
        /// <param name="reason">理由なしとして扱う値。</param>
        [TestCase(null)]
        [TestCase("")]
        [TestCase(" 　\n")]
        public async Task ReplanAsync_WithoutReason_AsksForDifferentPlan(string reason)
        {
            await sandbox.SaveAsync((At(13, 9), "本を読む"), (At(13, 15), "散歩する"));

            var material = await ReplanForMaterialAsync(At(13, 13, 20), reason);

            Assert.That(material, Does.Contain("# 作り直す理由\n利用者に、これからの計画を考え直すよう頼まれた。"));
            AssertContainsAll(Instructions, "とは違う過ごし方を考える", "利用者との約束だと分かる予定は、時刻もすることも、そのまま残す");
            Assert.That(Instructions, Does.Not.Contain("「作り直す理由」に合うように"));
        }

        /// <summary>どちらのときも、ここまでの予定は変えず、最初の予定を範囲の始まりにし、できることだけで組み立てるよう頼む。</summary>
        /// <param name="reason">作り直す理由。</param>
        [TestCase(null)]
        [TestCase("絵を描く約束をした")]
        public async Task ReplanAsync_Instructions_StateRules(string reason)
        {
            await sandbox.SaveAsync((At(13, 9), "本を読む"), (At(13, 15), "散歩する"));

            await ReplanForMaterialAsync(At(13, 13, 20), reason);

            AssertContainsAll(
                Instructions,
                "今日の計画の作り直し",
                "「今日のここまでの予定」は変えない。答えにも入れない。",
                "最初の予定は、範囲の始まりの時刻にする。",
                "「できること」だけ",
                "HH:mm");
        }

        /// <summary>求める答えの形は、計画を作るときと同じである。</summary>
        [Test]
        public async Task ReplanAsync_AnswerFormat_IsSameAsCreation()
        {
            sandbox.Model.Reply(("09:00", "本を読む"));
            await sandbox.AskAsync(At(13, 9));

            await ReplanForMaterialAsync(At(13, 13, 20));

            Assert.That(sandbox.Model.Calls[1].Format.Name, Is.EqualTo(sandbox.Model.Calls[0].Format.Name));
            Assert.That(sandbox.Model.Calls[1].Format.Schema, Is.EqualTo(sandbox.Model.Calls[0].Format.Schema));
        }

        async UniTask<string> ReplanForMaterialAsync(DateTime now, string reason = null, string[] abilities = null)
        {
            sandbox.Model.Reply(("13:20", "本を読む"));
            await sandbox.ReplanAsync(now, reason, abilities: abilities);
            return sandbox.Model.Calls.Last().Material;
        }

        static void AssertContainsAll(string text, params string[] expected)
        {
            foreach (var part in expected) Assert.That(text, Does.Contain(part));
        }
    }
}
