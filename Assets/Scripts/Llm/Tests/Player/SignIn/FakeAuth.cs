using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Hmcs.Llm.OpenAI;
using Newtonsoft.Json.Linq;

namespace Hmcs.Llm.Tests.Player
{
    /// <summary>127.0.0.1 で待つ、偽の認証の接続先。契約枠での頼みにも、同じ鍵を確かめて答える。</summary>
    /// <remarks>更新のたびに鍵を替え、前の更新の鍵がもう一度届いたら断る。本物と同じである。</remarks>
    internal sealed class FakeAuth : IDisposable
    {
        /// <summary>初めての登録に渡す、アプリの番号。</summary>
        internal const string FirstClientId = "oaiapp_first";

        /// <summary>身元の証明に入れる、メールアドレス。</summary>
        internal const string Email = "user@example.com";

        const int KeyBits = 1024;
        const string KeyId = "key-1";

        readonly RSACryptoServiceProvider key = new RSACryptoServiceProvider(KeyBits);
        readonly HttpClient browser = new HttpClient();
        readonly List<string> grants = new List<string>();
        readonly List<string> revoked = new List<string>();
        Dictionary<string, string> page = new Dictionary<string, string>();
        int issuedClients;
        int issuedTokens;

        /// <summary>空いているポートで待ち始める。</summary>
        internal FakeAuth()
        {
            Server = new FakeServer(RespondAsync);
            Addresses = new AuthAddresses(Server.Address);
        }

        /// <summary>頼みを受けている、偽の接続先。</summary>
        internal FakeServer Server { get; }

        /// <summary>この接続先の、認証の URL。</summary>
        internal AuthAddresses Addresses { get; }

        /// <summary>サインインするアカウントの識別子。</summary>
        internal string Subject { get; set; } = "user-1";

        /// <summary>利用者が与える許可。</summary>
        internal string Scope { get; set; } = AuthorizationRequest.Scope;

        /// <summary>鍵の期限までの秒数。</summary>
        internal int ExpiresIn { get; set; } = 3600;

        /// <summary>身元の証明の、署名の前の中身を変える処理。</summary>
        internal Action<JObject> EditClaims { get; set; } = _ => { };

        /// <summary>鍵の答えを変える処理。</summary>
        internal Action<JObject> EditTokens { get; set; } = _ => { };

        /// <summary>鍵の頼みを断るときの、状態コードと誤りの名前。断らなければ null。</summary>
        internal (int Status, string Error)? TokenFailure { get; set; }

        /// <summary>鍵の取り消しに返す状態コード。</summary>
        internal int RevokeStatus { get; set; } = 200;

        /// <summary>契約枠での頼みに答える処理。</summary>
        internal Func<FakeServerCall, Task> Answer { get; set; } =
            call => call.SendEventsAsync(FakeEvents.Text("はい"), FakeEvents.Completed());

        /// <summary>届いた鍵の頼みの種類。届いた順に並ぶ。</summary>
        internal IReadOnlyList<string> Grants => Locked(grants);

        /// <summary>取り消しが届いた鍵。届いた順に並ぶ。</summary>
        internal IReadOnlyList<string> Revoked => Locked(revoked);

        /// <summary>今通る、頼みに付ける鍵。</summary>
        internal string AccessToken => $"access-{issuedTokens}";

        /// <summary>今通る、更新の鍵。</summary>
        internal string RefreshToken => $"refresh-{issuedTokens}";

        /// <summary>今の鍵を通らなくして、別のアプリが更新したのと同じにする。</summary>
        internal JObject IssueTokens()
        {
            issuedTokens++;
            var tokens = new JObject
            {
                ["access_token"] = AccessToken,
                ["refresh_token"] = RefreshToken,
                ["token_type"] = "Bearer",
                ["expires_in"] = ExpiresIn,
                ["scope"] = Scope
            };
            EditTokens(tokens);
            return tokens;
        }

        /// <summary>利用者の代わりに、サインインのページで許可し、アプリへ戻る。</summary>
        /// <param name="address">アプリが開いた、ページの URL。</param>
        /// <returns>アプリがブラウザーに返したページ。</returns>
        internal Task<string> ApproveAsync(Uri address)
        {
            page = ReadPairs(address.Query.TrimStart('?'));
            var isNew = page["client_id"] == "dynamic_agent_client";
            if (isNew) page["client_id"] = issuedClients++ == 0 ? FirstClientId : $"oaiapp_{issuedClients}";
            return ReturnAsync($"code=code-1&client_id={page["client_id"]}");
        }

        /// <summary>利用者の代わりに、サインインのページで断り、アプリへ戻る。</summary>
        /// <param name="address">アプリが開いた、ページの URL。</param>
        /// <returns>アプリがブラウザーに返したページ。</returns>
        internal Task<string> DenyAsync(Uri address)
        {
            page = ReadPairs(address.Query.TrimStart('?'));
            return ReturnAsync("error=access_denied");
        }

