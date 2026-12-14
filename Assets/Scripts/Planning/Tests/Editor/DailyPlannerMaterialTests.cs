using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Memory;
using Hmcs.Memory.Tests.Editor;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Planning.Tests.Editor
{
    /// <summary>計画の材料が、AI への頼みに入っていることを確かめる。</summary>
    public sealed class DailyPlannerMaterialTests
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

        /// <summary>ペルソナの 8 つの項目、日付と曜日、範囲、できること、前の日の予定が、すべて入る。</summary>
        [Test]
        public async Task GetOrCreateAsync_WithPreviousPlan_SendsEveryMaterial()
        {
            await SavePlanAsync(Create(sandbox.Persona.Id, (At(12, 10), "星座の本を読む"), (At(13, 1), "ぐっすり眠る")));

            var material = await AskForMaterialAsync(At(13, 9), abilities: new[] { "図鑑を読む", "鼻歌を歌う" });

            AssertContainsAll(material, "ミナ", "20", "女性", "わたし", "物静か", "星に興味がある", "8時に起きて23時に寝る", "星座を覚える");
            AssertContainsAll(material, "2026年12月13日", "日曜日", "始まり: 09:00", "終わり: 次の日の 04:00");
            AssertContainsAll(material, "図鑑を読む", "鼻歌を歌う");
            AssertContainsAll(material, "2026年12月12日", "土曜日", "10:00 星座の本を読む", "次の日の 01:00 ぐっすり眠る");
        }

        /// <summary>夜中に頼むと、始まりが次の日の時刻だと分かるように渡す。</summary>
        [Test]
        public async Task GetOrCreateAsync_AfterMidnight_SendsStartAsNextDay()
        {
            AssertContainsAll(await AskForMaterialAsync(At(14, 1, 30)), "2026年12月13日", "始まり: 次の日の 01:30");
        }

        /// <summary>性別は、4 つとも違う言葉で渡す。</summary>
        /// <param name="gender">ペルソナの性別。</param>
        /// <param name="expected">AI に渡すはずの言葉。</param>
        [TestCase(PersonaGender.Male, "性別: 男性")]
        [TestCase(PersonaGender.Female, "性別: 女性")]
        [TestCase(PersonaGender.Neither, "性別: どちらでもない")]
        [TestCase(PersonaGender.Unknown, "性別: 不明")]
        public async Task GetOrCreateAsync_EveryGender_IsSentAsWord(PersonaGender gender, string expected)
        {
            AssertContainsAll(await AskForMaterialAsync(At(13, 9), PersonaSamples.Create(gender: gender)), expected);
        }

        /// <summary>年齢の不詳と、空の項目は、ないことが分かるように渡す。</summary>
        [Test]
        public async Task GetOrCreateAsync_UnknownAgeAndEmptyText_AreSentAsMissing()
        {
            var persona = PersonaSamples.Create(age: null, currentGoal: "");

            AssertContainsAll(await AskForMaterialAsync(At(13, 9), persona), "年齢: 不詳", "現在の目標: 指定なし");
        }

        /// <summary>何日か空いても、いちばん新しい計画だけを、そのとおりに過ごしたとは限らないという説明と一緒に渡す。</summary>
        [Test]
        public async Task GetOrCreateAsync_AfterSeveralDays_SendsOnlyLatestPlan()
        {
            await SavePlanAsync(Create(sandbox.Persona.Id, (At(8, 9), "古い予定")));
            await SavePlanAsync(Create(sandbox.Persona.Id, (At(10, 9), "新しい予定")));

            var material = await AskForMaterialAsync(At(13, 9));

            AssertContainsAll(material, "2026年12月10日", "新しい予定", "このとおりに過ごしたとは限らない");
            Assert.That(material, Does.Not.Contain("古い予定"));
        }

        /// <summary>前回の計画がなければ、ないことを渡す。ほかのキャラクターの計画は渡さない。</summary>
        [Test]
        public async Task GetOrCreateAsync_OnlyOtherPersonaHasPlan_SendsNoPreviousPlan()
        {
            await SavePlanAsync(Create(Guid.NewGuid(), (At(12, 9), "ほかのキャラクターの予定")));

            var material = await AskForMaterialAsync(At(13, 9));

            Assert.That(material, Does.Contain("# 前回の計画\nなし"));
            Assert.That(material, Does.Not.Contain("ほかのキャラクターの予定"));
        }

        /// <summary>予定の数の目安と、できることだけで組み立てることを、指示に書く。</summary>
        [Test]
        public async Task GetOrCreateAsync_Instructions_StateRules()
        {
            await AskForMaterialAsync(At(13, 9));

            AssertContainsAll(sandbox.Model.Calls[0].Request.Instructions, "5〜8 個", "「できること」だけ");
        }

        /// <summary>求める形は JSON として読め、どのオブジェクトも、すべての項目を必須にし、ほかの項目を認めない。</summary>
        [Test]
        public async Task GetOrCreateAsync_AnswerFormat_IsStrictSchema()
        {
            await AskForMaterialAsync(At(13, 9));

            var schema = JObject.Parse(sandbox.Model.Calls[0].Format.Schema);
            foreach (var target in new[] { schema, (JObject)schema.SelectToken("properties.entries.items") })
            {
                var names = ((JObject)target["properties"]).Properties().Select(property => property.Name);
                Assert.That(target["required"].Values<string>(), Is.EquivalentTo(names));
                Assert.That((bool)target["additionalProperties"], Is.False);
            }
        }

        async UniTask<string> AskForMaterialAsync(DateTime now, Persona persona = null, string[] abilities = null)
        {
            sandbox.Model.Reply(("09:00", "本を読む"));
            await sandbox.AskAsync(now, persona, abilities);
            return sandbox.Model.Calls.Single().Material;
        }

        UniTask SavePlanAsync(DailyPlan plan)
        {
            return sandbox.Plans.SaveAsync(plan, CancellationToken.None);
        }

        static void AssertContainsAll(string text, params string[] expected)
        {
            foreach (var part in expected) Assert.That(text, Does.Contain(part));
        }
    }
}
