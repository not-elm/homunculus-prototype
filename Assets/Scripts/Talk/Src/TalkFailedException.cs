using System;

namespace Hmcs.Talk
{
    /// <summary>返事を作れなかったことを、吹き出しに出す知らせの文と一緒に伝える。</summary>
    public sealed class TalkFailedException : Exception
    {
        /// <summary>知らせの文と、元の失敗から作る。</summary>
        /// <param name="notice">吹き出しに出す、知らせの文。</param>
        /// <param name="innerException">元の失敗。</param>
        /// <exception cref="ArgumentException">知らせの文が空か、空白だけである。</exception>
        public TalkFailedException(string notice, Exception innerException) : base(notice, innerException)
        {
            if (string.IsNullOrWhiteSpace(notice)) throw new ArgumentException("知らせの文が空です。", nameof(notice));

            Notice = notice;
        }

        /// <summary>吹き出しに出す、知らせの文。</summary>
        public string Notice { get; }
    }
}
