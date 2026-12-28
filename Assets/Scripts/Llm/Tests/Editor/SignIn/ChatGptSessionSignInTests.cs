using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Llm.OpenAI;
using Hmcs.Llm.Tests.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hmcs.Llm.Tests.Editor
{
    /// <summary>サインインの始まりから終わりまでと、起動し直したあとの状態を確かめる。</summary>
    public sealed class ChatGptSessionSignInTests
    {
        SessionBench bench;

        /// <summary>偽の接続先と、空のフォルダーを用意する。</summary>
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

        /// <summary>初めてのサインインで、つながり、アカウントが分かり、説明を出す番になる。</summary>
        [Test]
        public async Task SignInAsync_FirstTime_Connects()
        {
            await bench.Session.RestoreAsync(CancellationToken.None);
            Assert.That(bench.Session.State, Is.EqualTo(ChatGptSessionState.SignedOut));
            Assert.That(bench.Session.KnowsAccount, Is.False);

            await bench.SignInAsync();

            Assert.That(bench.Session.State, Is.EqualTo(ChatGptSessionState.SignedIn));
            Assert.That(bench.Session.Notice, Is.EqualTo(ChatGptNotice.None));
            Assert.That(bench.Session.Email, Is.EqualTo(FakeAuth.Email));
            Assert.That(bench.Session.IsIntroductionDue, Is.True);
            Assert.That(await bench.GetTokenAsync(), Is.EqualTo("access-1"));
            Assert.That(bench.States, Is.EqualTo(new[] { ChatGptSessionState.WaitingForBrowser, ChatGptSessionState.SignedIn }));
        }

        /// <summary>起動し直しても、ブラウザーを開かずに、つながった状態で始まる。読んだ説明は、もう出さない。</summary>
        [Test]
        public async Task RestoreAsync_AfterSignIn_StaysConnected()
        {
            await bench.SignInAsync();
            await bench.Session.FinishIntroductionAsync();
            var opened = bench.Opened.Count;

            await bench.RestartAsync();

            Assert.That(bench.Session.State, Is.EqualTo(ChatGptSessionState.SignedIn));
            Assert.That(bench.Session.Email, Is.EqualTo(FakeAuth.Email));
            Assert.That(bench.Session.IsIntroductionDue, Is.False);
            Assert.That(await bench.GetTokenAsync(), Is.EqualTo("access-1"));
            Assert.That(bench.Opened, Has.Count.EqualTo(opened));
        }

        /// <summary>壊れた記録からは、サインインしていない状態で始まる。</summary>
        [Test]
        public async Task RestoreAsync_BrokenFile_StartsSignedOut()
        {
            await bench.SignInAsync();
            File.WriteAllText(Path.Combine(bench.Folder, "chatgpt.bin"), "壊れた中身");
            LogAssert.Expect(LogType.Warning, new Regex("サインインの記録を読めない"));

            await bench.RestartAsync();

            Assert.That(bench.Session.State, Is.EqualTo(ChatGptSessionState.SignedOut));
        }

        /// <summary>サインアウトしたあとに同じアカウントで続けると、同じ登録と、同じ PC の番号を使う。</summary>
        [Test]
        public async Task SignInAsync_AfterSignOut_ReusesRegistration()
        {
            await bench.SignInAsync();
            await bench.Session.SignOutAsync(CancellationToken.None);
            await bench.RestartAsync();
            Assert.That(bench.Session.KnowsAccount, Is.True);

            await bench.SignInAsync();

            var queries = bench.Opened.Select(address => FakeAuth.ReadPairs(address.Query.TrimStart('?'))).ToArray();
            Assert.That(queries[0]["client_id"], Is.EqualTo("dynamic_agent_client"));
            Assert.That(queries[1]["client_id"], Is.EqualTo(FakeAuth.FirstClientId));
            Assert.That(queries[1]["ext_agent_host_id"], Is.EqualTo(queries[0]["ext_agent_host_id"]));
            Assert.That(bench.Session.State, Is.EqualTo(ChatGptSessionState.SignedIn));
        }

        /// <summary>続けるつもりで違うアカウントが返ったら、つながず、受け取った鍵を取り消す。</summary>
        [Test]
        public async Task SignInAsync_OtherAccount_IsRefused()
        {
            await bench.SignInAsync();
            await bench.Session.SignOutAsync(CancellationToken.None);
            bench.Auth.Subject = "user-2";

            await bench.SignInAsync();

            Assert.That(bench.Session.State, Is.EqualTo(ChatGptSessionState.SignedOut));
            Assert.That(bench.Session.Notice, Is.EqualTo(ChatGptNotice.DifferentAccount));
            Assert.That(bench.Auth.Revoked.Last(), Is.EqualTo("refresh-2"));
        }

        /// <summary>別のアカウントとして始めると、新しい登録になり、違うアカウントでもつながる。</summary>
        [Test]
        public async Task SignInAsync_AsNewAccount_ReplacesAccount()
        {
            await bench.SignInAsync();
            await bench.Session.SignOutAsync(CancellationToken.None);
            bench.Auth.Subject = "user-2";

            await bench.SignInAsync(true);

            Assert.That(bench.Session.State, Is.EqualTo(ChatGptSessionState.SignedIn));
            Assert.That(FakeAuth.ReadPairs(bench.Opened.Last().Query.TrimStart('?'))["client_id"], Is.EqualTo("dynamic_agent_client"));
            await bench.RestartAsync();
            Assert.That(bench.Session.State, Is.EqualTo(ChatGptSessionState.SignedIn));
        }

        /// <summary>ページで断ると、つながらず、許可がなかったことが分かる。鍵は頼まない。</summary>
        [Test]
        public async Task SignInAsync_Denied_IsNotPermitted()
        {
            bench.Browse = bench.Auth.DenyAsync;

            await bench.SignInAsync();

            Assert.That(bench.Session.State, Is.EqualTo(ChatGptSessionState.SignedOut));
            Assert.That(bench.Session.Notice, Is.EqualTo(ChatGptNotice.NotPermitted));
            Assert.That(bench.Auth.Grants, Is.Empty);
        }

        /// <summary>契約枠を使う許可だけがなければ、つながず、鍵を取り消し、次は許可を尋ねるページを出させる。</summary>
        [Test]
        public async Task SignInAsync_NoPlanScope_AsksConsentNextTime()
        {
            bench.Auth.Scope = "openid profile email offline_access";

            await bench.SignInAsync();

            Assert.That(bench.Session.State, Is.EqualTo(ChatGptSessionState.SignedOut));
            Assert.That(bench.Session.Notice, Is.EqualTo(ChatGptNotice.NotPermitted));
            Assert.That(bench.Auth.Revoked, Is.EqualTo(new[] { "refresh-1" }));

            await bench.RestartAsync();
            bench.Auth.Scope = AuthorizationRequest.Scope;
            await bench.SignInAsync();

            var query = FakeAuth.ReadPairs(bench.Opened.Last().Query.TrimStart('?'));
            Assert.That(query["prompt"], Is.EqualTo("consent"));
            Assert.That(query["client_id"], Is.EqualTo(FakeAuth.FirstClientId));
            Assert.That(bench.Session.State, Is.EqualTo(ChatGptSessionState.SignedIn));
        }

        /// <summary>身元の証明を確かめられなければ、つながず、起動し直しても鍵は残っていない。</summary>
        [Test]
        public async Task SignInAsync_WrongIdentity_KeepsNothing()
        {
            bench.Auth.EditClaims = claims => claims["nonce"] = "other";

            await bench.SignInAsync();

            Assert.That(bench.Session.State, Is.EqualTo(ChatGptSessionState.SignedOut));
            Assert.That(bench.Session.Notice, Is.EqualTo(ChatGptNotice.SignInFailed));
            await bench.RestartAsync();
            Assert.That(bench.Session.State, Is.EqualTo(ChatGptSessionState.SignedOut));
        }

        /// <summary>鍵の引き換えの失敗、ブラウザーを開けないこと、置けないフォルダーは、もう一度試せる失敗になる。</summary>
        /// <param name="trouble">起こす失敗。</param>
        [TestCase("rejected")]
        [TestCase("down")]
        [TestCase("unusable")]
        [TestCase("browser")]
        [TestCase("folder")]
        public async Task SignInAsync_Trouble_CanBeRetried(string trouble)
        {
            if (trouble == "rejected") bench.Auth.TokenFailure = (400, "invalid_grant");
            if (trouble == "down") bench.Auth.TokenFailure = (503, "x");
            if (trouble == "unusable") bench.Auth.EditTokens = tokens => tokens["access_token"] = "a\nb";
            if (trouble == "browser") bench.Browse = _ => throw new InvalidOperationException("開けない");
            if (trouble == "folder") Directory.CreateDirectory(Path.Combine(bench.Folder, "chatgpt.bin.new"));

            await bench.SignInAsync();

            Assert.That(bench.Session.State, Is.EqualTo(ChatGptSessionState.SignedOut));
            Assert.That(bench.Session.Notice, Is.EqualTo(ChatGptNotice.SignInFailed));

            bench.Auth.TokenFailure = null;
            bench.Auth.EditTokens = _ => { };
            bench.Browse = bench.Auth.ApproveAsync;
            if (trouble == "folder") Directory.Delete(Path.Combine(bench.Folder, "chatgpt.bin.new"));
            await bench.SignInAsync();
            Assert.That(bench.Session.State, Is.EqualTo(ChatGptSessionState.SignedIn));
        }

        /// <summary>やめると、知らせなしで元に戻り、そのあとに戻ってきた結果は使わない。</summary>
        [Test]
        public async Task SignInAsync_Canceled_IgnoresLateResult()
        {
            Uri page = null;
            using var stopping = new CancellationTokenSource();
            bench.Browse = address =>
            {
                page = address;
                stopping.CancelAfter(50);
                return Task.CompletedTask;
            };

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await bench.Session.SignInAsync(false, stopping.Token));

            Assert.That(bench.Session.State, Is.EqualTo(ChatGptSessionState.SignedOut));
            Assert.That(bench.Session.Notice, Is.EqualTo(ChatGptNotice.None));
            await AsyncAssert.ThrowsAsync<Exception>(async () => await bench.Auth.ApproveAsync(page));
            Assert.That(bench.Auth.Grants, Is.Empty);
        }

        /// <summary>戻ってこないまま決めた時間がたつと、サインインできなかったことになる。</summary>
        [Test]
        public async Task SignInAsync_TimeLimit_Fails()
        {
            bench.BrowserLimit = TimeSpan.FromMilliseconds(100);
            await bench.RestartAsync();
            bench.Browse = _ => Task.CompletedTask;

            await bench.SignInAsync();

            Assert.That(bench.Session.State, Is.EqualTo(ChatGptSessionState.SignedOut));
            Assert.That(bench.Session.Notice, Is.EqualTo(ChatGptNotice.SignInFailed));
        }

        /// <summary>待っている間は、もう 1 つのサインインを始められない。</summary>
        [Test]
        public async Task SignInAsync_WhileWaiting_Throws()
        {
            using var stopping = new CancellationTokenSource();
            bench.Browse = _ => Task.CompletedTask;
            var waiting = bench.Session.SignInAsync(false, stopping.Token).AsTask();

            await AsyncAssert.ThrowsAsync<InvalidOperationException>(async () => await bench.Session.SignInAsync(false, CancellationToken.None));

            stopping.Cancel();
            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await waiting);
        }

        /// <summary>成功と失敗のどちらでも、ログに、鍵、合言葉、URL、メールアドレスは出ない。</summary>
        [Test]
        public async Task SignInAsync_AnyResult_LogsNoSecret()
        {
            var logs = new System.Text.StringBuilder();
            void Collect(string text, string stack, LogType type) => logs.AppendLine(text);
            Application.logMessageReceivedThreaded += Collect;
            try
            {
                bench.Auth.TokenFailure = (400, "invalid_grant");
                await bench.SignInAsync();
                bench.Auth.TokenFailure = null;
                await bench.SignInAsync();
                bench.Auth.RevokeStatus = 400;
                await bench.Session.SignOutAsync(CancellationToken.None);
            }
            finally
            {
                Application.logMessageReceivedThreaded -= Collect;
            }

            var secrets = bench.Opened.SelectMany(address => FakeAuth.ReadPairs(address.Query.TrimStart('?')))
                .Where(pair => pair.Key is "state" or "nonce" or "code_challenge").Select(pair => pair.Value)
                .Concat(new[] { "access-1", "refresh-1", "code-1", FakeAuth.Email, "authorize?" });
            Assert.That(logs.ToString(), Does.Contain("[SignIn]"));
            foreach (var secret in secrets) Assert.That(logs.ToString(), Does.Not.Contain(secret));
        }
    }
}
