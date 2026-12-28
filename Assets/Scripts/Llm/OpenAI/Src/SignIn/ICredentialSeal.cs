using System.Security.Cryptography;

namespace Hmcs.Llm.OpenAI
{
    /// <summary>サインインの記録を、この PC の、今の OS の利用者だけが読める形にする。</summary>
    internal interface ICredentialSeal
    {
        /// <summary>中身を、置いてよい形にする。</summary>
        /// <param name="content">元の中身。</param>
        /// <exception cref="CryptographicException">OS が断った。</exception>
        byte[] Seal(byte[] content);

        /// <summary>置いた形から、元の中身に戻す。</summary>
        /// <param name="sealedContent">置いた形の中身。</param>
        /// <exception cref="CryptographicException">壊れているか、別の PC か別の利用者が作った。</exception>
        byte[] Open(byte[] sealedContent);

        /// <summary>中身を書く前の、空のファイルを、ほかの利用者が読めないようにする。</summary>
        /// <param name="path">空のファイルの場所。</param>
        void Restrict(string path);
    }
}
