using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Remembering.Tests.Editor
{
    /// <summary>
    /// 目標を書き換える部品が、どの段に失敗しても、例外を外に出さず、頼み直さず、記録を残さずに、渡したペルソナを返すことと、
    /// 目標と記憶と答えの文をログに出さないことを確かめる。
    /// </summary>
    public sealed class GoalReviserFailureTests
    {
        const string NewGoal = "月の満ち欠けを調べる";
        const string FailureLog = "[Memory] 目標を書き換えられなかった（";

        MemorySandbox sandbox;
        int revisedCount;

        /// <summary>テストごとに、空のデータベースと、ペルソナを保存した、目標を書き換える部品を用意し、書き換えの知らせを数え始める。</summary>
        [SetUp]
        public async Task SetUp()
        {
            sandbox = await MemorySandbox.CreateAsync();
            await sandbox.StartReviserAsync();
            revisedCount = 0;
            sandbox.Reviser.Revised += (revision, persona) => revisedCount++;
        }

        /// <summary>片付ける。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await sandbox.DisposeAsync();
        }

        /// <summary>書き換えの頼みが通信の失敗で終わると、頼みは 1 回だけで、目標は変わらず、記録は残らず、渡したペルソナが返る。</summary>
        [Test]
        public async Task ReviseAsync_RequestFails_KeepsGoal()
        {
            await SaveMaterialAsync();
            sandbox.Model.FailGoal(new LlmException(LlmFailureKind.Temporary, "混んでいます。"));

            var persona = await sandbox.ReviseAsync(At(16, 0));

            Assert.That(sandbox.Model.GoalCalls.Count, Is.EqualTo(1));
            Assert.That(sandbox.Logs, Does.Contain($"{FailureLog}LlmException: Temporary）。"));
            await AssertUnchangedAsync(persona);
        }

        /// <summary>前回の記録を読めなければ、何も頼まない。</summary>
        [Test]
        public async Task ReviseAsync_RecordUnreadable_AsksNothing()
        {
            await SaveMaterialAsync();
            await sandbox.ExecuteAsync(
                "INSERT INTO goal_revisions (persona_id, plan_date, revised_at, previous_goal, goal, memory_seq) " +
                $"VALUES ('{sandbox.Persona.Id:D}', '壊れた日付', '2026-12-15T04:00:00', '', '', 0)");

            var persona = await sandbox.ReviseAsync(At(16, 0));

            Assert.That(sandbox.Embedder.Requests, Is.Empty);
            Assert.That(sandbox.Model.GoalCalls, Is.Empty);
            Assert.That(sandbox.Logs, Does.Contain($"{FailureLog}IOException）。"));
            Assert.That(sandbox.Keeper.Persona, Is.SameAs(persona));
            Assert.That(persona, Is.SameAs(sandbox.Persona));
        }

        /// <summary>記憶のいちばん大きい番号を読めなければ、何も頼まない。</summary>
        [Test]
        public async Task ReviseAsync_LastSeqUnreadable_AsksNothing()
        {
            await SaveMaterialAsync();
            await sandbox.ExecuteAsync("ALTER TABLE memories RENAME TO memories_moved");

            var persona = await sandbox.ReviseAsync(At(16, 0));

            Assert.That(sandbox.Embedder.Requests, Is.Empty);
            Assert.That(sandbox.Model.GoalCalls, Is.Empty);
            Assert.That(sandbox.Logs, Does.Contain($"{FailureLog}IOException）。"));
            Assert.That(persona, Is.SameAs(sandbox.Persona));
            Assert.That(await ReadLatestAsync(), Is.Null);
        }

        /// <summary>前回より後の内省を読めなければ、目標の埋め込みも書き換えも頼まない。</summary>
        [Test]
        public async Task ReviseAsync_ReflectionsUnreadable_AsksNothing()
        {
            var reflection = await sandbox.SaveReflectionAsync("星の本が面白い", At(15, 20));
            await sandbox.ExecuteAsync($"UPDATE memories SET created = '壊れた時刻' WHERE seq = {reflection.Seq}");

            var persona = await sandbox.ReviseAsync(At(16, 0));

            Assert.That(sandbox.Embedder.Requests, Is.Empty);
            Assert.That(sandbox.Model.GoalCalls, Is.Empty);
            Assert.That(sandbox.Logs, Does.Contain($"{FailureLog}IOException）。"));
            await AssertUnchangedAsync(persona);
        }

        /// <summary>今の目標を埋め込みにできなければ、書き換えを頼まない。</summary>
        [Test]
        public async Task ReviseAsync_EmbeddingFails_AsksNothing()
        {
            await SaveMaterialAsync();
            sandbox.Embedder.Fail(new LlmException(LlmFailureKind.Temporary, "混んでいます。"));

            var persona = await sandbox.ReviseAsync(At(16, 0));

            Assert.That(sandbox.Model.GoalCalls, Is.Empty);
            Assert.That(sandbox.Logs, Does.Contain($"{FailureLog}LlmException: Temporary）。"));
            await AssertUnchangedAsync(persona);
        }

        /// <summary>今の目標で記憶を選べなければ、書き換えを頼まない。選ぶ候補の記憶の埋め込みを壊しておく。</summary>
        [Test]
        public async Task ReviseAsync_SelectionFails_AsksNothing()
        {
            await SaveMaterialAsync();
            var observation = await sandbox.SaveFilledAsync(MemorySource.Action, "星座の本を開く", At(15, 9));
            await sandbox.ExecuteAsync($"UPDATE memories SET embedding = x'0000' WHERE seq = {observation.Seq}");

            var persona = await sandbox.ReviseAsync(At(16, 0));

            Assert.That(sandbox.Embedder.Requests.Count, Is.EqualTo(1));
            Assert.That(sandbox.Model.GoalCalls, Is.Empty);
            Assert.That(sandbox.Logs, Has.Some.StartsWith(FailureLog));
            await AssertUnchangedAsync(persona);
        }

        /// <summary>
        /// 新しい目標が 61 文字なら、確かめに通らず、目標は変わらず、記録は残らない。ログには失敗の種類だけが出て、答えの文は出ない。
        /// </summary>
        [Test]
        public async Task ReviseAsync_AnswerTooLong_KeepsGoalAndLogsKindOnly()
        {
            await SaveMaterialAsync();
            var tooLong = new string('星', 61);
            sandbox.Model.ReplyGoal(tooLong, 1);

            var persona = await sandbox.ReviseAsync(At(16, 0));

            Assert.That(sandbox.Logs, Does.Contain($"{FailureLog}LlmException: UnusableAnswer）。"));
            Assert.That(sandbox.Logs, Has.None.Contains(tooLong));
            await AssertUnchangedAsync(persona);
        }

        /// <summary>根拠の番号が 1 つもない答えと、渡していない番号だけの答えは、確かめに通らず、目標は変わらない。</summary>
        /// <param name="evidence">答えの根拠の番号。</param>
        [TestCase(new int[0])]
        [TestCase(new[] { 5, 6 })]
        public async Task ReviseAsync_NoUsableEvidence_KeepsGoal(int[] evidence)
        {
            await SaveMaterialAsync();
            sandbox.Model.ReplyGoal(NewGoal, evidence);

            var persona = await sandbox.ReviseAsync(At(16, 0));

            Assert.That(sandbox.Logs, Does.Contain($"{FailureLog}LlmException: UnusableAnswer）。"));
            await AssertUnchangedAsync(persona);
        }

        /// <summary>
        /// 書き換えを保存できなければ、渡したペルソナが返り、記憶を足す部品のペルソナも保存されたペルソナも変わらず、知らせは起きない。
        /// </summary>
        [Test]
        public async Task ReviseAsync_SaveFails_KeepsGoal()
        {
            await SaveMaterialAsync();
            await sandbox.ExecuteAsync("CREATE TRIGGER refuse BEFORE INSERT ON goal_revisions BEGIN SELECT RAISE(ABORT, 'refused'); END");
            sandbox.Model.ReplyGoal(NewGoal, 1);

            var persona = await sandbox.ReviseAsync(At(16, 0));

            Assert.That(sandbox.Logs, Does.Contain($"{FailureLog}IOException）。"));
            await AssertUnchangedAsync(persona);
        }

        /// <summary>書き換えの答えを待つ間に取り消されたら、<see cref="OperationCanceledException"/> で終わり、目標も記録も変わらない。</summary>
        [Test]
        public async Task ReviseAsync_CanceledWhileAsking_ThrowsAndKeepsGoal()
        {
            await SaveMaterialAsync();
            var gate = sandbox.Model.ReplyGoalLater(NewGoal, 1);
            using var cancellation = new CancellationTokenSource();

            var revising = sandbox.ReviseAsync(At(16, 0), cancellation.Token).AsTask();
            await MemorySandbox.UntilAsync(() => sandbox.Model.GoalCalls.Count == 1);
            cancellation.Cancel();
            gate.TrySetResult();

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await revising);
            Assert.That(sandbox.Logs, Has.None.StartsWith(FailureLog));
            await AssertUnchangedAsync(sandbox.Keeper.Persona);
        }

        /// <summary>目標を書き換えると、ログに、書き換えたことと根拠の件数が出て、前の目標と新しい目標と記憶の文は出ない。</summary>
        [Test]
        public async Task ReviseAsync_Change_LogsNoText()
        {
            await SaveMaterialAsync();
            sandbox.Model.ReplyGoal(NewGoal, 1);

            await sandbox.ReviseAsync(At(16, 0));

            Assert.That(sandbox.Logs, Does.Contain("[Memory] 目標を書き換えた（根拠 1 件）。"));
            foreach (var text in new[] { NewGoal, "星座を覚える", "星の本が面白い" })
            {
                Assert.That(sandbox.Logs, Has.None.Contains(text));
            }
        }

        /// <summary>ペルソナがないとき、記憶を足す部品と ID が違うとき、日付に時刻があるときは、引数の誤りとして断る。</summary>
        [Test]
        public async Task ReviseAsync_InvalidArguments_AreRefused()
        {
            var other = PersonaSamples.Create();

            await AsyncAssert.ThrowsAsync<ArgumentNullException>(
                async () => await sandbox.Reviser.ReviseAsync(null, At(16, 0), CancellationToken.None));
            await AsyncAssert.ThrowsAsync<ArgumentException>(
                async () => await sandbox.Reviser.ReviseAsync(other, At(16, 0), CancellationToken.None));
            await AsyncAssert.ThrowsAsync<ArgumentException>(async () => await sandbox.ReviseAsync(At(16, 4)));
            Assert.That(sandbox.Model.GoalCalls, Is.Empty);
        }

        /// <summary>前回より後の内省を 1 件保存する。</summary>
        UniTask<MemoryRecord> SaveMaterialAsync()
        {
            return sandbox.SaveReflectionAsync("星の本が面白い", At(15, 20));
        }

        /// <summary>渡したペルソナが返り、記憶を足す部品のペルソナも保存されたペルソナも前の目標のままで、記録も知らせもないことを確かめる。</summary>
        /// <param name="returned">書き換えの部品が返したペルソナ。</param>
        async UniTask AssertUnchangedAsync(Persona returned)
        {
            Assert.That(returned, Is.SameAs(sandbox.Persona));
            Assert.That(sandbox.Keeper.Persona, Is.SameAs(sandbox.Persona));
            Assert.That((await sandbox.FindSavedPersonaAsync()).CurrentGoal, Is.EqualTo("星座を覚える"));
            Assert.That(await ReadLatestAsync(), Is.Null);
            Assert.That(revisedCount, Is.EqualTo(0));
        }

        UniTask<GoalRevision> ReadLatestAsync()
        {
            return sandbox.GoalRevisions.ReadLatestAsync(sandbox.Persona.Id, CancellationToken.None);
        }
    }
}
