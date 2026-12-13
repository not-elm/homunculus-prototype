using System;
using System.Linq;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;
using static Hmcs.Planning.Tests.Editor.DecompositionSandbox;

namespace Hmcs.Planning.Tests.Editor
{
    /// <summary>分ける材料が、AI への頼みに入っていることと、頼まれるたびに AI に頼むことを確かめる。</summary>
    public sealed class PlanDecomposerMaterialTests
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

        /// <summary>ペルソナの 8 つの項目、日付と曜日、すべての予定、分ける予定と範囲、行動の識別子と説明が、すべて入る。</summary>
        [Test]
        public async Task DecomposeAsync_MidEntry_SendsEveryMaterial()
        {
            var material = await AskForMaterialAsync(At(13, 10, 20));

            AssertContainsAll(material, "ミナ", "20", "女性", "わたし", "物静か", "星に興味がある", "8時に起きて23時に寝る", "星座を覚える");
            AssertContainsAll(material, "2026年12月13日", "日曜日", "- 09:00 本を読む", "- 12:00 昼食を作る", "- 23:00 眠る");
            AssertContainsAll(material, "# 分ける予定\n本を読む", "始まり: 10:20", "終わり: 12:00");
            AssertContainsAll(material, "- read: 椅子に座って、本を読む。", "- stretch: 立ち上がって、体を伸ばす。", "- sleep: ベッドで眠る。");
        }

        /// <summary>行動は、渡した順に並べて渡す。</summary>
        [Test]
        public async Task DecomposeAsync_Actions_AreSentInGivenOrder()
        {
            var material = await AskForMaterialAsync(At(13, 10, 20));

            var positions = new[] { "- read:", "- stretch:", "- sleep:" }.Select(id => material.IndexOf(id, StringComparison.Ordinal));
            Assert.That(positions, Is.Ordered.Ascending);
        }

        /// <summary>最後の予定では、範囲の終わりが次の日の時刻だと分かるように渡す。</summary>
        [Test]
        public async Task DecomposeAsync_LastEntry_SendsEndAsNextDay()
        {
            var material = await AskForMaterialAsync(At(13, 23, 30));

            AssertContainsAll(material, "# 分ける予定\n眠る", "始まり: 23:30", "終わり: 次の日の 04:00");
        }

        /// <summary>夜中に頼んでも、日付は計画の日付で、範囲の始まりが次の日の時刻だと分かるように渡す。</summary>
        [Test]
        public async Task DecomposeAsync_AfterMidnight_SendsStartAsNextDay()
        {
            var material = await AskForMaterialAsync(At(14, 1, 30));

            AssertContainsAll(material, "2026年12月13日", "始まり: 次の日の 01:30", "終わり: 次の日の 04:00");
        }

        /// <summary>行動は、渡した識別子の中からだけ選ぶように頼む。</summary>
        [Test]
        public async Task DecomposeAsync_Instructions_TellToChooseFromGivenActions()
        {
            await AskForMaterialAsync(At(13, 10, 20));

            var instructions = sandbox.Model.Calls[0].Request.Instructions;
            AssertContainsAll(instructions, "「使える行動」の中からだけ選ぶ", "action_id", "start_time", "HH:mm", "detail");
        }

        /// <summary>求める形の名前は action_steps で、どのオブジェクトも、すべての項目を必須にし、ほかの項目を認めない。</summary>
        [Test]
        public async Task DecomposeAsync_AnswerFormat_IsStrictSchema()
        {
            await AskForMaterialAsync(At(13, 10, 20));

            var format = sandbox.Model.Calls[0].Format;
            var schema = JObject.Parse(format.Schema);
            var item = (JObject)schema.SelectToken("properties.steps.items");
            Assert.That(format.Name, Is.EqualTo("action_steps"));
            Assert.That(((JObject)item["properties"]).Properties().Select(property => property.Name),
                Is.EquivalentTo(new[] { "start_time", "action_id", "detail" }));
            foreach (var target in new[] { schema, item })
            {
                var names = ((JObject)target["properties"]).Properties().Select(property => property.Name);
                Assert.That(target["required"].Values<string>(), Is.EquivalentTo(names));
                Assert.That((bool)target["additionalProperties"], Is.False);
            }
        }

        /// <summary>同じ予定を、時刻を変えてもう一度頼むと、AI に改めて頼み、そのときの時刻からの並びを返す。</summary>
        [Test]
        public async Task DecomposeAsync_SameEntryAgain_AsksModelAgain()
        {
            sandbox.Model.ReplySteps(("09:00", "read", "第 1 章を読む。"));
            sandbox.Model.ReplySteps(("10:20", "stretch", "背伸びをする。"));

            var first = await sandbox.AskAsync(At(13, 9));
            var second = await sandbox.AskAsync(At(13, 10, 20));

            Assert.That(sandbox.Model.Calls.Count, Is.EqualTo(2));
            Assert.That(ToTuples(first), Is.EqualTo(new[] { (At(13, 9), At(13, 12), "read", "第 1 章を読む。") }));
            Assert.That(ToTuples(second), Is.EqualTo(new[] { (At(13, 10, 20), At(13, 12), "stretch", "背伸びをする。") }));
            AssertContainsAll(sandbox.Model.Calls[1].Material, "始まり: 10:20");
        }

        /// <summary>同じ時刻に、同じ予定をもう一度頼んでも、前の結果を使い回さない。</summary>
        [Test]
        public async Task DecomposeAsync_SameTimeAgain_DoesNotReuseResult()
        {
            sandbox.Model.ReplySteps(("09:00", "read", "第 1 章を読む。"));
            sandbox.Model.ReplySteps(("09:00", "stretch", "背伸びをする。"));

            var first = await sandbox.AskAsync(At(13, 9));
            var second = await sandbox.AskAsync(At(13, 9));

            Assert.That(sandbox.Model.Calls.Count, Is.EqualTo(2));
            Assert.That(second, Is.Not.SameAs(first));
            Assert.That(second.Steps[0].Action.Id, Is.EqualTo("stretch"));
        }

        async UniTask<string> AskForMaterialAsync(DateTime now)
        {
            sandbox.Model.ReplySteps(("10:00", "read", "第 1 章を読む。"));
            await sandbox.AskAsync(now);
            return sandbox.Model.Calls.Single().Material;
        }

        static void AssertContainsAll(string text, params string[] expected)
        {
            foreach (var part in expected) Assert.That(text, Does.Contain(part));
        }
    }
}
