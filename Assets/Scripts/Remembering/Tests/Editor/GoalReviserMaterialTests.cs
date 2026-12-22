using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Memory;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Remembering.Tests.Editor
{
    /// <summary>目標を書き換える部品が、書き換えないときに何も頼まないことと、頼みに渡す記憶の集め方を確かめる。</summary>
    public sealed class GoalReviserMaterialTests
    {
        const string NothingNewLog = "[Memory] 新しい記憶がないので、目標を書き換えなかった。";

        MemorySandbox sandbox;

        /// <summary>テストごとに、空のデータベースと、ペルソナを保存した、目標を書き換える部品を用意する。</summary>
        [SetUp]
        public async Task SetUp()
        {
            sandbox = await MemorySandbox.CreateAsync();
            await sandbox.StartReviserAsync();
        }

        /// <summary>片付ける。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await sandbox.DisposeAsync();
        }

        /// <summary>
        /// 今日の書き換えの記録を残したあとに起動し直し、記憶が増えていても、同じ日の書き換えを頼むと、埋め込みも書き換えも頼まずに、
        /// 渡したペルソナを返す。
        /// </summary>
        [Test]
        public async Task ReviseAsync_TodayRecorded_ReturnsGivenPersonaWithoutAsking()
        {
            await sandbox.SaveReflectionAsync("星の本が面白い", At(15, 20));
            await sandbox.ReviseAsync(At(16, 0));
            await sandbox.ReopenAsync();
            await sandbox.StartReviserAsync();
            await sandbox.SaveReflectionAsync("月も見てみたい", At(16, 9));
            var embeddings = sandbox.Embedder.Requests.Count;

            var persona = await sandbox.ReviseAsync(At(16, 0));

            Assert.That(persona, Is.SameAs(sandbox.Keeper.Persona));
            Assert.That(sandbox.Model.GoalCalls.Count, Is.EqualTo(1));
            Assert.That(sandbox.Embedder.Requests.Count, Is.EqualTo(embeddings));
        }

        /// <summary>前回の書き換えのあとに記憶が増えていなければ、埋め込みも書き換えも頼まず、記録を残さず、そうとログに出す。</summary>
        [Test]
        public async Task ReviseAsync_NoMemorySinceLastRevision_AsksNothing()
        {
            await sandbox.SaveReflectionAsync("星の本が面白い", At(15, 20));
            await sandbox.ReviseAsync(At(16, 0));
            var embeddings = sandbox.Embedder.Requests.Count;

            var persona = await sandbox.ReviseAsync(At(17, 0));

            Assert.That(persona, Is.SameAs(sandbox.Keeper.Persona));
            Assert.That(sandbox.Model.GoalCalls.Count, Is.EqualTo(1));
            Assert.That(sandbox.Embedder.Requests.Count, Is.EqualTo(embeddings));
            Assert.That((await ReadLatestAsync()).PlanDate, Is.EqualTo(At(16, 0)));
            Assert.That(sandbox.Logs, Does.Contain(NothingNewLog));
        }

        /// <summary>記憶が 1 件もなければ、何も頼まず、記録を残さず、渡したペルソナを返す。</summary>
        [Test]
        public async Task ReviseAsync_NoMemory_AsksNothing()
        {
            var persona = await sandbox.ReviseAsync(At(16, 0));

            Assert.That(persona, Is.SameAs(sandbox.Persona));
            Assert.That(sandbox.Model.GoalCalls, Is.Empty);
            Assert.That(sandbox.Embedder.Requests, Is.Empty);
            Assert.That(await ReadLatestAsync(), Is.Null);
            Assert.That(sandbox.Logs, Does.Contain(NothingNewLog));
        }

        /// <summary>
        /// 前回より後の内省が 4 件あり、今の目標で選んだ 15 件のうち 2 件がその内省なら、書き換えの頼みに、人物像と今日の日付と、
        /// 重なりを除いた 17 件の記憶が、作った時刻の古い順に、1 から番号を付けて入る。目標の埋め込みの頼みは、目標の文だけの 1 回である。
        /// </summary>
        [Test]
        public async Task ReviseAsync_ReflectionsAndSelected_AsksWithMergedMemories()
        {
            await sandbox.SaveFilledObservationsAsync(13, 5);
            await sandbox.SaveFilledReflectionAsync("考え A", At(15, 3));
            await sandbox.SaveReflectionAsync("考え B", At(15, 4));
            await sandbox.SaveFilledReflectionAsync("考え C", At(15, 5));
            await sandbox.SaveReflectionAsync("考え D", At(15, 6));

            await sandbox.ReviseAsync(At(16, 0));

            var request = sandbox.Model.GoalCalls.Single();
            var expected = Enumerable.Range(0, 13).Select(i => $"12/15 {i / 6:00}:{i % 6 * 10:00} 始めたこと: 行動 {i}")
                .Concat(new[] { "12/15 03:00 考えたこと: 考え A", "12/15 04:00 考えたこと: 考え B" })
                .Concat(new[] { "12/15 05:00 考えたこと: 考え C", "12/15 06:00 考えたこと: 考え D" })
                .Select((line, index) => $"{index + 1}. {line}");
            Assert.That(FakeMemoryModel.NumberedLinesOf(request), Is.EqualTo(expected));
            Assert.That(request.Messages[0].Text, Does.Contain($"名前: {sandbox.Persona.Name}"));
            Assert.That(request.Messages[0].Text, Does.Contain("# 今日\n2026年12月16日"));
            Assert.That(sandbox.Embedder.Requests, Is.EqualTo(new[] { new[] { sandbox.Persona.CurrentGoal } }));
        }

        /// <summary>前回より後の内省が 40 件あれば、書き換えの頼みには、そのうち新しく足したほうから 30 件が入る。</summary>
        [Test]
        public async Task ReviseAsync_ManyReflections_AsksWithNewestThirty()
        {
            for (var i = 0; i < 40; i++) await sandbox.SaveReflectionAsync($"考え {i}", At(15, 0).AddMinutes(i * 10));

            await sandbox.ReviseAsync(At(16, 0));

            var lines = FakeMemoryModel.NumberedLinesOf(sandbox.Model.GoalCalls.Single());
            Assert.That(lines.Select(TextOf), Is.EqualTo(Enumerable.Range(10, 30).Select(i => $"考え {i}")));
        }

        /// <summary>前回の書き換えより前に足され、今の目標でも選ばれない内省は、書き換えの頼みに入らない。</summary>
        [Test]
        public async Task ReviseAsync_ReflectionBeforeLastRevision_IsNotAsked()
        {
            await sandbox.SaveReflectionAsync("古い考え", At(15, 20));
            await sandbox.ReviseAsync(At(16, 0));
            await sandbox.SaveReflectionAsync("新しい考え", At(16, 9));

            await sandbox.ReviseAsync(At(17, 0));

            var lines = FakeMemoryModel.NumberedLinesOf(sandbox.Model.GoalCalls[1]);
            Assert.That(lines.Select(TextOf), Is.EqualTo(new[] { "新しい考え" }));
        }

        /// <summary>書き換えの記録がないキャラクターでは、最初に足した内省も、前回より後のものとして頼みに入る。</summary>
        [Test]
        public async Task ReviseAsync_NoRecordYet_TakesEveryReflection()
        {
            var first = await sandbox.SaveReflectionAsync("最初の考え", At(15, 1));
            await sandbox.SaveReflectionAsync("次の考え", At(15, 2));

            await sandbox.ReviseAsync(At(16, 0));

            Assert.That(first.Seq, Is.EqualTo(1));
            var lines = FakeMemoryModel.NumberedLinesOf(sandbox.Model.GoalCalls.Single());
            Assert.That(lines.Select(TextOf), Is.EqualTo(new[] { "最初の考え", "次の考え" }));
        }

        /// <summary>今の目標が空なら、目標の埋め込みを頼まず、書き換えの頼みには、前回より後の内省だけが入る。</summary>
        [Test]
        public async Task ReviseAsync_EmptyGoal_AsksWithReflectionsOnly()
        {
            sandbox.Keeper.UsePersona(PersonaSamples.Create(sandbox.Persona.Id, currentGoal: ""));
            await sandbox.SaveFilledObservationsAsync(5, 5);
            for (var i = 0; i < 3; i++) await sandbox.SaveFilledReflectionAsync($"考え {i}", At(15, 9 + i));

            await sandbox.ReviseAsync(At(16, 0));

            var lines = FakeMemoryModel.NumberedLinesOf(sandbox.Model.GoalCalls.Single());
            Assert.That(lines.Select(TextOf), Is.EqualTo(new[] { "考え 0", "考え 1", "考え 2" }));
            Assert.That(sandbox.Embedder.Requests, Is.Empty);
        }

        /// <summary>前回より後の記憶があっても、内省も、今の目標で選べる記憶もなければ、書き換えを頼まず、記録を残さない。</summary>
        [Test]
        public async Task ReviseAsync_NoMaterial_AsksNothingAndKeepsNoRecord()
        {
            await sandbox.SaveObservationAsync("星座の本を開く", At(15, 9));

            var persona = await sandbox.ReviseAsync(At(16, 0));

            Assert.That(persona, Is.SameAs(sandbox.Persona));
            Assert.That(sandbox.Model.GoalCalls, Is.Empty);
            Assert.That(await ReadLatestAsync(), Is.Null);
            Assert.That(sandbox.Logs, Does.Contain(NothingNewLog));
        }

        /// <summary>番号の付いた記憶の行から、記憶の文だけを取り出す。</summary>
        /// <param name="line">「番号. 日付 時刻 種類: 文」の行。</param>
        static string TextOf(string line)
        {
            return line.Substring(line.IndexOf(": ", StringComparison.Ordinal) + 2);
        }

        UniTask<GoalRevision> ReadLatestAsync()
        {
            return sandbox.GoalRevisions.ReadLatestAsync(sandbox.Persona.Id, CancellationToken.None);
        }
    }
}
