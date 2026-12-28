using System;
using System.IO;

namespace Hmcs.Llm.Tests.Player
{
    /// <summary>テストの間だけある、空のフォルダー。</summary>
    internal sealed class TemporaryFolder : IDisposable
    {
        /// <summary>一時フォルダーの下に作る。</summary>
        internal TemporaryFolder()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"hmcs-test-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Path);
        }

        /// <summary>フォルダーの場所。</summary>
        internal string Path { get; }

        /// <summary>中身ごと消す。</summary>
        public void Dispose()
        {
            Directory.Delete(Path, true);
        }
    }
}
