using System;
using System.IO;

namespace Hmcs.Memory.Tests.Editor
{
    /// <summary>テスト 1 つのための一時フォルダ。<see cref="Dispose"/> で中身ごと消す。</summary>
    internal sealed class TemporaryFolder : IDisposable
    {
        readonly string path;

        /// <summary>ほかのテストと重ならない名前のフォルダを作る。</summary>
        internal TemporaryFolder()
        {
            path = Path.Combine(Path.GetTempPath(), "Hmcs.Memory.Tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
        }

        /// <summary>このフォルダの中のファイルのパスを返す。ファイルは作らない。</summary>
        /// <param name="fileName">ファイルの名前。</param>
        internal string File(string fileName)
        {
            return Path.Combine(path, fileName);
        }

        /// <summary>フォルダを、中身ごと消す。</summary>
        public void Dispose()
        {
            Directory.Delete(path, true);
        }
    }
}
