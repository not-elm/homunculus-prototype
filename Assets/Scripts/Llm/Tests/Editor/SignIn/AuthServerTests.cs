using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Llm.OpenAI;
using Hmcs.Llm.Tests.Player;
using NUnit.Framework;

namespace Hmcs.Llm.Tests.Editor
{
    /// <summary>鍵の引き換え、更新、取り消しと、その失敗の分け方を確かめる。</summary>
    public sealed class AuthServerTests
    {
        static readonly DateTimeOffset Now = new DateTimeOffset(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);

        FakeAuth auth;
        AuthServer server;

        /// <summary>偽の接続先につなぐ。</summary>
        [SetUp]
        public void SetUp()
        {
            auth = new FakeAuth();
            auth.IssueTokens();
            server = new AuthServer(auth.Addresses, () => Now, TimeSpan.FromSeconds(1));
        }

        /// <summary>つないだものを片付ける。</summary>
        [TearDown]
        public void TearDown()
        {
            server.Dispose();
            auth.Dispose();
        }

        /// <summary>更新すると、新しい鍵と期限が返る。</summary>
        [Test]
        public async Task RefreshAsync_Accepted_ReturnsNewTokens()
        {
            var tokens = await server.RefreshAsync("oaiapp_1", auth.RefreshToken, CancellationToken.None);

            Assert.That(tokens.AccessToken, Is.EqualTo("access-2"));
            Assert.That(tokens.RefreshToken, Is.EqualTo("refresh-2"));
            Assert.That(tokens.ExpiresAt, Is.EqualTo(Now.AddHours(1)));
            Assert.That(tokens.AllowsPlan, Is.True);
        }

        /// <summary>契約枠を使う許可が入っていなければ、それが分かる。</summary>
        /// <param name="scope">与えられた許可。</param>
        [TestCase("openid email")]
        [TestCase("chatgpt.tokens.use.directly")]
        [TestCase("")]
        public async Task RefreshAsync_NoPlanScope_IsNotAllowed(string scope)
        {
            auth.Scope = scope;

            Assert.That((await server.RefreshAsync("oaiapp_1", auth.RefreshToken, CancellationToken.None)).AllowsPlan, Is.False);
        }

        /// <summary>もう使えない更新の鍵だと返されたら、それと分かる失敗になる。</summary>
        /// <param name="code">誤りの名前。</param>
        [TestCase("invalid_grant")]
        [TestCase("invalid_refresh_token")]
        [TestCase("token_expired")]
        [TestCase("refresh_token_expired")]
        [TestCase("refresh_token_invalidated")]
        [TestCase("refresh_token_reused")]
        public async Task RefreshAsync_UnusableToken_IsRejected(string code)
        {
            auth.TokenFailure = (400, code);

            var error = await AsyncAssert.ThrowsAsync<AuthRejectedException>(RefreshAsync);

            Assert.That(error.IsTokenUnusable, Is.True);
        }

        /// <summary>鍵のせいではない断りは、使えない鍵とは区別される。</summary>
        [Test]
        public async Task RefreshAsync_OtherRejection_KeepsToken()
        {
            auth.TokenFailure = (401, "invalid_client");

            var error = await AsyncAssert.ThrowsAsync<AuthRejectedException>(RefreshAsync);

            Assert.That(error.IsTokenUnusable, Is.False);
            Assert.That(error.Message, Does.Contain("invalid_client"));
        }

        /// <summary>接続先の一時的な失敗は、待てば直る失敗になる。</summary>
        /// <param name="status">接続先が返す状態コード。</param>
        [TestCase(408)]
        [TestCase(429)]
        [TestCase(500)]
        [TestCase(503)]
        public async Task RefreshAsync_ServerTrouble_IsTemporary(int status)
        {
            auth.TokenFailure = (status, "invalid_grant");

            Assert.That((await AsyncAssert.ThrowsAsync<LlmException>(RefreshAsync)).Kind, Is.EqualTo(LlmFailureKind.Temporary));
        }

        /// <summary>つながらなければ、待てば直る失敗になる。</summary>
        [Test]
        public async Task RefreshAsync_ServerIsDown_IsTemporary()
        {
            auth.Server.Dispose();

            Assert.That((await AsyncAssert.ThrowsAsync<LlmException>(RefreshAsync)).Kind, Is.EqualTo(LlmFailureKind.Temporary));
        }

        /// <summary>空か、使えない文字を含む鍵は受け取らず、エラーにも出さない。</summary>
        /// <param name="name">変える鍵の項目。</param>
        /// <param name="value">使えない鍵。</param>
        [TestCase("access_token", "")]
        [TestCase("access_token", "secret\nX-Other: 1")]
        [TestCase("access_token", "secret-秘密")]
        [TestCase("access_token", null)]
        [TestCase("refresh_token", "secret secret")]
        public async Task RefreshAsync_UnusableNewToken_ThrowsWithoutToken(string name, string value)
        {
            auth.EditTokens = tokens => tokens[name] = value;

            var error = await AsyncAssert.ThrowsAsync<LlmException>(RefreshAsync);

            Assert.That(error.ToString(), Does.Not.Contain("secret"));
        }

        /// <summary>断りの説明や本文は、エラーに出ない。</summary>
        [Test]
        public async Task RefreshAsync_Rejection_HidesDetails()
        {
            auth.TokenFailure = (400, "the token refresh-1 is bad");

            var error = await AsyncAssert.ThrowsAsync<AuthRejectedException>(RefreshAsync);

            Assert.That(error.ToString(), Does.Not.Contain("refresh-1"));
        }

        /// <summary>取り消しは、接続先が受け付けたときだけ確かめられたことになる。</summary>
        /// <param name="status">接続先が返す状態コード。</param>
        /// <param name="expected">確かめられたはずか。</param>
        /// <param name="calls">頼む回数。</param>
        [TestCase(200, true, 1)]
        [TestCase(400, false, 1)]
        [TestCase(503, false, 3)]
        public async Task RevokeAsync_Status_TellsConfirmation(int status, bool expected, int calls)
        {
            auth.RevokeStatus = status;

            Assert.That(await server.RevokeAsync("oaiapp_1", "refresh-1", CancellationToken.None), Is.EqualTo(expected));
            Assert.That(auth.Revoked, Is.EqualTo(Enumerable.Repeat("refresh-1", calls)));
        }

        /// <summary>公開鍵の一覧を取れる。</summary>
        [Test]
        public async Task GetKeysAsync_ReturnsKeys()
        {
            Assert.That((await server.GetKeysAsync(CancellationToken.None)).ToString(), Is.EqualTo(auth.PublicKeys().ToString()));
        }

        async UniTask RefreshAsync()
        {
            await server.RefreshAsync("oaiapp_1", auth.RefreshToken, CancellationToken.None);
        }
    }
}
