using System;

namespace Hmcs.Llm.OpenAI
{
    /// <summary>サインインを終えられなかった。</summary>
    /// <remarks>文には、鍵も、合言葉も、アカウントのことも入れない。</remarks>
    internal sealed class SignInException : Exception
    {
        /// <summary>利用者への知らせと、開発用の説明から作る。</summary>
        /// <param name="notice">利用者への知らせ。</param>
        /// <param name="message">開発用の説明。</param>
        internal SignInException(ChatGptNotice notice, string message) : base(message)
        {
            Notice = notice;
        }

        /// <summary>利用者への知らせ。</summary>
        internal ChatGptNotice Notice { get; }
    }
}
