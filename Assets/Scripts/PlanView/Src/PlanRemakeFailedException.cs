using System;

namespace Hmcs.PlanView
{
    /// <summary>計画を作り直せなかったことを、計画の画面に出す知らせの文と一緒に伝える。</summary>
    public sealed class PlanRemakeFailedException : Exception
    {
        /// <summary>知らせの文と、元の失敗から作る。</summary>
        /// <param name="notice">計画の画面に出す、知らせの文。</param>
        /// <param name="innerException">元の失敗。</param>
        /// <exception cref="ArgumentException">知らせの文が空か、空白だけである。</exception>
        public PlanRemakeFailedException(string notice, Exception innerException) : base(notice, innerException)
        {
            if (string.IsNullOrWhiteSpace(notice)) throw new ArgumentException("知らせの文が空です。", nameof(notice));

            Notice = notice;
        }

        /// <summary>計画の画面に出す、知らせの文。</summary>
        public string Notice { get; }
    }
}
