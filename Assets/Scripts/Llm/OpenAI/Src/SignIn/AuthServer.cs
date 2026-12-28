using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace Hmcs.Llm.OpenAI
{
    /// <summary>認証の接続先に、鍵の引き換え、更新、取り消しを頼む。</summary>
    /// <remarks>
    /// どのメンバーも、メインスレッドの外から呼ぶ。つながらない、混み合っているなどの失敗は、
    /// <see cref="LlmFailureKind.Temporary"/> の <see cref="LlmException"/> になる。
    /// </remarks>
    internal sealed class AuthServer : IDisposable
    {
        const string UsableTokenPattern = @"\A[\x21-\x7E]+\z";
        const int DefaultLifetimeSeconds = 3600;
        const int RevokeAttempts = 3;

        static readonly TimeSpan RevokeInterval = TimeSpan.FromMilliseconds(500);

        readonly CancellationTokenSource closing = new CancellationTokenSource();
        readonly HttpClient client = OpenAIConnection.CreateClient();
        readonly AuthAddresses addresses;
        readonly Func<DateTimeOffset> clock;
        readonly TimeSpan silenceLimit;

        /// <summary>接続先を決めて作る。まだ何も送らない。</summary>
        /// <param name="addresses">認証の接続先。</param>
        /// <param name="clock">今の時刻。</param>
        /// <param name="silenceLimit">何も届かないまま待つ時間の上限。</param>
        internal AuthServer(AuthAddresses addresses, Func<DateTimeOffset> clock, TimeSpan silenceLimit)
        {
            this.addresses = addresses;
            this.clock = clock;
            this.silenceLimit = silenceLimit;
        }

        /// <summary>ブラウザーから戻ってきた番号を、鍵と引き換える。</summary>
        /// <param name="request">始めたサインイン。</param>
        /// <param name="clientId">渡された、アプリの番号。</param>
        /// <param name="code">戻ってきた番号。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <exception cref="AuthRejectedException">接続先が断った。</exception>
        internal Task<TokenSet> ExchangeAsync(
            AuthorizationRequest request, string clientId, string code, CancellationToken cancellationToken)
        {
            return RequestTokensAsync(new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code",
                ["client_id"] = clientId,
                ["code"] = code,
                ["code_verifier"] = request.Verifier,
                ["redirect_uri"] = request.RedirectUri.ToString(),
                ["resource"] = AuthAddresses.Resource
            }, cancellationToken);
        }

        /// <summary>鍵を新しくする。成功すると、渡した鍵は使えなくなる。</summary>
        /// <param name="clientId">鍵を受け取った、アプリの番号。</param>
        /// <param name="refreshToken">更新の鍵。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <exception cref="AuthRejectedException">接続先が断った。</exception>
        internal Task<TokenSet> RefreshAsync(string clientId, string refreshToken, CancellationToken cancellationToken)
        {
            return RequestTokensAsync(new Dictionary<string, string>
            {
                ["grant_type"] = "refresh_token",
                ["client_id"] = clientId,
                ["refresh_token"] = refreshToken,
                ["resource"] = AuthAddresses.Resource
            }, cancellationToken);
        }

        /// <summary>鍵の取り消しを頼む。一時的な失敗なら、間を空けて頼み直す。</summary>
        /// <param name="clientId">鍵を受け取った、アプリの番号。</param>
        /// <param name="refreshToken">取り消す、更新の鍵。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>取り消されたことを確かめられたか。</returns>
        internal async Task<bool> RevokeAsync(string clientId, string refreshToken, CancellationToken cancellationToken)
        {
            for (var attempt = 1; attempt <= RevokeAttempts; attempt++)
            {
                if (attempt > 1) await Task.Delay(RevokeInterval, cancellationToken).ConfigureAwait(false);
                if (await TryRevokeAsync(clientId, refreshToken, cancellationToken).ConfigureAwait(false) is { } isRevoked) return isRevoked;
            }

            return false;
        }

        /// <summary>身元の証明の署名を確かめる、公開鍵の一覧を取る。</summary>
        /// <param name="cancellationToken">取り消しの合図。</param>
        internal async Task<JObject> GetKeysAsync(CancellationToken cancellationToken)
        {
            var body = await SendAsync(() => new HttpRequestMessage(HttpMethod.Get, addresses.Keys), cancellationToken)
                .ConfigureAwait(false);
            return OpenAIJson.ReadObject(body) ?? throw Unreadable("公開鍵の一覧");
        }

        /// <summary>途中の頼みをやめて、接続を閉じる。</summary>
        public void Dispose()
        {
            closing.Cancel();
            client.Dispose();
        }

        async Task<TokenSet> RequestTokensAsync(IDictionary<string, string> form, CancellationToken cancellationToken)
        {
            var sentAt = clock();
            var body = await SendAsync(() => Post(addresses.Token, form), cancellationToken).ConfigureAwait(false);
            return ReadTokens(OpenAIJson.ReadObject(body) ?? throw Unreadable("鍵"), sentAt);
        }

        /// <summary>取り消しを 1 回だけ頼む。</summary>
        /// <param name="clientId">鍵を受け取った、アプリの番号。</param>
        /// <param name="refreshToken">取り消す、更新の鍵。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>取り消されたか。頼み直せば変わるかもしれなければ null。</returns>
        async Task<bool?> TryRevokeAsync(string clientId, string refreshToken, CancellationToken cancellationToken)
        {
            var form = new Dictionary<string, string>
            {
                ["token"] = refreshToken,
                ["token_type_hint"] = "refresh_token",
                ["client_id"] = clientId
            };
            try
            {
                await SendAsync(() => Post(addresses.Revoke, form), cancellationToken).ConfigureAwait(false);
                return true;
            }
            catch (AuthRejectedException)
            {
                return false;
            }
            catch (LlmException)
            {
                return null;
            }
        }

        static HttpRequestMessage Post(Uri address, IDictionary<string, string> form)
        {
            return new HttpRequestMessage(HttpMethod.Post, address) { Content = new FormUrlEncodedContent(form) };
        }

        async Task<string> SendAsync(Func<HttpRequestMessage> create, CancellationToken cancellationToken)
        {
            using var lifetime = new RequestLifetime(silenceLimit, cancellationToken, closing.Token);
            return await lifetime.GuardAsync(async () =>
            {
                using var request = create();
                using var response = await OpenAIResponse.SendAsync(client, request, lifetime).ConfigureAwait(false);
                var body = await response.ReadAllAsync().ConfigureAwait(false);
                return response.IsSuccess ? body : throw FailureOf(response.Status, body);
            }).ConfigureAwait(false);
        }

        static Exception FailureOf(int status, string body)
        {
            var isRejection = status is >= 400 and < 500 and not 408 and not 429;
            if (!isRejection) return new LlmException(LlmFailureKind.Temporary, $"認証の接続先が、頼みを受けられません（状態コード: {status}）。");

            var error = OpenAIJson.ReadObject(body)?["error"];
            return new AuthRejectedException(status, OpenAIFailure.SafeName(error is JObject details ? details["code"] : error));
        }

        static TokenSet ReadTokens(JObject json, DateTimeOffset sentAt)
        {
            var scopes = OpenAIJson.Text(json["scope"])?.Split(' ') ?? Array.Empty<string>();
            return new TokenSet(
                RequireUsable(json["access_token"]),
                RequireUsable(json["refresh_token"]),
                OpenAIJson.Text(json["id_token"]),
                sentAt.AddSeconds(OpenAIJson.Count(json["expires_in"]) ?? DefaultLifetimeSeconds),
                scopes.Contains(AuthorizationRequest.PlanScope));
        }

        /// <summary>見える ASCII 文字だけの鍵かを確かめる。</summary>
        /// <remarks><see cref="HttpClient"/> は、改行や日本語を含む鍵も、断らずにそのまま送ってしまう。</remarks>
        /// <param name="value">届いた鍵。</param>
        static string RequireUsable(JToken value)
        {
            var token = OpenAIJson.Text(value);
            return token != null && Regex.IsMatch(token, UsableTokenPattern) ? token : throw Unreadable("鍵");
        }

        static LlmException Unreadable(string subject)
        {
            return new LlmException(LlmFailureKind.Temporary, $"認証の接続先から届いた{subject}を読めません。");
        }
    }
}
