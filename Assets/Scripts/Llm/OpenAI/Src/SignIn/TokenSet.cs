using System;

namespace Hmcs.Llm.OpenAI
{
    /// <summary>接続先から受け取った、ひと組の鍵。</summary>
    internal sealed class TokenSet
    {
        /// <summary>確かめた値から作る。</summary>
        /// <param name="accessToken">頼みに付ける鍵。</param>
        /// <param name="refreshToken">鍵を新しくするための鍵。</param>
        /// <param name="idToken">身元の証明。なければ null。</param>
        /// <param name="expiresAt">頼みに付ける鍵の期限。</param>
        /// <param name="allowsPlan">契約枠を使う許可があるか。</param>
        internal TokenSet(string accessToken, string refreshToken, string idToken, DateTimeOffset expiresAt, bool allowsPlan)
        {
            AccessToken = accessToken;
            RefreshToken = refreshToken;
            IdToken = idToken;
            ExpiresAt = expiresAt;
            AllowsPlan = allowsPlan;
        }

        /// <summary>頼みに付ける鍵。</summary>
        internal string AccessToken { get; }

        /// <summary>鍵を新しくするための鍵。</summary>
        internal string RefreshToken { get; }

        /// <summary>身元の証明。なければ null。</summary>
        internal string IdToken { get; }

        /// <summary>頼みに付ける鍵の期限。</summary>
        internal DateTimeOffset ExpiresAt { get; }

        /// <summary>契約枠を使う許可があるか。</summary>
        internal bool AllowsPlan { get; }
    }
}
