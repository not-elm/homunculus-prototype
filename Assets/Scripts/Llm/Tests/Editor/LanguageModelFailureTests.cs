using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Hmcs.Llm.Tests.Player;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Hmcs.Llm.Tests.Editor
{
    /// <summary>失敗が決めた種類に分かれ、秘密がエラーに出ないことを確かめる。</summary>
    public sealed class LanguageModelFailureTests
    {
        /// <summary>状態コードと誤りの名前から、種類が決まる。</summary>
        /// <param name="status">接続先が返す状態コード。</param>
        /// <param name="type">誤りの種類の名前。</param>
        /// <param name="code">誤りの名前。なければ null。</param>
        /// <param name="expected">決まるはずの失敗の種類。</param>
        [TestCase(302, "x", null, LlmFailureKind.Temporary)]
        [TestCase(408, "x", null, LlmFailureKind.Temporary)]
        [TestCase(409, "x", null, LlmFailureKind.Temporary)]
        [TestCase(429, "rate_limit_error", "rate_limit_exceeded", LlmFailureKind.Temporary)]
        [TestCase(429, "rate_limit_error", "slow_down", LlmFailureKind.Temporary)]
        [TestCase(500, "server_error", null, LlmFailureKind.Temporary)]
        [TestCase(503, "service_unavailable_error", "server_is_overloaded", LlmFailureKind.Temporary)]
        [TestCase(401, "invalid_request_error", "invalid_api_key", LlmFailureKind.NeedsUserAction)]
        [TestCase(403, "invalid_request_error", null, LlmFailureKind.NeedsUserAction)]
        [TestCase(404, "invalid_request_error", "model_not_found", LlmFailureKind.NeedsUserAction)]
        [TestCase(429, "insufficient_quota", null, LlmFailureKind.NeedsUserAction)]
        [TestCase(429, "x", "insufficient_quota", LlmFailureKind.NeedsUserAction)]
        [TestCase(429, "x", "credit_balance_exhausted", LlmFailureKind.NeedsUserAction)]
        [TestCase(400, "x", "billing_not_active", LlmFailureKind.NeedsUserAction)]
        [TestCase(429, "x", "project_spend_limit_exceeded", LlmFailureKind.NeedsUserAction)]
        [TestCase(429, "x", "organization_usage_limit_exceeded", LlmFailureKind.UsageLimitReached)]
        [TestCase(429, "x", "subscription_sharing_usage_limit_exceeded", LlmFailureKind.UsageLimitReached)]
        [TestCase(503, "x", "subscription_sharing_usage_unavailable", LlmFailureKind.Temporary)]
        [TestCase(503, "x", "subscription_sharing_user_unavailable", LlmFailureKind.Temporary)]
        [TestCase(403, "x", "subscription_sharing_user_not_eligible", LlmFailureKind.NeedsUserAction)]
        [TestCase(400, "invalid_request_error", "invalid_json_schema", LlmFailureKind.InvalidRequest)]
        [TestCase(422, "invalid_request_error", null, LlmFailureKind.InvalidRequest)]
        public async Task AnyRequest_ErrorStatus_IsClassified(int status, string type, string code, LlmFailureKind expected)
        {
            var error = await FailAsync(call => call.SendAsync(status, ErrorBody(type, code)));

            Assert.That(error.Kind, Is.EqualTo(expected));
            Assert.That(error.Message, Does.Contain(status.ToString()));
        }

        /// <summary>答えの途中で届いた誤りの名前から、種類が決まる。</summary>
        /// <param name="code">誤りの名前。なければ null。</param>
        /// <param name="expected">決まるはずの失敗の種類。</param>
        [TestCase("server_error", LlmFailureKind.Temporary)]
        [TestCase("rate_limit_exceeded", LlmFailureKind.Temporary)]
        [TestCase("server_is_overloaded", LlmFailureKind.Temporary)]
        [TestCase("slow_down", LlmFailureKind.Temporary)]
        [TestCase("insufficient_quota", LlmFailureKind.NeedsUserAction)]
        [TestCase("subscription_sharing_usage_limit_exceeded", LlmFailureKind.UsageLimitReached)]
        [TestCase("subscription_sharing_usage_unavailable", LlmFailureKind.Temporary)]
        [TestCase("subscription_sharing_user_unavailable", LlmFailureKind.Temporary)]
        [TestCase("subscription_sharing_user_not_eligible", LlmFailureKind.NeedsUserAction)]
        [TestCase("invalid_prompt", LlmFailureKind.InvalidRequest)]
        [TestCase("misalignment_policy_violation", LlmFailureKind.UnusableAnswer)]
        [TestCase(null, LlmFailureKind.UnusableAnswer)]
        public async Task StreamTextAsync_ErrorEvent_IsClassified(string code, LlmFailureKind expected)
        {
            var failed = await FailAsync(call => call.SendEventsAsync(FakeEvents.Text("途中"), FakeEvents.Failed(code)));
            var error = await FailAsync(call => call.SendEventsAsync(FakeEvents.Text("途中"), FakeEvents.Error(code)));

            Assert.That(failed.Kind, Is.EqualTo(expected));
            Assert.That(error.Kind, Is.EqualTo(expected));
        }

        /// <summary>接続先が動いていなければ、待てば直る失敗になる。</summary>
        [Test]
        public async Task StreamTextAsync_ServerIsDown_IsTemporary()
        {
            var server = new FakeServer(call => call.SendAsync(200, "{}"));
            server.Dispose();
            using var connection = LlmSamples.Connect(server);

            var error = await AsyncAssert.ThrowsAsync<LlmException>(async () =>
                await connection.CreateLanguageModel("test-model").StreamTextAsync(LlmSamples.Request(), _ => { }, CancellationToken.None));

            Assert.That(error.Kind, Is.EqualTo(LlmFailureKind.Temporary));
            Assert.That(error.InnerException, Is.Not.Null);
        }

        /// <summary>待つように知らせた秒数が、エラーから分かる。知らせがなければ null になる。</summary>
        [Test]
        public async Task StreamTextAsync_RetryAfter_IsExposed()
        {
            var told = await FailAsync(call => call.SendAsync(429, ErrorBody("x", "rate_limit_exceeded"), "Retry-After: 30\r\n"));
            var silent = await FailAsync(call => call.SendAsync(429, ErrorBody("x", "rate_limit_exceeded")));

            Assert.That(told.Kind, Is.EqualTo(LlmFailureKind.Temporary));
            Assert.That(told.RetryAfter, Is.EqualTo(TimeSpan.FromSeconds(30)));
            Assert.That(silent.RetryAfter, Is.Null);
        }

        /// <summary>利用の上限では、接続先が知らせた時間か、知らせがなければ 30 分を、待つ時間にする。</summary>
        [Test]
        public async Task StreamTextAsync_UsageLimit_TellsHowLongToWait()
        {
            const string code = "subscription_sharing_usage_limit_exceeded";
            var told = await FailAsync(call => call.SendAsync(429, ErrorBody("x", code), "Retry-After: 60\r\n"));
            var silent = await FailAsync(call => call.SendAsync(429, ErrorBody("x", code)));
            var midway = await FailAsync(call => call.SendEventsAsync(FakeEvents.Text("途中"), FakeEvents.Failed(code)));

            Assert.That(told.RetryAfter, Is.EqualTo(TimeSpan.FromMinutes(1)));
            Assert.That(silent.RetryAfter, Is.EqualTo(TimeSpan.FromMinutes(30)));
            Assert.That(midway.RetryAfter, Is.EqualTo(TimeSpan.FromMinutes(30)));
        }

        /// <summary>受け付けられなかった項目の名前が、エラーの文から分かる。</summary>
        [Test]
        public async Task GenerateJsonAsync_RejectedSchema_NamesParameter()
        {
            using var server = new FakeServer(call =>
                call.SendAsync(400, ErrorBody("invalid_request_error", "invalid_json_schema", "text.format.schema")));
            using var connection = LlmSamples.Connect(server);

            var error = await AsyncAssert.ThrowsAsync<LlmException>(async () => await connection.CreateLanguageModel("test-model")
                .GenerateJsonAsync(LlmSamples.Request(), LlmSamples.ScoresFormat, CancellationToken.None));

            Assert.That(error.Kind, Is.EqualTo(LlmFailureKind.InvalidRequest));
            Assert.That(error.Message, Does.Contain("invalid_json_schema").And.Contains("text.format.schema"));
        }

        /// <summary>JSON ではない誤りの本文でも、状態コードから種類が決まる。</summary>
        [Test]
        public async Task StreamTextAsync_HtmlErrorBody_IsClassifiedByStatus()
        {
            var error = await FailAsync(call => call.SendAsync(502, "<html>Bad Gateway</html>"));

            Assert.That(error.Kind, Is.EqualTo(LlmFailureKind.Temporary));
        }

        /// <summary>別の URL へ移るように言われても、移らない。</summary>
        [Test]
        public async Task StreamTextAsync_Redirect_IsNotFollowed()
        {
            using var other = new FakeServer(call => call.SendEventsAsync(FakeEvents.Text("はい"), FakeEvents.Completed()));

            var error = await FailAsync(call => call.SendAsync(307, "{}", $"Location: {other.Address}responses\r\n"));

            Assert.That(error.Kind, Is.EqualTo(LlmFailureKind.Temporary));
            Assert.That(other.Calls, Is.Empty);
        }

        /// <summary>モデルが断ると、使えない答えになり、断りの文はエラーに出ない。</summary>
        [Test]
        public async Task StreamTextAsync_Refusal_IsUnusable()
        {
            var error = await FailAsync(call => call.SendEventsAsync(FakeEvents.Refusal("お断り"), FakeEvents.Completed(120, 30)));

            Assert.That(error.Kind, Is.EqualTo(LlmFailureKind.UnusableAnswer));
            Assert.That(error.Usage.InputTokens, Is.EqualTo(120));
            Assert.That(error.ToString(), Does.Not.Contain("お断り"));
        }

        /// <summary>終わりの知らせがないまま接続が切れると、届いた部分は渡したうえで、待てば直る失敗になる。</summary>
        [Test]
        public async Task StreamTextAsync_ConnectionCut_IsTemporary()
        {
            var pieces = new List<string>();

            var error = await FailAsync(async call =>
            {
                await call.StartEventsAsync();
                await call.SendEventAsync(FakeEvents.Text("途中"));
                call.Cut();
            }, pieces.Add);

            Assert.That(error.Kind, Is.EqualTo(LlmFailureKind.Temporary));
            Assert.That(pieces, Is.EqualTo(new[] { "途中" }));
        }

        /// <summary>終わりの知らせがないまま本文が尽きても、待てば直る失敗になる。</summary>
        [Test]
        public async Task StreamTextAsync_EndsWithoutTerminalEvent_IsTemporary()
        {
            var error = await FailAsync(call => call.SendEventsAsync(FakeEvents.Text("途中")));

            Assert.That(error.Kind, Is.EqualTo(LlmFailureKind.Temporary));
        }

        /// <summary>長さの上限で止まると、使えない答えになり、使った量が分かる。</summary>
        [Test]
        public async Task StreamTextAsync_Incomplete_IsUnusableWithUsage()
        {
            var error = await FailAsync(call =>
                call.SendEventsAsync(FakeEvents.Text("途中"), FakeEvents.Incomplete("max_output_tokens", 120, 500)));

            Assert.That(error.Kind, Is.EqualTo(LlmFailureKind.UnusableAnswer));
            Assert.That(error.Message, Does.Contain("max_output_tokens"));
            Assert.That(error.Usage.InputTokens, Is.EqualTo(120));
            Assert.That(error.Usage.OutputTokens, Is.EqualTo(500));
        }

        /// <summary>中身のない答えは、使えない答えになる。</summary>
        /// <param name="text">中身のない答えの文。</param>
        [TestCase("")]
        [TestCase(" \n")]
        public async Task StreamTextAsync_BlankAnswer_IsUnusable(string text)
        {
            var error = await FailAsync(call => call.SendEventsAsync(FakeEvents.Text(text), FakeEvents.Completed()));

            Assert.That(error.Kind, Is.EqualTo(LlmFailureKind.UnusableAnswer));
        }

        /// <summary>知らせが JSON として読めないと、使えない答えになる。</summary>
        [Test]
        public async Task StreamTextAsync_BrokenEvent_IsUnusable()
        {
            var error = await FailAsync(async call =>
            {
                await call.StartEventsAsync();
                await call.SendRawEventAsync("{\"himitsu\":");
                await call.EndEventsAsync();
            });

            Assert.That(error.Kind, Is.EqualTo(LlmFailureKind.UnusableAnswer));
            Assert.That(error.ToString(), Does.Not.Contain("himitsu"));
        }

        /// <summary>混雑だと返されても、自動では送り直さない。</summary>
        [Test]
        public async Task StreamTextAsync_Busy_IsSentOnce()
        {
            using var server = new FakeServer(call => call.SendAsync(429, ErrorBody("x", "rate_limit_exceeded")));
            using var connection = LlmSamples.Connect(server);

            await AsyncAssert.ThrowsAsync<LlmException>(async () =>
                await connection.CreateLanguageModel("test-model").StreamTextAsync(LlmSamples.Request(), _ => { }, CancellationToken.None));

            Assert.That(server.Calls.Count, Is.EqualTo(1));
        }

        /// <summary>接続先の説明に鍵の一部や頼んだ文章が入っていても、エラーには出ない。</summary>
        /// <param name="status">接続先が返す状態コード。</param>
        /// <param name="code">誤りの名前。</param>
        /// <param name="message">秘密が入っている、誤りの説明。</param>
        /// <param name="secret">エラーに出てはいけない文字列。</param>
        [TestCase(401, "invalid_api_key", "Incorrect API key provided: test-token-****6789.", "6789")]
        [TestCase(400, "invalid_prompt", "Invalid prompt: ひみつの相談", "ひみつ")]
        public async Task StreamTextAsync_SecretInErrorMessage_IsNotExposed(int status, string code, string message, string secret)
        {
            var body = new JObject { ["error"] = new JObject { ["code"] = code, ["message"] = message, ["param"] = message } };

            var fromStatus = await FailAsync(call => call.SendAsync(status, body.ToString()));
            var fromEvent = await FailAsync(call => call.SendEventsAsync(FakeEvents.Failed(code, message)));

            Assert.That(fromStatus.ToString(), Does.Not.Contain(secret).And.Not.Contains(LlmSamples.AccessToken));
            Assert.That(fromEvent.ToString(), Does.Not.Contain(secret).And.Not.Contains(LlmSamples.AccessToken));
        }

        static string ErrorBody(string type, string code, string param = null)
        {
            var error = new JObject { ["message"] = "failed", ["type"] = type, ["code"] = code, ["param"] = param };
            return new JObject { ["error"] = error }.ToString();
        }

        /// <summary>文章を頼み、失敗することを確かめて、そのエラーを返す。</summary>
        /// <param name="respond">偽の接続先の答え方。</param>
        /// <param name="onText">答えの届いた部分を受け取る処理。渡さなければ、何もしない。</param>
        static async Task<LlmException> FailAsync(Func<FakeServerCall, Task> respond, Action<string> onText = null)
        {
            using var server = new FakeServer(respond);
            using var connection = LlmSamples.Connect(server);

            return await AsyncAssert.ThrowsAsync<LlmException>(async () => await connection.CreateLanguageModel("test-model")
                .StreamTextAsync(LlmSamples.Request(), onText ?? (_ => { }), CancellationToken.None));
        }
    }
}