        /// <summary>身元の証明を作って、署名する。</summary>
        /// <param name="claims">証明の中身。</param>
        /// <param name="alg">署名の方式の名前。</param>
        /// <param name="kid">鍵の名前。</param>
        internal string Sign(JObject claims, string alg = "RS256", string kid = KeyId)
        {
            var header = new JObject { ["alg"] = alg, ["kid"] = kid, ["typ"] = "JWT" };
            var body = $"{Encode(header)}.{Encode(claims)}";
            var signature = key.SignData(Encoding.ASCII.GetBytes(body), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            return $"{body}.{Base64Url.Encode(signature)}";
        }

        /// <summary>正しい身元の証明の中身を作る。</summary>
        /// <param name="clientId">宛先の、アプリの番号。</param>
        /// <param name="nonce">始めたときの合言葉。</param>
        /// <param name="now">今の時刻。</param>
        internal JObject Claims(string clientId, string nonce, DateTimeOffset now)
        {
            return new JObject
            {
                ["iss"] = Addresses.Issuer,
                ["aud"] = clientId,
                ["sub"] = Subject,
                ["email"] = Email,
                ["nonce"] = nonce,
                ["iat"] = now.ToUnixTimeSeconds(),
                ["exp"] = now.AddHours(1).ToUnixTimeSeconds()
            };
        }

        /// <summary>署名を確かめるための、公開鍵の一覧。</summary>
        internal JObject PublicKeys()
        {
            var parameters = key.ExportParameters(false);
            return new JObject
            {
                ["keys"] = new JArray(new JObject
                {
                    ["kty"] = "RSA",
                    ["alg"] = "RS256",
                    ["use"] = "sig",
                    ["kid"] = KeyId,
                    ["n"] = Base64Url.Encode(parameters.Modulus),
                    ["e"] = Base64Url.Encode(parameters.Exponent)
                })
            };
        }

        /// <summary>待つのをやめる。</summary>
        public void Dispose()
        {
            Server.Dispose();
            browser.Dispose();
            key.Dispose();
        }

        /// <summary>「&amp;」でつないだ名前と値を読む。</summary>
        /// <param name="text">読む文。</param>
        internal static Dictionary<string, string> ReadPairs(string text)
        {
            return text.Split('&').Select(pair => pair.Split(new[] { '=' }, 2)).ToDictionary(
                pair => Uri.UnescapeDataString(pair[0]), pair => Uri.UnescapeDataString(pair[1].Replace('+', ' ')));
        }

        Task<string> ReturnAsync(string result)
        {
            return browser.GetStringAsync($"{page["redirect_uri"]}?{result}&state={page["state"]}");
        }

        Task RespondAsync(FakeServerCall call)
        {
            var path = call.Head.Split(' ')[1];
            if (path.EndsWith("/jwks.json", StringComparison.Ordinal)) return call.SendAsync(200, PublicKeys().ToString());
            if (path.EndsWith("/oauth/token", StringComparison.Ordinal)) return RespondWithTokensAsync(call);
            if (path.EndsWith("/oauth/revoke", StringComparison.Ordinal)) return RespondToRevokeAsync(call);

            return $"{call.Head}\r\n".Contains($"Authorization: Bearer {AccessToken}\r\n")
                ? Answer(call)
                : call.SendAsync(401, @"{""error"":{""code"":""invalid_api_key"",""message"":""Incorrect API key provided""}}");
        }

        Task RespondToRevokeAsync(FakeServerCall call)
        {
            lock (revoked) revoked.Add(ReadPairs(call.Body)["token"]);
            return call.SendAsync(RevokeStatus, "");
        }

        Task RespondWithTokensAsync(FakeServerCall call)
        {
            var form = ReadPairs(call.Body);
            lock (grants) grants.Add(form["grant_type"]);
            if (TokenFailure is { } failure) return call.SendAsync(failure.Status, $@"{{""error"":""{failure.Error}""}}");
            if (form["resource"] != AuthAddresses.Resource) return call.SendAsync(400, @"{""error"":""invalid_target""}");

            return form["grant_type"] == "refresh_token" ? RefreshAsync(call, form) : ExchangeAsync(call, form);
        }

        Task RefreshAsync(FakeServerCall call, IReadOnlyDictionary<string, string> form)
        {
            return form["refresh_token"] == RefreshToken
                ? call.SendAsync((int)HttpStatusCode.OK, IssueTokens().ToString())
                : call.SendAsync(400, @"{""error"":""refresh_token_reused""}");
        }

        Task ExchangeAsync(FakeServerCall call, IReadOnlyDictionary<string, string> form)
        {
            var isExpected = form["code"] == "code-1"
                && form["client_id"] == page["client_id"]
                && form["redirect_uri"] == page["redirect_uri"]
                && AuthorizationRequest.Challenge(form["code_verifier"]) == page["code_challenge"];
            if (!isExpected) return call.SendAsync(400, @"{""error"":""invalid_grant""}");

            var claims = Claims(page["client_id"], page["nonce"], DateTimeOffset.UtcNow);
            EditClaims(claims);
            var tokens = IssueTokens();
            tokens["id_token"] = Sign(claims);
            return call.SendAsync((int)HttpStatusCode.OK, tokens.ToString());
        }

        static string Encode(JObject json)
        {
            return Base64Url.Encode(Encoding.UTF8.GetBytes(json.ToString()));
        }

        static IReadOnlyList<string> Locked(List<string> list)
        {
            lock (list) return list.ToArray();
        }
    }
}
