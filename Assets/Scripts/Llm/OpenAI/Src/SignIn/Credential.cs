using System;
using Newtonsoft.Json.Linq;

namespace Hmcs.Llm.OpenAI
{
    /// <summary>PC に置く、サインインの記録。変えるときは、変えたものを新しく作る。</summary>
    internal sealed class Credential
    {
        /// <summary>この PC の番号。初めてのサインインの前に決め、変えない。</summary>
        internal string HostId { get; private set; }

        /// <summary>渡された、アプリの番号。まだなければ null。</summary>
        internal string ClientId { get; private set; }

        /// <summary>アカウントの識別子。まだなければ null。</summary>
        internal string Subject { get; private set; }

        /// <summary>メールアドレス。分からなければ null。</summary>
        internal string Email { get; private set; }

        /// <summary>頼みに付ける鍵。サインインしていなければ null。</summary>
        internal string AccessToken { get; private set; }

        /// <summary>更新の鍵。サインインしていなければ null。</summary>
        internal string RefreshToken { get; private set; }

        /// <summary>頼みに付ける鍵の期限。</summary>
        internal DateTimeOffset ExpiresAt { get; private set; }

        /// <summary>次のサインインで、許可を尋ねるページを出させるか。</summary>
        internal bool NeedsConsent { get; private set; }

        /// <summary>契約枠を使うことの説明を、利用者が読んだか。</summary>
        internal bool HasSeenIntroduction { get; private set; }

        /// <summary>PC の番号だけを決めた、新しい記録を作る。</summary>
        internal static Credential ForNewHost()
        {
            return new Credential { HostId = $"urn:uuid:{Guid.NewGuid()}" };
        }

        /// <summary>アカウントを替える。</summary>
        /// <param name="clientId">渡された、アプリの番号。</param>
        /// <param name="identity">確かめたアカウント。</param>
        internal Credential WithAccount(string clientId, Identity identity)
        {
            return Change(copy =>
            {
                copy.ClientId = clientId;
                copy.Subject = identity.Subject;
                copy.Email = identity.Email;
            });
        }

        /// <summary>鍵を替える。</summary>
        /// <param name="tokens">新しい鍵。</param>
        internal Credential WithTokens(TokenSet tokens)
        {
            return Change(copy =>
            {
                copy.AccessToken = tokens.AccessToken;
                copy.RefreshToken = tokens.RefreshToken;
                copy.ExpiresAt = tokens.ExpiresAt;
                copy.NeedsConsent = false;
            });
        }

        /// <summary>鍵を取り除く。PC とアプリの番号、アカウントは残す。</summary>
        internal Credential WithoutTokens()
        {
            return Change(copy =>
            {
                copy.AccessToken = null;
                copy.RefreshToken = null;
                copy.ExpiresAt = default;
            });
        }

        /// <summary>次のサインインで、許可を尋ねるページを出させる。</summary>
        internal Credential WithConsentNeeded()
        {
            return Change(copy => copy.NeedsConsent = true);
        }

        /// <summary>説明を読んだことにする。</summary>
        internal Credential WithIntroductionSeen()
        {
            return Change(copy => copy.HasSeenIntroduction = true);
        }

        /// <summary>置くための JSON にする。</summary>
        internal JObject ToJson()
        {
            return new JObject
            {
                ["host_id"] = HostId,
                ["client_id"] = ClientId,
                ["subject"] = Subject,
                ["email"] = Email,
                ["access_token"] = AccessToken,
                ["refresh_token"] = RefreshToken,
                ["expires_at"] = ExpiresAt.ToUnixTimeSeconds(),
                ["needs_consent"] = NeedsConsent,
                ["has_seen_introduction"] = HasSeenIntroduction
            };
        }

        /// <summary>置いた JSON から戻す。</summary>
        /// <param name="json">置いた JSON。</param>
        /// <returns>記録。PC の番号がなければ null。</returns>
        internal static Credential FromJson(JObject json)
        {
            var hostId = OpenAIJson.Text(json["host_id"]);
            if (hostId == null) return null;

            var expiresAt = json["expires_at"]?.Type == JTokenType.Integer ? (long)json["expires_at"] : 0;
            return new Credential
            {
                HostId = hostId,
                ClientId = OpenAIJson.Text(json["client_id"]),
                Subject = OpenAIJson.Text(json["subject"]),
                Email = OpenAIJson.Text(json["email"]),
                AccessToken = OpenAIJson.Text(json["access_token"]),
                RefreshToken = OpenAIJson.Text(json["refresh_token"]),
                ExpiresAt = DateTimeOffset.FromUnixTimeSeconds(expiresAt),
                NeedsConsent = IsTrue(json["needs_consent"]),
                HasSeenIntroduction = IsTrue(json["has_seen_introduction"])
            };
        }

        static bool IsTrue(JToken value)
        {
            return value?.Type == JTokenType.Boolean && (bool)value;
        }

        Credential Change(Action<Credential> change)
        {
            var copy = (Credential)MemberwiseClone();
            change(copy);
            return copy;
        }
    }
}
