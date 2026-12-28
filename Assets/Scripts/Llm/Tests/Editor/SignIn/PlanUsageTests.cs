using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Llm.OpenAI;
using Hmcs.Llm.Tests.Player;
using NUnit.Framework;

namespace Hmcs.Llm.Tests.Editor
{
    /// <summary>サインインの鍵で頼み、断られたら鍵を新しくして頼み直すことを確かめる。</summary>
    public sealed class PlanUsageTests
    {
        static readonly TimeSpan SilenceLimit = TimeSpan.FromSeconds(10);

        SessionBench bench;
        OpenAIConnection connection;
        ILanguageModel model;

        /// <summary>サインインしていない持ち主に、接続をつなぐ。</summary>
        [SetUp]
        public void SetUp()
        {
            bench = new SessionBench();
            connection = new OpenAIConnection(bench.Session, new Uri(bench.Auth.Server.Address, "responses-api/"), SilenceLimit);
            model = connection.CreateLanguageModel("test-model");
        }

        /// <summary>つないだものを片付ける。</summary>
        [TearDown]
        public void TearDown()
        {
            connection.Dispose();
            bench.Dispose();
        }

        /// <summary>サインインすると、同じ接続から、その鍵で頼める。期限が近づけば、新しい鍵になる。</summary>
        [Test]
        public async Task StreamTextAsync_SignedIn_UsesCurrentToken()
        {
            await bench.SignInAsync();
            await AskAsync();
            bench.ClockShift = TimeSpan.FromHours(2);
            await AskAsync();

            Assert.That(SentTokens(), Is.EqualTo(new[] { "access-1", "access-2" }));
        }

        /// <summary>サインインしていないか、サインアウトしたあとは、何も送らずに断る。</summary>
        [Test]
        public async Task StreamTextAsync_SignedOut_SendsNothing()
        {
            Assert.That((await FailAsync()).Kind, Is.EqualTo(LlmFailureKind.NeedsUserAction));
            Assert.That(bench.Auth.Server.Calls, Is.Empty);

            await bench.SignInAsync();
            await bench.Session.SignOutAsync(CancellationToken.None);

            Assert.That((await FailAsync()).Kind, Is.EqualTo(LlmFailureKind.NeedsUserAction));
            Assert.That(SentTokens(), Is.Empty);
        }

        /// <summary>期限の前に鍵を断られたら、新しくして 1 度だけ頼み直し、答えは 1 度だけ届く。</summary>
        [Test]
        public async Task StreamTextAsync_TokenRejectedOnce_RetriesWithNewToken()
        {
            await bench.SignInAsync();
            var isFirst = true;
            bench.Auth.Answer = call =>
            {
                if (!isFirst) return call.SendEventsAsync(FakeEvents.Text("はい"), FakeEvents.Completed());

                isFirst = false;
                return call.SendAsync(401, @"{""error"":{""code"":""invalid_api_key"",""message"":""access-1""}}");
            };
            var pieces = new List<string>();

            await model.StreamTextAsync(LlmSamples.Request(), pieces.Add, CancellationToken.None);

            Assert.That(pieces, Is.EqualTo(new[] { "はい" }));
            Assert.That(SentTokens(), Is.EqualTo(new[] { "access-1", "access-2" }));
        }

        /// <summary>新しい鍵も断られたら、そこでやめて、手当てが要る失敗にする。サインインは残る。</summary>
        [Test]
        public async Task StreamTextAsync_TokenRejectedTwice_NeedsUserAction()
        {
            await bench.SignInAsync();
            bench.Auth.Answer = call => call.SendAsync(401, @"{""error"":{""code"":""invalid_api_key"",""message"":""access-2""}}");

            var error = await FailAsync();

            Assert.That(error.Kind, Is.EqualTo(LlmFailureKind.NeedsUserAction));
            Assert.That(error.ToString(), Does.Not.Contain("access-"));
            Assert.That(SentTokens(), Has.Length.EqualTo(2));
            Assert.That(bench.Session.State, Is.EqualTo(ChatGptSessionState.SignedIn));
        }

        /// <summary>3 つ同時に頼んでも、鍵の更新は 1 回だけで、3 つとも新しい鍵で送られる。</summary>
        [Test]
        public async Task StreamTextAsync_ThreeAtOnce_RenewsOnce()
        {
            await bench.SignInAsync();
            bench.ClockShift = TimeSpan.FromHours(1);

            await UniTask.WhenAll(AskAsync(), AskAsync(), AskAsync());

            Assert.That(SentTokens(), Is.EqualTo(new[] { "access-2", "access-2", "access-2" }));
            Assert.That(bench.Auth.Grants.Count(grant => grant == "refresh_token"), Is.EqualTo(1));
        }

        /// <summary>上限で断られると、それが分かり、次に成功すると消える。</summary>
        [Test]
        public async Task StreamTextAsync_UsageLimit_IsShownUntilSuccess()
        {
            await bench.SignInAsync();
            var succeed = bench.Auth.Answer;
            bench.Auth.Answer = call => call.SendEventsAsync(FakeEvents.Failed("subscription_sharing_usage_limit_exceeded"));

            Assert.That((await FailAsync()).Kind, Is.EqualTo(LlmFailureKind.UsageLimitReached));
            await WaitForLimitAsync(true);

            bench.Auth.Answer = succeed;
            await AskAsync();
            await WaitForLimitAsync(false);
        }

        async UniTask AskAsync()
        {
            await model.StreamTextAsync(LlmSamples.Request(), _ => { }, CancellationToken.None);
        }

        UniTask<LlmException> FailAsync()
        {
            return AsyncAssert.ThrowsAsync<LlmException>(AskAsync);
        }

        async UniTask WaitForLimitAsync(bool isLimited)
        {
            for (var i = 0; i < 50 && bench.Session.IsUsageLimited != isLimited; i++) await UniTask.Yield();
            Assert.That(bench.Session.IsUsageLimited, Is.EqualTo(isLimited));
        }

        string[] SentTokens()
        {
            const string mark = "Authorization: Bearer ";
            return bench.Auth.Server.Calls.Where(call => call.Head.Contains(mark))
                .Select(call => call.Head.Substring(call.Head.IndexOf(mark, StringComparison.Ordinal) + mark.Length).Split('\r')[0])
                .ToArray();
        }
    }
}
