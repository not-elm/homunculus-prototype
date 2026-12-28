#if !(UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN)
using System.IO;
using System.Runtime.InteropServices;

namespace Hmcs.Llm.OpenAI
{
    /// <summary>ファイルを、持ち主だけが読み書きできるようにする。中身は暗号化しない。</summary>
    /// <remarks>macOS で使う。まだ macOS では確かめていない。</remarks>
    internal sealed class OwnerOnlyCredentialSeal : ICredentialSeal
    {
        const int OwnerReadWrite = 0x180;

        /// <inheritdoc />
        public byte[] Seal(byte[] content)
        {
            return content;
        }

        /// <inheritdoc />
        public byte[] Open(byte[] sealedContent)
        {
            return sealedContent;
        }

        /// <inheritdoc />
        public void Restrict(string path)
        {
            if (chmod(path, OwnerReadWrite) != 0) throw new IOException("ファイルの権限を変えられません。");
        }

        [DllImport("libc", SetLastError = true)]
        static extern int chmod(string path, int mode);
    }
}
#endif
