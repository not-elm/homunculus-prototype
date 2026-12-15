using System;
using System.IO;

namespace Hmcs.Mods.Tests.Editor
{
    /// <summary>テスト 1 つぶんの、MOD のフォルダーを並べる一時のフォルダー。手で作ったファイルを置く。</summary>
    /// <remarks>プロジェクトの <c>Temp</c> の下に作る。片付けで、中身ごと消す。</remarks>
    internal sealed class ModFolders : IDisposable
    {
        /// <summary>一時のフォルダーを作る。</summary>
        internal ModFolders()
        {
            Root = Path.GetFullPath(Path.Combine("Temp", "ModLoaderTests_" + Guid.NewGuid().ToString("N").Substring(0, 8)));
            Directory.CreateDirectory(Root);
        }

        /// <summary>MOD のフォルダーを並べるフォルダー。</summary>
        internal string Root { get; }

        /// <summary>直下のフォルダーのパスを返す。フォルダーは作らない。</summary>
        /// <param name="name">フォルダーの名前。</param>
        internal string PathOf(string name)
        {
            return Path.Combine(Root, name);
        }

        /// <summary>宣言のファイルを持つフォルダーを作る。</summary>
        /// <param name="name">フォルダーの名前。</param>
        /// <param name="manifestJson">宣言のファイルの中身。</param>
        internal void AddMod(string name, string manifestJson)
        {
            Directory.CreateDirectory(PathOf(name));
            File.WriteAllText(Path.Combine(PathOf(name), ModManifest.FileName), manifestJson);
        }

        /// <summary>宣言のファイルを持たないフォルダーを作り、関係のないファイルを 1 つ置く。</summary>
        /// <param name="name">フォルダーの名前。</param>
        internal void AddPlainFolder(string name)
        {
            Directory.CreateDirectory(PathOf(name));
            File.WriteAllText(Path.Combine(PathOf(name), "readme.txt"), "not a mod");
        }

        /// <summary>一時のフォルダーを、中身ごと消す。</summary>
        public void Dispose()
        {
            if (Directory.Exists(Root)) Directory.Delete(Root, true);
        }
    }
}