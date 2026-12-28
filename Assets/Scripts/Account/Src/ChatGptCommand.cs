namespace Hmcs.Account
{
    /// <summary>ChatGPT の画面のボタンですること。</summary>
    internal enum ChatGptCommand
    {
        /// <summary>何もない。ボタンを出さない。</summary>
        None,

        /// <summary>サインインを始める。</summary>
        Continue,

        /// <summary>別のアカウントとして、サインインを始める。</summary>
        UseOtherAccount,

        /// <summary>待っているサインインをやめる。</summary>
        Cancel,

        /// <summary>説明を読み終えて、画面を閉じる。</summary>
        FinishIntroduction,

        /// <summary>使った量を確かめるページを開く。</summary>
        ShowUsage,

        /// <summary>サインアウトする。</summary>
        SignOut
    }
}
