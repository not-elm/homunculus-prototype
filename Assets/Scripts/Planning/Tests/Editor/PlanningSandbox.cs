using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Memory;
using Hmcs.Memory.Sqlite;
using Hmcs.Memory.Tests.Editor;
using SQLite;

namespace Hmcs.Planning.Tests.Editor
{
    /// <summary>偽の AI と、本物のデータベースのファイルを使って、計画を頼める場所。テストごとに作る。</summary>
    internal sealed class PlanningSandbox : IUniTaskAsyncDisposable
    {
        readonly TemporaryFolder folder = new TemporaryFolder();

        MemoryDatabase database;

        PlanningSandbox()
        {
        }

        /// <summary>偽の AI。</summary>
        internal FakeLanguageModel Model { get; } = new FakeLanguageModel();

        /// <summary>試す相手。</summary>
        internal DailyPlanner Planner { get; private set; }

        /// <summary>何も指定しないときに、計画を頼むペルソナ。</summary>
        internal Persona Persona { get; } = PersonaSamples.Create();

        /// <summary>計画の保存先。</summary>
        internal IDailyPlanStore Plans => database.DailyPlans;

        string DatabasePath => folder.File("memory.db");

        /// <summary>空のデータベースを開いて作る。</summary>
        internal static async UniTask<PlanningSandbox> CreateAsync()
        {
            var sandbox = new PlanningSandbox();
            await sandbox.OpenAsync();
            return sandbox;
        }

        /// <summary>今日の計画を頼む。</summary>
        /// <param name="now">今の時刻。</param>
        /// <param name="persona">計画を立てるペルソナ。渡さなければ、用意してあるペルソナにする。</param>
        /// <param name="abilities">キャラクターにできること。渡さなければ、本を読むことと眠ることにする。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        internal UniTask<DailyPlan> AskAsync(
            DateTime now, Persona persona = null, string[] abilities = null, CancellationToken cancellationToken = default)
        {
            return Planner.GetOrCreateAsync(
                persona ?? Persona, abilities ?? new[] { "本を読む", "眠る" }, now, cancellationToken);
        }

        /// <summary>今日の計画の作り直しを頼む。</summary>
        /// <param name="now">今の時刻。</param>
        /// <param name="reason">作り直す理由。渡さなければ、理由なしにする。</param>
        /// <param name="persona">計画を立てるペルソナ。渡さなければ、用意してあるペルソナにする。</param>
        /// <param name="abilities">キャラクターにできること。渡さなければ、本を読むことと眠ることにする。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        internal UniTask<DailyPlan> ReplanAsync(
            DateTime now,
            string reason = null,
            Persona persona = null,
            string[] abilities = null,
            CancellationToken cancellationToken = default)
        {
            return Planner.ReplanAsync(
                persona ?? Persona, abilities ?? new[] { "本を読む", "眠る" }, reason, now, cancellationToken);
        }

        /// <summary>用意してあるペルソナの計画を、AI に頼まずに保存する。</summary>
        /// <param name="entries">始まる時刻と、することの組。1 つ以上を、早い順に並べる。</param>
        internal async UniTask<DailyPlan> SaveAsync(params (DateTime Start, string Activity)[] entries)
        {
            var plan = DailyPlanSamples.Create(Persona.Id, entries);
            await Plans.SaveAsync(plan, CancellationToken.None);
            return plan;
        }

        /// <summary>アプリを閉じて開き直したときと同じ状態にする。</summary>
        internal async UniTask ReopenAsync()
        {
            await database.DisposeAsync();
            await OpenAsync();
        }

        /// <summary>保存されている、いちばん新しい計画を読む。なければ null。</summary>
        internal UniTask<DailyPlan> FindSavedAsync()
        {
            return Plans.FindLatestAsync(Persona.Id, DateTime.MaxValue.Date, CancellationToken.None);
        }

        /// <summary>ほかのツールと同じように、別の接続から SQL を実行する。</summary>
        /// <param name="sql">実行する SQL。値を入れる所は「?」にする。</param>
        /// <param name="arguments">「?」に入れる値。</param>
        internal UniTask ExecuteAsync(string sql, params object[] arguments)
        {
            return UniTask.RunOnThreadPool(() =>
            {
                using var connection = new SQLiteConnection(DatabasePath);
                connection.Execute(sql, arguments);
            });
        }

        /// <summary>データベースを閉じて、ファイルを消す。</summary>
        public async UniTask DisposeAsync()
        {
            await database.DisposeAsync();
            folder.Dispose();
        }

        async UniTask OpenAsync()
        {
            database = await MemoryDatabase.OpenAsync(DatabasePath, CancellationToken.None);
            Planner = new DailyPlanner(Model, database.DailyPlans);
        }
    }
}
