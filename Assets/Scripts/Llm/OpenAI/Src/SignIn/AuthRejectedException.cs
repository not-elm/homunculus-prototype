using System;
using System.Linq;

namespace Hmcs.Llm.OpenAI
{
    /// <summary>認証の接続先が、頼みをはっきり断った。</summary>
    /// <remarks>文には、誤りの名前だけを入れる。説明には、送った鍵が入ることがある。</remarks>
    internal sealed class AuthRejectedException : Exception
    {
        static readonly string[] UnusableTokenCodes =
        {
            "invalid_grant",
            "invalid_refresh_token",
            "token_expired",
            "refresh_token_expired",
            "refresh_token_invalidated",
            "refresh_token_reused"
        };

        /// <summary>状態コードと誤りの名前から作る。</summary>
        /// <param name="status">状態コード。</param>
        /// <param name="code">誤りの名前。文章が紛れているおそれがあれば null。</param>
        internal AuthRejectedException(int status, string code)
            : base($"認証の接続先が断りました（状態コード: {status}{(code != null ? $"、code: {code}" : "")}）。")
        {
            IsTokenUnusable = UnusableTokenCodes.Contains(code);
        }

        /// <summary>渡した鍵が、もう使えないという断りか。</summary>
        internal bool IsTokenUnusable { get; }
    }
}
