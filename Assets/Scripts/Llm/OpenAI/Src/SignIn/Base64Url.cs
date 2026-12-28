using System;

namespace Hmcs.Llm.OpenAI
{
    /// <summary>URL に使える文字だけの、詰め物のない Base64 で、バイトの列を文にする。</summary>
    internal static class Base64Url
    {
        /// <summary>文にする。</summary>
        /// <param name="bytes">文にするバイトの列。</param>
        internal static string Encode(byte[] bytes)
        {
            return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        /// <summary>文から戻す。</summary>
        /// <param name="text">戻す文。</param>
        /// <exception cref="FormatException">形が合わない。</exception>
        internal static byte[] Decode(string text)
        {
            var padded = text.Replace('-', '+').Replace('_', '/').PadRight((text.Length + 3) / 4 * 4, '=');
            return Convert.FromBase64String(padded);
        }
    }
}
