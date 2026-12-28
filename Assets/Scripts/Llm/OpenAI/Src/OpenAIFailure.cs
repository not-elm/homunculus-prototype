using System;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace Hmcs.Llm.OpenAI
{
    /// <summary>OpenAI が返した誤りを、失敗の種類に分ける。</summary>
    /// <remarks>
    /// 誤りの説明（message）には、鍵の一部や頼んだ文章が入ることがあるので、使わない。
    /// 名前（code）と項目（param）も、文章が紛れないように、決まった文字だけのときに限って使う。
    /// </remarks>
    internal static class OpenAIFailure
    {
        const string SafeNamePattern = @"\A[A-Za-z0-9_.\[\]-]{1,100}\z";
        const string SpendLimitEnding = "_spend_limit_exceeded";
        const string UsageLimitEnding = "_usage_limit_exceeded";

        static readonly TimeSpan UsageLimitWait = TimeSpan.FromMinutes(30);
        static readonly string[] BillingCodes = { "insufficient_quota", "credit_balance_exhausted", "billing_not_active" };

        static readonly string[] TemporaryCodes =
        {
            "server_error",
            "rate_limit_exceeded",
            "server_is_overloaded",
            "slow_down",
            "subscription_sharing_usage_unavailable",
            "subscription_sharing_user_unavailable"
        };

        static readonly string[] AccountCodes = { "subscription_sharing_user_not_eligible", "subscription_sharing_invalid_user" };

        /// <summary>成功ではない状態コードの応答から作る。</summary>
        /// <param name="response">成功ではない状態コードの応答。</param>
        /// <param name="body">応答の本文。JSON でなければ、状態コードだけで決める。</param>
        internal static LlmException FromStatus(HttpResponseMessage response, string body)
        {
            var status = (int)response.StatusCode;
            var error = OpenAIJson.ReadObject(body)?["error"] as JObject;
            var kind = KindOfLimit(error) ?? KindOfStatus(status);
            return new LlmException(
                kind,
                $"{Describe(kind)}（状態コード: {status}{DescribeNames(error)}）",
                retryAfter: response.Headers.RetryAfter?.Delta ?? DefaultWait(kind));
        }

        /// <summary>答えの途中で届いた、誤りの知らせから作る。</summary>
        /// <param name="error">知らせの中の、誤りの中身。なければ null。</param>
        /// <param name="usage">使った量。分からなければ null。</param>
        internal static LlmException FromEvent(JObject error, TokenUsage usage)
        {
            var kind = KindOfLimit(error) ?? KindOfCode(OpenAIJson.Text(error?["code"]));
            return new LlmException(
                kind, $"{Describe(kind)}（答えの途中{DescribeNames(error)}）", retryAfter: DefaultWait(kind), usage: usage);
        }

        /// <summary>接続先が決めた名前を、エラーの文に入れてよければ返す。</summary>
        /// <param name="token">名前が入っているはずの値。なければ null。</param>
        /// <returns>名前。文章が紛れているおそれがあれば null。</returns>
        internal static string SafeName(JToken token)
        {
            var name = OpenAIJson.Text(token);
            return name != null && Regex.IsMatch(name, SafeNamePattern) ? name : null;
        }

        /// <summary>上限か残高のことなら、その種類を返す。</summary>
        /// <param name="error">誤りの中身。なければ null。</param>
        /// <returns>失敗の種類。上限のことでも、残高のことでもなければ null。</returns>
        static LlmFailureKind? KindOfLimit(JObject error)
        {
            return KindOfLimitCode(OpenAIJson.Text(error?["code"])) ?? KindOfLimitCode(OpenAIJson.Text(error?["type"]));
        }

        static LlmFailureKind? KindOfLimitCode(string code)
        {
            if (code == null) return null;
            if (code.EndsWith(UsageLimitEnding, StringComparison.Ordinal)) return LlmFailureKind.UsageLimitReached;

            var isBilling = BillingCodes.Contains(code) || code.EndsWith(SpendLimitEnding, StringComparison.Ordinal);
            return isBilling ? LlmFailureKind.NeedsUserAction : (LlmFailureKind?)null;
        }

        static TimeSpan? DefaultWait(LlmFailureKind kind)
        {
            return kind == LlmFailureKind.UsageLimitReached ? UsageLimitWait : (TimeSpan?)null;
        }

        static LlmFailureKind KindOfStatus(int status)
        {
            return status switch
            {
                401 or 403 or 404 => LlmFailureKind.NeedsUserAction,
                408 or 409 or 429 => LlmFailureKind.Temporary,
                >= 400 and < 500 => LlmFailureKind.InvalidRequest,
                _ => LlmFailureKind.Temporary
            };
        }

        static LlmFailureKind KindOfCode(string code)
        {
            if (TemporaryCodes.Contains(code)) return LlmFailureKind.Temporary;
            if (AccountCodes.Contains(code)) return LlmFailureKind.NeedsUserAction;

            return code == "invalid_prompt" ? LlmFailureKind.InvalidRequest : LlmFailureKind.UnusableAnswer;
        }

        static string Describe(LlmFailureKind kind)
        {
            return kind switch
            {
                LlmFailureKind.Temporary => "接続先が、混み合っているか、内部の誤りを起こしています。",
                LlmFailureKind.NeedsUserAction => "サインイン、モデルの名前、残高のどれかに、手当てが要ります。",
                LlmFailureKind.UsageLimitReached => "利用の上限に達しました。",
                LlmFailureKind.InvalidRequest => "接続先が、頼みを受け付けませんでした。",
                _ => "接続先が、答えを作れませんでした。"
            };
        }

        static string DescribeNames(JObject error)
        {
            var code = SafeName(error?["code"]);
            var param = SafeName(error?["param"]);
            return (code != null ? $"、code: {code}" : "") + (param != null ? $"、param: {param}" : "");
        }
    }
}
