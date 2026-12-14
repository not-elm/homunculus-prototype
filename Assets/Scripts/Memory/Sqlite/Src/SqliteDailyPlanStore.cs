using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using SQLite;

namespace Hmcs.Memory.Sqlite
{
    /// <summary>計画を、データベースの plan_entries 表に保存し、読み戻す。予定 1 つが 1 行になる。</summary>
    internal sealed class SqliteDailyPlanStore : IDailyPlanStore
    {
        const string DeletePlan = "DELETE FROM plan_entries WHERE persona_id = ? AND plan_date = ?";

        const string InsertEntry = "INSERT INTO plan_entries (persona_id, plan_date, start, activity) VALUES (?, ?, ?, ?)";

        const string SelectLatest = @"
SELECT plan_date, start, activity FROM plan_entries
WHERE persona_id = ?1
  AND plan_date = (SELECT MAX(plan_date) FROM plan_entries WHERE persona_id = ?1 AND plan_date <= ?2)
ORDER BY start";

        readonly MemoryDatabase database;

        /// <summary>開いているデータベースの中の表を使う。閉じるのは、データベースの持ち主である。</summary>
        /// <param name="database">使うデータベース。</param>
        internal SqliteDailyPlanStore(MemoryDatabase database)
        {
            this.database = database;
        }

        /// <inheritdoc />
        public async UniTask SaveAsync(DailyPlan plan, CancellationToken cancellationToken)
        {
            if (plan == null) throw new ArgumentNullException(nameof(plan));

            await database.RunAsync(connection => ReplacePlan(connection, plan), cancellationToken);
        }

        /// <inheritdoc />
        public UniTask<DailyPlan> FindLatestAsync(Guid personaId, DateTime date, CancellationToken cancellationToken)
        {
            return database.RunAsync(connection => ReadLatest(connection, personaId, date), cancellationToken);
        }

        static bool ReplacePlan(SQLiteConnection connection, DailyPlan plan)
        {
            connection.RunInTransaction(() => WritePlan(connection, plan));
            return true;
        }

        static void WritePlan(SQLiteConnection connection, DailyPlan plan)
        {
            var personaId = PersonaRow.ToText(plan.PersonaId);
            var date = PlanEntryRow.ToDateText(plan.Date);

            connection.Execute(DeletePlan, personaId, date);
            foreach (var entry in plan.Entries)
            {
                connection.Execute(InsertEntry, personaId, date, PlanEntryRow.ToStartText(entry.Start), entry.Activity);
            }
        }

        static DailyPlan ReadLatest(SQLiteConnection connection, Guid personaId, DateTime date)
        {
            var rows = connection.QueryToEnd<PlanEntryRow>(
                SelectLatest, PersonaRow.ToText(personaId), PlanEntryRow.ToDateText(date));
            return rows.Count > 0 ? PlanEntryRow.ToPlan(personaId, rows) : null;
        }
    }
}
