using Cysharp.Threading.Tasks;
using SQLite;

namespace Hmcs.Memory.Tests.Player
{
    /// <summary>別の接続でデータベースを占有する。<see cref="DisposeAsync"/> で解く。</summary>
    internal sealed class DatabaseBlocker : IUniTaskAsyncDisposable
    {
        readonly SQLiteConnection connection;

        DatabaseBlocker(SQLiteConnection connection)
        {
            this.connection = connection;
        }

        /// <summary>ほかの接続が書き込めないようにする。読み込みはできる。</summary>
        /// <param name="databasePath">使えなくするデータベースの、ファイルのパス。</param>
        internal static UniTask<DatabaseBlocker> BlockWritingAsync(string databasePath)
        {
            return UniTask.RunOnThreadPool(() => Begin(databasePath, "BEGIN IMMEDIATE"));
        }

        /// <summary>ほかの接続が、書き込みも読み込みもできないようにする。</summary>
        /// <param name="databasePath">使えなくするデータベースの、ファイルのパス。</param>
        internal static UniTask<DatabaseBlocker> BlockEverythingAsync(string databasePath)
        {
            return UniTask.RunOnThreadPool(() => Begin(databasePath, "BEGIN EXCLUSIVE"));
        }

        static DatabaseBlocker Begin(string databasePath, string statement)
        {
            var connection = new SQLiteConnection(databasePath);
            connection.Execute(statement);
            return new DatabaseBlocker(connection);
        }

        /// <summary>占有を解く。何度呼んでもよい。</summary>
        public UniTask DisposeAsync()
        {
            return UniTask.RunOnThreadPool(() => connection.Dispose());
        }
    }
}
