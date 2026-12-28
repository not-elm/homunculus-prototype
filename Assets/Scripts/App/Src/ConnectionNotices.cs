namespace Hmcs.App
{
    /// <summary>AI に頼めなかったときの知らせの文のうち、会話の画面と計画の画面で同じにするもの。</summary>
    internal static class ConnectionNotices
    {
        /// <summary>契約枠の上限で断られたときの文。</summary>
        internal const string UsageLimit = "ChatGPT の契約枠の上限になりました。メニューの「ChatGPT の利用」で確かめられます。";

        /// <summary>サインインなど、利用者の手当てが要るときの文。</summary>
        internal const string NeedsCare = "AI に接続できません。メニューから、ChatGPT とのつながりを確かめてください。";
    }
}
