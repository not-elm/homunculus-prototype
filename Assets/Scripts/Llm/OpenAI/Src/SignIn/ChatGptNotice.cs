namespace Hmcs.Llm.OpenAI
{
    /// <summary>ChatGPT とのつながりについて、利用者に知らせること。</summary>
    public enum ChatGptNotice
    {
        /// <summary>知らせることはない。</summary>
        None,

        /// <summary>サインインできなかった。もう一度試せる。</summary>
        SignInFailed,

        /// <summary>契約枠を使う許可がなかった。</summary>
        NotPermitted,

        /// <summary>続けるつもりのアカウントと、違うアカウントだった。</summary>
        DifferentAccount,

        /// <summary>サインインが切れた。</summary>
        Expired,

        /// <summary>サインアウトしたが、ChatGPT の側での解除を確かめられなかった。</summary>
        RevocationUnconfirmed
    }
}
