namespace Hmcs.Llm.OpenAI
{
    /// <summary>ChatGPT とのつながりの状態。</summary>
    public enum ChatGptSessionState
    {
        /// <summary>サインインしていない。</summary>
        SignedOut,

        /// <summary>ブラウザーを開いて、利用者がサインインするのを待っている。</summary>
        WaitingForBrowser,

        /// <summary>サインインしている。</summary>
        SignedIn,

        /// <summary>サインアウトしている途中である。もう AI には頼めない。</summary>
        SigningOut
    }
}
