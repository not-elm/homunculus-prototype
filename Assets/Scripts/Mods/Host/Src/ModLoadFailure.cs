using System;

namespace Hmcs.Mods.Host
{
    /// <summary>読めずに飛ばした MOD の、フォルダーと理由。</summary>
    public sealed class ModLoadFailure
    {
        /// <summary>失敗を作る。</summary>
        /// <param name="folder">飛ばした MOD のフォルダー。</param>
        /// <param name="error">読めなかった理由。</param>
        internal ModLoadFailure(string folder, Exception error)
        {
            Folder = folder;
            Error = error;
        }

        /// <summary>飛ばした MOD のフォルダー。</summary>
        public string Folder { get; }

        /// <summary>読めなかった理由。</summary>
        public Exception Error { get; }
    }
}