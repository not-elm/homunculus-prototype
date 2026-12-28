using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Llm.OpenAI;
using Hmcs.Llm.Tests.Player;
using NUnit.Framework;

namespace Hmcs.Llm.Tests.Editor
{
    /// <summary>鍵の更新、切れたサインイン、サインアウトを確かめる。</summary>
    public sealed class ChatGptSessionTokenTests
    {
        static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

        SessionBench bench;

        /// <summary>偽の接続先を用意する。</summary>
        [SetUp]
        public void SetUp()
        {
            bench = new SessionBench();
        }

        /// <summary>用意したものを片付ける。</summary>
        [TearDown]
        public void TearDown()
        {
            bench.Dispose();
        }

        /// <summary>期限まで余裕があれば更新せず、5 分を切ったら更新し、更新した鍵は起動し直しても使える。</summary>
        /// <param name="minutes">サインインしてからの分。</param>
        /// <param name="expected">もらえるはずの鍵。</param>
        [TestCase(54, "access-1")]
        [TestCase(56, "access-2")]
        [TestCase(600, "access-2")]
        public async Task GetTokenAsync_NearExpiry_Renews(int minutes, string expected)
        {
            await bench.SignInAsync();
            bench.ClockShift = TimeSpan.FromMinutes(minutes);

            Assert.That(await bench.GetTokenAsync(), Is.EqualTo(expected));

            await bench.RestartAsync();
            Assert.That(await bench.GetTokenAsync(), Is.EqualTo(expected));
            Assert.That(bench.Session.State, Is.EqualTo(ChatGptSessionState.SignedIn));
        }

        /// <summary>同時に頼まれても、更新は 1 回だけで、全員が新しい鍵をもらう。</summary>
        [Test]
        public async Task GetTokenAsync_Concurrent_RenewsOnce()
        {
            await bench.SignInAsync();
            bench.ClockShift = TimeSpan.FromHours(1);

            var tokens = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => Task.Run(() => bench.GetTokenAsync())));

