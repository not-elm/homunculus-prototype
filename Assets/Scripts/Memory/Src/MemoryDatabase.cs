using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using SQLite;

namespace Hmcs.Memory
{
    /// <summary>
    /// データベースへの接続を 1 本だけ持ち、頼まれた仕事を、頼まれた順に 1 つずつ、メインスレッドの外で行う。
    /// </summary>
    internal sealed class MemoryDatabase
    {
        static readonly TimeSpan BusyTimeout = TimeSpan.FromSeconds(5);

        readonly TaskFactory exclusiveTasks = new TaskFactory(new ConcurrentExclusiveSchedulerPair().ExclusiveScheduler);

        /// <summary>ただ 1 本の接続。仕事の中でだけ触る。</summary>
        SQLiteConnection connection;

        /// <summary>接続を閉じる仕事。まだ閉じ始めていなければ null。メインスレッドでだけ触る。</summary>
        Task closing;

        MemoryDatabase()
        {
        }

        /// <summary>データベースを開き、表を今の版にする。ファイルがなければ作る。</summary>
        /// <exception cref="ArgumentException">保存先が絶対パスではない。</exception>
        /// <exception cref="NotSupportedException">データベースの版が、このアプリの知っている版より新しい。</exception>
        /// <exception cref="IOException">データベースとして開けない。</exception>
        internal static async UniTask<MemoryDatabase> OpenAsync(string databasePath, CancellationToken cancellationToken)
        {
            RequireAbsolutePath(databasePath);

            var database = new MemoryDatabase();
            await database.Enqueue(() => database.connection = Connect(databasePath), cancellationToken).AsUniTask();
            return database;
        }

        /// <summary>仕事を 1 つ行い、その結果を返す。仕事は同期で書き、渡された接続を外へ持ち出さない。</summary>
        /// <exception cref="IOException">データベースを使えない。</exception>
        /// <exception cref="ObjectDisposedException">すでに閉じ始めている。</exception>
        internal UniTask<T> RunAsync<T>(Func<SQLiteConnection, T> work, CancellationToken cancellationToken)
        {
            if (closing != null) throw new ObjectDisposedException(nameof(MemoryDatabase));

            return Enqueue(() => work(connection), cancellationToken).AsUniTask();
        }

        /// <summary>受け付け済みの仕事を終えてから、接続を閉じる。2 回目からは、初めに閉じたときの終わりを待つ。</summary>
        internal UniTask CloseAsync()
        {
            closing ??= Enqueue(Disconnect, CancellationToken.None);
            return closing.AsUniTask();
        }

        /// <summary>仕事を列の最後に加える。取り消しは始める前にだけ効き、始めた仕事は最後まで行って結果を返す。</summary>
        Task<T> Enqueue<T>(Func<T> work, CancellationToken cancellationToken)
        {
            return exclusiveTasks.StartNew(() => WrapSqliteError(work), cancellationToken);
        }

        static T WrapSqliteError<T>(Func<T> work)
        {
            try
            {
                return work();
            }
            catch (SQLiteException error)
            {
                throw new IOException($"データベースを使えませんでした: {error.Message}", error);
            }
        }

        /// <summary>絶対パスではない保存先を断る。</summary>
        /// <remarks>
        /// SQLite は、空の文や「:memory:」を、閉じると消えるデータベースとして開く。
        /// NUL を含むパスは、<see cref="Path.IsPathRooted(string)"/> が断る。
        /// </remarks>
        static void RequireAbsolutePath(string databasePath)
        {
            if (Path.IsPathRooted(databasePath)) return;

            throw new ArgumentException("保存先は、ファイルの絶対パスで指定してください。", nameof(databasePath));
        }

        static SQLiteConnection Connect(string databasePath)
        {
            var connection = new SQLiteConnection(databasePath) { BusyTimeout = BusyTimeout };
            try
            {
                MemoryDatabaseSchema.Apply(connection);
                return connection;
            }
            catch
            {
                connection.Dispose();
                throw;
            }
        }

        bool Disconnect()
        {
            connection.Dispose();
            return true;
        }
    }
}
