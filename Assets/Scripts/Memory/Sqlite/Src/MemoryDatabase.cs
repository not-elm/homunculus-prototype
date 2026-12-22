using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Remembering;
using SQLite;

namespace Hmcs.Memory.Sqlite
{
    /// <summary>
    /// データベースへの接続を 1 本だけ持ち、頼まれた仕事を、頼まれた順に 1 つずつ、メインスレッドの外で行う。
    /// </summary>
    /// <remarks>開いた側が持ち主になり、使い終わったら閉じる。どのメンバーも、メインスレッドから呼ぶ。</remarks>
    public sealed class MemoryDatabase : IUniTaskAsyncDisposable
    {
        static readonly TimeSpan BusyTimeout = TimeSpan.FromSeconds(5);

        readonly TaskFactory exclusiveTasks = new TaskFactory(new ConcurrentExclusiveSchedulerPair().ExclusiveScheduler);

        /// <summary>ただ 1 本の接続。仕事の中でだけ触る。</summary>
        SQLiteConnection connection;

        /// <summary>接続を閉じる仕事。まだ閉じ始めていなければ null。メインスレッドでだけ触る。</summary>
        Task closing;

        MemoryDatabase()
        {
            Personas = new SqlitePersonaStore(this);
            DailyPlans = new SqliteDailyPlanStore(this);
            ChatHistory = new SqliteChatHistoryStore(this);
            ActivityLog = new SqliteActivityLogStore(this);
            Memories = new SqliteMemoryStore(this);
            GoalRevisions = new SqliteGoalRevisionStore(this);
        }

        /// <summary>ペルソナの保存先。いつも同じものを返し、このデータベースを閉じるまで使える。</summary>
        public IPersonaStore Personas { get; }

        /// <summary>計画の保存先。いつも同じものを返し、このデータベースを閉じるまで使える。</summary>
        public IDailyPlanStore DailyPlans { get; }

        /// <summary>発言の保存先。いつも同じものを返し、このデータベースを閉じるまで使える。</summary>
        public IChatHistoryStore ChatHistory { get; }

        /// <summary>記録の保存先。いつも同じものを返し、このデータベースを閉じるまで使える。</summary>
        public IActivityLogStore ActivityLog { get; }

        /// <summary>記憶の保存先。いつも同じものを返し、このデータベースを閉じるまで使える。</summary>
        public IMemoryStore Memories { get; }

        /// <summary>目標の書き換えの記録の保存先。いつも同じものを返し、このデータベースを閉じるまで使える。</summary>
        public IGoalRevisionStore GoalRevisions { get; }

        /// <summary>データベースを開き、表を今の版にする。ファイルがなければ作る。使えないファイルでも、中身は変えない。</summary>
        /// <param name="databasePath">データベースのファイルの絶対パス。</param>
        /// <param name="cancellationToken">取り消しの合図。開き始める前にだけ効く。</param>
        /// <exception cref="ArgumentException">保存先が絶対パスではない。</exception>
        /// <exception cref="InvalidOperationException">メインスレッドの外から呼んだ。</exception>
        /// <exception cref="NotSupportedException">データベースの版が、このアプリの知っている版より新しい。</exception>
        /// <exception cref="IOException">データベースとして開けない。</exception>
        public static async UniTask<MemoryDatabase> OpenAsync(string databasePath, CancellationToken cancellationToken)
        {
            RequireAbsolutePath(databasePath);

            var database = new MemoryDatabase();
            await database.Enqueue(() => database.connection = Connect(databasePath), cancellationToken).AsUniTask();
            return database;
        }

        /// <summary>仕事を 1 つ行い、その結果を返す。仕事は同期で書き、渡された接続を外へ持ち出さない。</summary>
        /// <param name="work">行う仕事。接続を受け取り、メインスレッドの外で呼ばれる。</param>
        /// <param name="cancellationToken">取り消しの合図。仕事を始める前にだけ効く。</param>
        /// <exception cref="IOException">データベースを使えない。</exception>
        /// <exception cref="ObjectDisposedException">すでに閉じ始めている。</exception>
        internal UniTask<T> RunAsync<T>(Func<SQLiteConnection, T> work, CancellationToken cancellationToken)
        {
            if (closing != null) throw new ObjectDisposedException(nameof(MemoryDatabase));

            return Enqueue(() => work(connection), cancellationToken).AsUniTask();
        }

        /// <summary>受け付け済みの仕事を終えてから、接続を閉じる。2 回目からは、初めに閉じたときの終わりを待つ。</summary>
        public UniTask DisposeAsync()
        {
            closing ??= Enqueue(Disconnect, CancellationToken.None);
            return closing.AsUniTask();
        }

        /// <summary>仕事を列の最後に加える。取り消しは始める前にだけ効き、始めた仕事は最後まで行って結果を返す。</summary>
        /// <param name="work">行う仕事。メインスレッドの外で呼ばれる。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        Task<T> Enqueue<T>(Func<T> work, CancellationToken cancellationToken)
        {
            RequireMainThread();

            return exclusiveTasks.StartNew(() => WrapSqliteError(work), cancellationToken);
        }

        /// <summary>メインスレッドの外からの呼び出しを断る。</summary>
        /// <remarks>仕事を列に加えたあとで失敗すると、呼んだ側はエラーを受け取るのに、仕事は行われてしまう。</remarks>
        static void RequireMainThread()
        {
            if (PlayerLoopHelper.IsMainThread) return;

            throw new InvalidOperationException("データベースは、メインスレッドから使ってください。");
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
        /// NUL を含むパスは、途中までのパスと取り違える。<see cref="Path.IsPathFullyQualified(string)"/> は
        /// NUL を断らないので、別に確かめる。
        /// </remarks>
        /// <param name="databasePath">確かめる保存先。</param>
        static void RequireAbsolutePath(string databasePath)
        {
            if (Path.IsPathFullyQualified(databasePath) && !databasePath.Contains('\0')) return;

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
