namespace Hmcs.Mods
{
    /// <summary>利用者の入れた MOD の、置き場所の決まり。</summary>
    /// <remarks>アプリは、データの保存先の下の、この名前のフォルダーの直下にある MOD を、起動のときに読む。</remarks>
    public static class UserMods
    {
        /// <summary>アプリのデータの保存先の下の、利用者の MOD を置くフォルダーの名前。</summary>
        public const string FolderName = "Mods";
    }
}
