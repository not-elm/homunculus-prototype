using System.IO;
using UnityEngine;

namespace Hmcs.App
{
    /// <summary>読み込むキャラクターの VRM のファイルを決める。</summary>
    internal static class CharacterFile
    {
        const string BundledFolderName = "Characters";
        const string BundledFileName = "Elmer.vrm";

        /// <summary>シーンでファイルを決めていれば、それを、いなければ、アプリに同梱したキャラクターを選ぶ。</summary>
        /// <param name="path">シーンで決めたファイルのパス。決めていなければ、空。</param>
        internal static string Choose(string path)
        {
            if (!string.IsNullOrWhiteSpace(path)) return path;

            return Path.Combine(Application.streamingAssetsPath, BundledFolderName, BundledFileName);
        }
    }
}
