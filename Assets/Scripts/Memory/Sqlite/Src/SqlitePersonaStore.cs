using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Hmcs.Memory.Sqlite
{
    /// <summary>ペルソナを、データベースの personas 表に保存し、読み戻す。</summary>
    internal sealed class SqlitePersonaStore : IPersonaStore
    {
        /// <summary>ペルソナを 1 行加える。同じ ID の行があれば、その行を書き換える。</summary>
        /// <remarks>INSERT OR REPLACE は使わない。今ある行を消して入れ直すので、一覧の順番（seq）が変わる。</remarks>
        const string Upsert = "INSERT INTO personas (" + PersonaRow.Columns + @")
VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)
ON CONFLICT (id) DO UPDATE SET
  name = excluded.name,
  age = excluded.age,
  gender = excluded.gender,
  first_person = excluded.first_person,
  innate_traits = excluded.innate_traits,
  current_traits = excluded.current_traits,
  lifestyle = excluded.lifestyle,
  current_goal = excluded.current_goal";

        const string SelectById = "SELECT " + PersonaRow.Columns + " FROM personas WHERE id = ?";
        const string SelectAll = "SELECT " + PersonaRow.Columns + " FROM personas ORDER BY seq";

        readonly MemoryDatabase database;

        /// <summary>開いているデータベースの中の表を使う。閉じるのは、データベースの持ち主である。</summary>
        /// <param name="database">使うデータベース。</param>
        internal SqlitePersonaStore(MemoryDatabase database)
        {
            this.database = database;
        }

        /// <inheritdoc />
        public async UniTask SaveAsync(Persona persona, CancellationToken cancellationToken)
        {
            if (persona == null) throw new ArgumentNullException(nameof(persona));

            await database.RunAsync(
                connection => connection.Execute(Upsert, PersonaRow.ToValues(persona)), cancellationToken);
        }

        /// <inheritdoc />
        public UniTask<Persona> FindAsync(Guid id, CancellationToken cancellationToken)
        {
            return database.RunAsync(
                connection => connection.QueryToEnd<PersonaRow>(SelectById, PersonaRow.ToText(id)).SingleOrDefault()?.ToPersona(),
                cancellationToken);
        }

        /// <inheritdoc />
        public UniTask<IReadOnlyList<Persona>> ListAsync(CancellationToken cancellationToken)
        {
            return database.RunAsync<IReadOnlyList<Persona>>(
                connection => connection.QueryToEnd<PersonaRow>(SelectAll).Select(row => row.ToPersona()).ToArray(),
                cancellationToken);
        }
    }
}
