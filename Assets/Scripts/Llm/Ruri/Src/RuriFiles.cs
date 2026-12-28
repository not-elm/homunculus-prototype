using System.IO;
using UnityEngine;

namespace Hmcs.Llm.Ruri
{
    /// <summary>モデルのファイルの名前と置き場所。用意する側と、読む側で、同じものを使う。</summary>
    internal static class RuriFiles
    {
        /// <summary>モデルのファイルの名前。</summary>
        internal const string Model = "ruri-v3-30m.sentis";

        /// <summary>文字の区切りの表のファイルの名前。</summary>
        internal const string Tokenizer = "tokenizer.json";

        /// <summary>モデルのライセンスの文のファイルの名前。</summary>
        internal const string License = "LICENSE.txt";

        const string FolderName = "Embedding";

        /// <summary>モデルのファイルを置くフォルダー。アプリに同梱される。</summary>
        internal static string FolderPath => Path.Combine(Application.streamingAssetsPath, FolderName);
    }
}