            Assert.That(tokens, Is.All.EqualTo("access-2"));
            Assert.That(bench.Auth.Grants.Count(grant => grant == "refresh_token"), Is.EqualTo(1));
        }

        /// <summary>断られた鍵を伝えると更新する。すでに新しくなっていれば、更新せずにそれを渡す。</summary>
        [Test]
        public async Task GetTokenAsync_RejectedToken_RenewsOnce()
        {
            await bench.SignInAsync();

            Assert.That(await bench.GetTokenAsync("access-1"), Is.EqualTo("access-2"));
            Assert.That(await bench.GetTokenAsync("access-1"), Is.EqualTo("access-2"));
            Assert.That(bench.Auth.Grants.Count(grant => grant == "refresh_token"), Is.EqualTo(1));
        }

        /// <summary>同じ PC の 2 つのアプリが同時に更新しても、1 つずつになり、どちらもサインインしたままである。</summary>
        [Test]
        public async Task GetTokenAsync_TwoApps_ShareRenewal()
        {
            await bench.SignInAsync();
            using var other = bench.CreateSession();
            await other.RestoreAsync(CancellationToken.None);
            bench.ClockShift = TimeSpan.FromHours(1);

            var tokens = await Task.WhenAll(
                bench.GetTokenAsync(), ((IChatGptAccess)other).GetTokenAsync(null, CancellationToken.None));

            Assert.That(tokens, Is.All.EqualTo("access-2"));
            Assert.That(bench.Auth.Grants.Count(grant => grant == "refresh_token"), Is.EqualTo(1));
            Assert.That(other.State, Is.EqualTo(ChatGptSessionState.SignedIn));
        }

        /// <summary>待っている頼みを取り消しても、更新は最後まで進み、受け取った鍵を失わない。</summary>
        [Test]
        public async Task GetTokenAsync_CallerCanceled_KeepsRenewedToken()
        {
            await bench.SignInAsync();
            bench.ClockShift = TimeSpan.FromHours(1);
            using var stopping = new CancellationTokenSource();
            var waiting = ((IChatGptAccess)bench.Session).GetTokenAsync(null, stopping.Token);
            stopping.Cancel();

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await waiting);

            Assert.That(await bench.GetTokenAsync(), Is.EqualTo("access-2"));
            Assert.That(bench.Session.State, Is.EqualTo(ChatGptSessionState.SignedIn));
        }

        /// <summary>もう使えない鍵だと返されたら、サインインしていない状態になり、切れたことが分かる。</summary>
        [Test]
        public async Task GetTokenAsync_UnusableRefreshToken_EndsSignIn()
        {
            await bench.SignInAsync();
            bench.Auth.IssueTokens();

            var error = await AsyncAssert.ThrowsAsync<LlmException>(async () => await bench.GetTokenAsync("access-1"));

            Assert.That(error.Kind, Is.EqualTo(LlmFailureKind.NeedsUserAction));
            await WaitForAsync(ChatGptSessionState.SignedOut);
            Assert.That(bench.Session.Notice, Is.EqualTo(ChatGptNotice.Expired));
            await bench.RestartAsync();
            Assert.That(bench.Session.State, Is.EqualTo(ChatGptSessionState.SignedOut));
            Assert.That(bench.Session.KnowsAccount, Is.True);
        }

        /// <summary>一時的な失敗と、鍵のせいではない断りでは、サインインが残り、直ればそのまま使える。</summary>
        /// <param name="status">接続先が返す状態コード。</param>
        /// <param name="code">誤りの名前。</param>
        /// <param name="expected">決まるはずの失敗の種類。</param>
        [TestCase(503, "server_error", LlmFailureKind.Temporary)]
        [TestCase(401, "invalid_client", LlmFailureKind.NeedsUserAction)]
        public async Task GetTokenAsync_Trouble_KeepsSignIn(int status, string code, LlmFailureKind expected)
        {
            await bench.SignInAsync();
            bench.ClockShift = TimeSpan.FromHours(1);
            bench.Auth.TokenFailure = (status, code);

            var error = await AsyncAssert.ThrowsAsync<LlmException>(async () => await bench.GetTokenAsync());
            Assert.That(error.Kind, Is.EqualTo(expected));

            bench.Auth.TokenFailure = null;
            Assert.That(await bench.GetTokenAsync(), Is.EqualTo("access-2"));
            Assert.That(bench.Session.State, Is.EqualTo(ChatGptSessionState.SignedIn));
        }

        /// <summary>サインインしていなければ、鍵はもらえず、何も送らない。</summary>
        [Test]
        public async Task GetTokenAsync_SignedOut_NeedsUserAction()
        {
            var error = await AsyncAssert.ThrowsAsync<LlmException>(async () => await bench.GetTokenAsync());

            Assert.That(error.Kind, Is.EqualTo(LlmFailureKind.NeedsUserAction));
            Assert.That(bench.Auth.Server.Calls, Is.Empty);
        }

        /// <summary>サインアウトすると、鍵を取り消し、起動し直してもサインインしていない。</summary>
        [Test]
        public async Task SignOutAsync_Confirmed_ForgetsTokens()
        {
            await bench.SignInAsync();

            await bench.Session.SignOutAsync(CancellationToken.None);

            Assert.That(bench.States.Skip(2), Is.EqualTo(new[] { ChatGptSessionState.SigningOut, ChatGptSessionState.SignedOut }));
            Assert.That(bench.Session.Notice, Is.EqualTo(ChatGptNotice.None));
            Assert.That(bench.Auth.Revoked, Is.EqualTo(new[] { "refresh-1" }));
            await AsyncAssert.ThrowsAsync<LlmException>(async () => await bench.GetTokenAsync());
            await bench.RestartAsync();
            Assert.That(bench.Session.State, Is.EqualTo(ChatGptSessionState.SignedOut));
        }

        /// <summary>取り消しを確かめられなくても、鍵は消え、確かめられなかったことが分かる。</summary>
        [Test]
        public async Task SignOutAsync_ServerIsDown_ForgetsAndTells()
        {
            await bench.SignInAsync();
            bench.Auth.Server.Dispose();

            await bench.Session.SignOutAsync(CancellationToken.None);

            Assert.That(bench.Session.State, Is.EqualTo(ChatGptSessionState.SignedOut));
            Assert.That(bench.Session.Notice, Is.EqualTo(ChatGptNotice.RevocationUnconfirmed));
            await bench.RestartAsync();
            Assert.That(bench.Session.State, Is.EqualTo(ChatGptSessionState.SignedOut));
        }

        /// <summary>ほかのアプリが更新したあとでも、今の鍵を取り消す。</summary>
        [Test]
        public async Task SignOutAsync_RenewedByOtherApp_RevokesLatest()
        {
            await bench.SignInAsync();
            using (var other = bench.CreateSession())
            {
                await other.RestoreAsync(CancellationToken.None);
                await ((IChatGptAccess)other).GetTokenAsync("access-1", CancellationToken.None);
            }

            await bench.Session.SignOutAsync(CancellationToken.None);

            Assert.That(bench.Auth.Revoked, Is.EqualTo(new[] { "refresh-2" }));
        }

        /// <summary>上限になったことは、変わったときだけ知らせ、サインアウトで消える。</summary>
        [Test]
        public async Task NoteUsage_Changes_AreTold()
        {
            await bench.SignInAsync();
            var access = (IChatGptAccess)bench.Session;
            var changes = 0;
            bench.Session.Changed += () => changes++;

            await Task.Run(() => access.NoteUsage(false));
            await Task.Run(() => access.NoteUsage(true));
            await Task.Run(() => access.NoteUsage(true));
            await WaitUntilAsync(() => changes > 0);
            Assert.That(bench.Session.IsUsageLimited, Is.True);
            Assert.That(changes, Is.EqualTo(1));

            await bench.Session.SignOutAsync(CancellationToken.None);
            Assert.That(bench.Session.IsUsageLimited, Is.False);
        }

        UniTask WaitForAsync(ChatGptSessionState state)
        {
            return WaitUntilAsync(() => bench.Session.State == state);
        }

        static async UniTask WaitUntilAsync(Func<bool> isMet)
        {
            var watch = Stopwatch.StartNew();
            while (!isMet() && watch.Elapsed < Limit) await UniTask.Yield();
            Assert.That(isMet(), Is.True);
        }
    }
}
