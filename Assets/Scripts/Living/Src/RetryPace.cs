using System;

namespace Hmcs.Living
{
    /// <summary>AI に頼めなかったときに、頼み直すまで待つ時間を決める。失敗が続くほど、長く待つ。</summary>
    internal sealed class RetryPace
    {
        static readonly TimeSpan Shortest = TimeSpan.FromSeconds(30);
        static readonly TimeSpan Longest = TimeSpan.FromMinutes(10);

        TimeSpan next = Shortest;

        /// <summary>今回待つ時間を返し、次の失敗で待つ時間を倍にする。</summary>
        /// <param name="requested">接続先が知らせた、待つ時間。知らせがなければ null。これより短くはしない。</param>
        internal TimeSpan Next(TimeSpan? requested)
        {
            var wait = next;
            next = wait + wait < Longest ? wait + wait : Longest;
            return requested > wait ? requested.Value : wait;
        }

        /// <summary>頼みが成功したので、待つ時間を、いちばん短いものに戻す。</summary>
        internal void Reset()
        {
            next = Shortest;
        }
    }
}
