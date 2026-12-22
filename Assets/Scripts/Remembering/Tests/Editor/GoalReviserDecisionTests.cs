using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Memory;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Remembering.Tests.Editor
{
    /// <summary>目標を書き換える部品が、AI の答えのとおりに、そのままにするか書き換えて、記録を残し、新しいペルソナを渡すことを確かめる。</summary>
    public sealed class GoalReviserDecisionTests
    {
        const string NewGoal = "月の満ち欠けを調べる";

        MemorySandbox sandbox;
        List<(GoalRevision Revision, Persona Persona)> revised;

        /// <summary>テストごとに、空のデータベースと、ペルソナを保存した、目標を書き換える部品を用意し、書き換えの知らせを集め始める。</summary>
        [SetUp]
        public async Task SetUp()
        {
            sandbox = await MemorySandbox.CreateAsync();
            await sandbox.StartReviserAsync();
            revised = new List<(GoalRevision, Persona)>();
            sandbox.Reviser.Revised += (revision, persona) => revised.Add((revision, persona));
        }

        /// <summary>片付ける。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await sandbox.DisposeAsync();
        }

        /// <summary>
        /// AI がそのままにすると答えると、目標は変わらず、前とあとの目標が同じ記録が、根拠なしで残る。渡したペルソナが返り、知らせは起きない。
        /// </summary>
        [Test]
        public async Task ReviseAsync_Keep_SavesSameGoalRecord()
        {
            await sandbox.SaveReflectionAsync("星の本が面白い", At(15, 20));
            var last = await sandbox.SaveObservationAsync("星座の本を開く", At(15, 21));
            sandbox.Model.ReplyKeepGoal();

            var persona = await sandbox.ReviseAsync(At(16, 0));

            var record = await ReadLatestAsync();
            Assert.That(persona, Is.SameAs(sandbox.Persona));
            Assert.That(
                (record.PlanDate, record.RevisedAt, record.PreviousGoal, record.Goal, record.MemorySeq),
                Is.EqualTo((At(16, 0), sandbox.Now, "星座を覚える", "星座を覚える", last.Seq)));
            Assert.That(await ReadEvidenceAsync(record), Is.Empty);
            Assert.That((await sandbox.FindSavedPersonaAsync()).CurrentGoal, Is.EqualTo("星座を覚える"));
            Assert.That(sandbox.Keeper.Persona, Is.SameAs(sandbox.Persona));
            Assert.That(revised, Is.Empty);
            Assert.That(sandbox.Logs, Does.Contain("[Memory] 目標はそのままにした。"));
        }

        /// <summary>
        /// AI が書き換えると答えると、新しい目標のペルソナが返り、記憶を足す部品のペルソナと、保存されたペルソナの目標が替わる。
        /// 記録の読んだ番号は、材料を読んだときのいちばん大きい番号で、根拠のつながりが残り、知らせが 1 回起き、記憶は増えない。
        /// </summary>
        [Test]
        public async Task ReviseAsync_Change_SavesAndHandsNewPersona()
        {
            var first = await sandbox.SaveReflectionAsync("月を見るのが楽しい", At(15, 20));
            var second = await sandbox.SaveReflectionAsync("月の形が日ごとに違う", At(15, 21));
            var last = await sandbox.SaveObservationAsync("窓の外を見る", At(15, 22));
            sandbox.Model.ReplyGoal(NewGoal, 2, 1);

            var persona = await sandbox.ReviseAsync(At(16, 0));

            var record = await ReadLatestAsync();
            Assert.That(persona.CurrentGoal, Is.EqualTo(NewGoal));
            Assert.That(sandbox.Keeper.Persona, Is.SameAs(persona));
            Assert.That((await sandbox.FindSavedPersonaAsync()).CurrentGoal, Is.EqualTo(NewGoal));
            Assert.That(
                (record.PlanDate, record.RevisedAt, record.PreviousGoal, record.Goal, record.MemorySeq),
                Is.EqualTo((At(16, 0), sandbox.Now, "星座を覚える", NewGoal, last.Seq)));
            Assert.That((await ReadEvidenceAsync(record)).Select(memory => memory.Seq), Is.EqualTo(new[] { first.Seq, second.Seq }));
            Assert.That(revised.Count, Is.EqualTo(1));
            Assert.That(revised[0].Revision.Seq, Is.EqualTo(record.Seq));
            Assert.That(revised[0].Persona, Is.SameAs(persona));
            Assert.That((await sandbox.ReadMemoriesAsync()).Count, Is.EqualTo(3));
        }

        /// <summary>書き換えても、ペルソナの名前、年齢、性別、一人称、先天的な特徴、現在の特徴、ライフスタイルは、書き換える前と同じである。</summary>
        [Test]
        public async Task ReviseAsync_Change_KeepsOtherFields()
        {
            await sandbox.SaveReflectionAsync("月を見るのが楽しい", At(15, 20));
            sandbox.Model.ReplyGoal(NewGoal, 1);
            var before = sandbox.Persona;

            var persona = await sandbox.ReviseAsync(At(16, 0));

            foreach (var after in new[] { persona, await sandbox.FindSavedPersonaAsync() })
            {
                Assert.That(
                    (after.Id, after.Name, after.Age, after.Gender, after.FirstPerson, after.InnateTraits, after.CurrentTraits,
                        after.Lifestyle),
                    Is.EqualTo((before.Id, before.Name, before.Age, before.Gender, before.FirstPerson, before.InnateTraits,
                        before.CurrentTraits, before.Lifestyle)));
            }
        }

        /// <summary>新しい目標が、前後の空白を除くと今の目標と同じなら、そのままにしたものとし、前とあとが同じ記録が残り、知らせは起きない。</summary>
        [Test]
        public async Task ReviseAsync_SameText_IsKept()
        {
            await sandbox.SaveReflectionAsync("星の本が面白い", At(15, 20));
            sandbox.Model.ReplyGoal(" 星座を覚える ", 1);

            var persona = await sandbox.ReviseAsync(At(16, 0));

            var record = await ReadLatestAsync();
            Assert.That(persona, Is.SameAs(sandbox.Persona));
            Assert.That((record.PreviousGoal, record.Goal), Is.EqualTo(("星座を覚える", "星座を覚える")));
            Assert.That(await ReadEvidenceAsync(record), Is.Empty);
            Assert.That(revised, Is.Empty);
        }

        /// <summary>10 件の記憶を渡した頼みに、根拠の番号 3 と 12 が返ると、目標が書き換わり、頼みで 3 番だった記憶への根拠のつながりだけが残る。</summary>
        [Test]
        public async Task ReviseAsync_NumberNotGiven_KeepsOnlyGivenEvidence()
        {
            var reflections = new List<MemoryRecord>();
            for (var i = 0; i < 10; i++) reflections.Add(await sandbox.SaveReflectionAsync($"考え {i}", At(15, 9 + i)));
            sandbox.Model.ReplyGoal(NewGoal, 3, 12);

            var persona = await sandbox.ReviseAsync(At(16, 0));

            var record = await ReadLatestAsync();
            Assert.That(persona.CurrentGoal, Is.EqualTo(NewGoal));
            Assert.That((await ReadEvidenceAsync(record)).Select(memory => memory.Seq), Is.EqualTo(new[] { reflections[2].Seq }));
        }

        UniTask<GoalRevision> ReadLatestAsync()
        {
            return sandbox.GoalRevisions.ReadLatestAsync(sandbox.Persona.Id, CancellationToken.None);
        }

        UniTask<IReadOnlyList<MemoryRecord>> ReadEvidenceAsync(GoalRevision revision)
        {
            return sandbox.GoalRevisions.ReadEvidenceAsync(revision, CancellationToken.None);
        }
    }
}
