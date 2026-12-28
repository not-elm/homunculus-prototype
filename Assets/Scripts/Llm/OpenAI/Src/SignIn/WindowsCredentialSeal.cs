#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
using System;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace Hmcs.Llm.OpenAI
{
    /// <summary>Windows の DPAPI で、今の Windows の利用者に結び付けて暗号化する。</summary>
    internal sealed class WindowsCredentialSeal : ICredentialSeal
    {
        const int NoUserInterface = 1;

        delegate bool Transform(ref Blob input, out Blob output);

        /// <inheritdoc />
        public byte[] Seal(byte[] content)
        {
            return Run(content, (ref Blob input, out Blob output) => CryptProtectData(
                ref input, null, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, NoUserInterface, out output));
        }

        /// <inheritdoc />
        public byte[] Open(byte[] sealedContent)
        {
            return Run(sealedContent, (ref Blob input, out Blob output) => CryptUnprotectData(
                ref input, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, NoUserInterface, out output));
        }

        /// <inheritdoc />
        /// <remarks>暗号化してあるので、何もしない。</remarks>
        public void Restrict(string path)
        {
        }

        static byte[] Run(byte[] content, Transform transform)
        {
            var input = new Blob { Size = content.Length, Data = Marshal.AllocHGlobal(content.Length) };
            try
            {
                Marshal.Copy(content, 0, input.Data, content.Length);
                if (!transform(ref input, out var output)) throw new CryptographicException(Marshal.GetLastWin32Error());

                return Take(output);
            }
            finally
            {
                Marshal.FreeHGlobal(input.Data);
            }
        }

        static byte[] Take(Blob output)
        {
            var content = new byte[output.Size];
            Marshal.Copy(output.Data, content, 0, output.Size);
            LocalFree(output.Data);
            return content;
        }

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool CryptProtectData(
            ref Blob input, string description, IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, out Blob output);

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool CryptUnprotectData(
            ref Blob input, IntPtr description, IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, out Blob output);

        [DllImport("kernel32.dll")]
        static extern IntPtr LocalFree(IntPtr memory);

        [StructLayout(LayoutKind.Sequential)]
        struct Blob
        {
            public int Size;
            public IntPtr Data;
        }
    }
}
#endif
