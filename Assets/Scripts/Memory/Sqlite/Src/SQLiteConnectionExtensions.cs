using System.Collections.Generic;
using SQLite;

namespace Hmcs.Memory.Sqlite
{
    /// <summary>SQLite のパッケージに足りない操作を補う。</summary>
    internal static class SQLiteConnectionExtensions
    {
        const int PrimaryCodeMask = 0xFF;

        /// <summary>問い合わせの結果を、最後の行まで読む。</summary>
        /// <remarks>パッケージの Query は、読み取り中のエラーを捨て、そこまでの行だけを返すので、代わりに使う。</remarks>
        /// <param name="connection">問い合わせに使う接続。</param>
        /// <param name="sql">問い合わせの SQL。値を入れる所は「?」にする。</param>
        /// <param name="arguments">「?」に入れる値。SQL に出てくる順に並べる。</param>
        /// <exception cref="SQLiteException">最後の行まで読めない。</exception>
        internal static List<T> QueryToEnd<T>(this SQLiteConnection connection, string sql, params object[] arguments)
            where T : new()
        {
            var rows = connection.Query<T>(sql, arguments);
            ThrowIfLastCallFailed(connection);
            return rows;
        }

        static void ThrowIfLastCallFailed(SQLiteConnection connection)
        {
            var result = (SQLite3.Result)((int)SQLite3.ExtendedErrCode(connection.Handle) & PrimaryCodeMask);
            if (result != SQLite3.Result.OK) throw SQLiteException.New(result, SQLite3.GetErrmsg(connection.Handle));
        }
    }
}
