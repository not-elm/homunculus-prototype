using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Hmcs.Memory
{
    /// <summary>ペルソナをデータベースに保存し、読み戻す。どのメンバーも、メインスレッドから呼ぶ。</summary>
    public sealed class PersonaStore : IUniTaskAsyncDisposable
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

        PersonaStore(MemoryDatabase database)
        {
            this.database = database;
        }

        /// <summary>データベースを開く。ファイルがなければ作る。使えないファイルでも、中身は変えない。</summary>
        /// <param name="databasePath">データベースのファイルの絶対パス。</param>
        /// <exception cref="ArgumentException">保存先が絶対パスではない。</exception>
        /// <exception cref="NotSupportedException">データベースの版が、このアプリの知っている版より新しい。</exception>
        /// <exception cref="IOException">データベースとして開けない。</exception>
        public static async UniTask<PersonaStore> OpenAsync(string databasePath, CancellationToken cancellationToken)
        {
            return new PersonaStore(await MemoryDatabase.OpenAsync(databasePath, cancellationToken));
        }

        /// <summary>ペルソナを保存する。同じ ID のペルソナがあれば、上書きする。</summary>
        /// <exception cref="IOException">データベースに書けない。</exception>
        public async UniTask SaveAsync(Persona persona, CancellationToken cancellationToken)
        {
            if (persona == null) throw new ArgumentNullException(nameof(persona));

            await database.RunAsync(
                connection => connection.Execute(Upsert, PersonaRow.ToValues(persona)), cancellationToken);
        }

        /// <summary>ID を指定して、ペルソナを読む。</summary>
        /// <returns>その ID のペルソナ。なければ null。</returns>
        /// <exception cref="IOException">データベースを読めない。</exception>
        public UniTask<Persona> FindAsync(Guid id, CancellationToken cancellationToken)
        {
            return database.RunAsync(
                connection => connection.QueryToEnd<PersonaRow>(SelectById, PersonaRow.ToText(id)).SingleOrDefault()?.ToPersona(),
                cancellationToken);
        }

        /// <summary>すべてのペルソナを、初めて保存した順に読む。</summary>
        /// <exception cref="IOException">データベースを読めない。</exception>
        public UniTask<IReadOnlyList<Persona>> ListAsync(CancellationToken cancellationToken)
        {
            return database.RunAsync<IReadOnlyList<Persona>>(
                connection => connection.QueryToEnd<PersonaRow>(SelectAll).Select(row => row.ToPersona()).ToArray(),
                cancellationToken);
        }

        /// <summary>受け付け済みの処理を終えてから、データベースを閉じる。何度呼んでもよい。</summary>
        public UniTask DisposeAsync()
        {
            return database.CloseAsync();
        }
    }
}
