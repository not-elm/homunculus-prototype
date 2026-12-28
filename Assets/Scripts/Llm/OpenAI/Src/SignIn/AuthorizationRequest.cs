using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Hmcs.Llm.OpenAI
{
    /// <summary>始めたサインイン 1 つ。合言葉を作り、ブラウザーで開くページの URL にする。</summary>
    /// <remarks>合言葉と URL は、ログにも、エラーの文にも出さない。</remarks>
    internal sealed class AuthorizationRequest
    {
        /// <summary>契約枠を使う許可の名前。</summary>
        internal const string PlanScope = "chatgpt.tokens.use.direct";

        /// <summary>利用者に求める許可の、全部。</summary>
        internal const string Scope = "openid profile email offline_access resource.invoke " + PlanScope;

        const string NewClientId = "dynamic_agent_client";
        const string AppName = "Homunculus";
        const int SecretLength = 32;

        readonly string hostId;
        readonly bool asksConsent;

        /// <summary>合言葉を新しく作る。</summary>
        /// <param name="hostId">この PC の番号。</param>
        /// <param name="clientId">前に渡された、アプリの番号。新しい登録として始めるなら null。</param>
        /// <param name="redirectUri">ブラウザーが戻ってくる先。</param>
        /// <param name="asksConsent">許可を尋ねるページを、必ず出させるか。</param>
        internal AuthorizationRequest(string hostId, string clientId, Uri redirectUri, bool asksConsent)
        {
            this.hostId = hostId;
            this.asksConsent = asksConsent;
            ClientId = clientId;
            RedirectUri = redirectUri;
        }

        /// <summary>前に渡された、アプリの番号。新しい登録なら null。</summary>
        internal string ClientId { get; }

        /// <summary>ブラウザーが戻ってくる先。</summary>
        internal Uri RedirectUri { get; }

        /// <summary>戻ってきた結果が、このサインインへの答えかを見分ける合言葉。</summary>
        internal string State { get; } = CreateSecret();

        /// <summary>身元の証明が、このサインインのものかを見分ける合言葉。</summary>
        internal string Nonce { get; } = CreateSecret();

        /// <summary>鍵と引き換えるときに見せる合言葉。URL には、これから計算した値だけを入れる。</summary>
        internal string Verifier { get; } = CreateSecret();

        /// <summary>ブラウザーで開く URL にする。</summary>
        /// <param name="addresses">サインインの接続先。</param>
        internal Uri ToUri(AuthAddresses addresses)
        {
            var query = string.Join("&", Parameters().Select(pair => $"{pair.Key}={Uri.EscapeDataString(pair.Value)}"));
            return new Uri($"{addresses.Authorize}?{query}");
        }

        /// <summary>PKCE の S256 で、合言葉から、URL に入れる値を計算する。</summary>
        /// <param name="verifier">鍵と引き換えるときに見せる合言葉。</param>
        internal static string Challenge(string verifier)
        {
            using var sha = SHA256.Create();
            return Base64Url.Encode(sha.ComputeHash(Encoding.ASCII.GetBytes(verifier)));
        }

        Dictionary<string, string> Parameters()
        {
            var parameters = new Dictionary<string, string>
            {
                ["client_id"] = ClientId ?? NewClientId,
                ["ext_agent_host_id"] = hostId,
                ["response_type"] = "code",
                ["redirect_uri"] = RedirectUri.ToString(),
                ["scope"] = Scope,
                ["resource"] = AuthAddresses.Resource,
                ["state"] = State,
                ["nonce"] = Nonce,
                ["code_challenge_method"] = "S256",
                ["code_challenge"] = Challenge(Verifier)
            };
            if (ClientId == null) parameters["agent_name_hint"] = AppName;
            if (asksConsent) parameters["prompt"] = "consent";
            return parameters;
        }

        static string CreateSecret()
        {
            var bytes = new byte[SecretLength];
            using var random = RandomNumberGenerator.Create();
            random.GetBytes(bytes);
            return Base64Url.Encode(bytes);
        }
    }
}
