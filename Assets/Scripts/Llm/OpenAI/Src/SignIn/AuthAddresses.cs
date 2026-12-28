using System;

namespace Hmcs.Llm.OpenAI
{
    /// <summary>サインインの接続先の URL。</summary>
    internal sealed class AuthAddresses
    {
        /// <summary>鍵で頼む先。サインインと、鍵の引き換えと、更新のときに伝える。</summary>
        internal const string Resource = "https://api.openai.com/v1";

        readonly Uri root;

        /// <summary>接続先の根から作る。</summary>
        /// <param name="root">接続先の根の URL。「/」で終える。</param>
        internal AuthAddresses(Uri root)
        {
            this.root = root;
        }

        /// <summary>本物の接続先。</summary>
        internal static AuthAddresses Official => new AuthAddresses(new Uri("https://auth.openai.com/"));

        /// <summary>身元の証明に入る、発行元の名前。</summary>
        internal string Issuer => root.AbsoluteUri.TrimEnd('/');

        /// <summary>ブラウザーで開く、サインインのページ。</summary>
        internal Uri Authorize => new Uri(root, "api/accounts/authorize");

        /// <summary>鍵の引き換えと更新を頼む先。</summary>
        internal Uri Token => new Uri(root, "api/accounts/oauth/token");

        /// <summary>鍵の取り消しを頼む先。</summary>
        internal Uri Revoke => new Uri(root, "api/accounts/oauth/revoke");

        /// <summary>身元の証明の署名を確かめる、公開鍵の一覧。</summary>
        internal Uri Keys => new Uri(root, ".well-known/jwks.json");
    }
}
