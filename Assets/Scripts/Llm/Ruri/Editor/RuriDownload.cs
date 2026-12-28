namespace Hmcs.Llm.Ruri.Editor
{
    /// <summary>取ってくるファイルの、場所と、中身が同じかを確かめる値。</summary>
    internal sealed class RuriDownload
    {
        /// <summary>取る場所と、控えた値から作る。</summary>
        /// <param name="address">取る場所。版を固定した URL にする。</param>
        /// <param name="fileName">取ったファイルに付ける名前。</param>
        /// <param name="hash">中身の SHA-256。小文字の 16 進で書く。</param>
        internal RuriDownload(string address, string fileName, string hash)
        {
            Address = address;
            FileName = fileName;
            Hash = hash;
        }

        /// <summary>取る場所。</summary>
        internal string Address { get; }

        /// <summary>取ったファイルに付ける名前。</summary>
        internal string FileName { get; }

        /// <summary>中身の SHA-256。小文字の 16 進。</summary>
        internal string Hash { get; }
    }
}
