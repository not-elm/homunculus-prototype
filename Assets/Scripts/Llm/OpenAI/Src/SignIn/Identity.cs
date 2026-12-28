namespace Hmcs.Llm.OpenAI
{
    /// <summary>確かめた、ChatGPT のアカウント。</summary>
    internal sealed class Identity
    {
        /// <summary>確かめたあとに作る。</summary>
        /// <param name="subject">アカウントの識別子。</param>
        /// <param name="email">メールアドレス。分からなければ null。</param>
        internal Identity(string subject, string email)
        {
            Subject = subject;
            Email = email;
        }

        /// <summary>アカウントの識別子。</summary>
        internal string Subject { get; }

        /// <summary>メールアドレス。分からなければ null。画面に出すほかには使わない。</summary>
        internal string Email { get; }
    }
}
