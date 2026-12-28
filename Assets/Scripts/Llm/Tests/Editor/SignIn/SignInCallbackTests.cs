using System;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Hmcs.Llm.OpenAI;
using Hmcs.Llm.Tests.Player;
using NUnit.Framework;

namespace Hmcs.Llm.Tests.Editor
{
    /// <summary>ブラウザーから戻ってきた結果のうち、自分が始めたものだけを受け取ることを確かめる。</summary>
    public sealed class SignInCallbackTests
    {
        const string State = "state-1";

        static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

        SignInCallback callback;
        HttpClient browser;
        CancellationTokenSource stopping;

        /// <summary>待つ口と、ブラウザーの代わりを用意する。</summary>
        [SetUp]
        public void SetUp()
        {
            callback = SignInCallback.Start();
            browser = new HttpClient();
            stopping = new CancellationTokenSource();
        }

        /// <summary>待つ口を閉じる。</summary>
        [TearDown]
        public void TearDown()
        {
            stopping.Cancel();
            callback.Dispose();
            browser.Dispose();
            stopping.Dispose();
        }

        /// <summary>許可された結果から、引き換えの番号とアプリの番号を読み、ブラウザーに、戻ってよいことを出す。</summary>
        [Test]
        public async Task WaitAsync_Approved_ReturnsCode()
        {
            var waiting = callback.WaitAsync(State, stopping.Token);

            var page = await browser.GetStringAsync($"{callback.RedirectUri}?code=a%2Fb&state={State}&client_id=oaiapp_1&scope=x+y");
            await AsyncAssert.CompletesWithinAsync(waiting, Limit);

            Assert.That((await waiting).Code, Is.EqualTo("a/b"));
            Assert.That((await waiting).ClientId, Is.EqualTo("oaiapp_1"));
            Assert.That((await waiting).Error, Is.Null);
            Assert.That(page, Does.Contain("サインインの結果を受け取りました").And.Contains("アプリに戻ってください"));
            Assert.That(page, Does.Not.Contain("a/b").And.Not.Contains(State));
        }

        /// <summary>断られた結果は、誤りの名前で分かり、ブラウザーには、やめたことを出す。</summary>
        [Test]
        public async Task WaitAsync_Denied_ReturnsError()
        {
            var waiting = callback.WaitAsync(State, stopping.Token);

            var page = await browser.GetStringAsync($"{callback.RedirectUri}?error=access_denied&state={State}");

            Assert.That((await waiting).Error, Is.EqualTo("access_denied"));
            Assert.That(page, Does.Contain("サインインをやめました"));
        }

        /// <summary>覚えのない結果、違うパス、違う方法は受け取らず、本当の結果を待ち続ける。</summary>
        [Test]
        public async Task WaitAsync_UnknownResults_KeepsWaiting()
        {
            var waiting = callback.WaitAsync(State, stopping.Token);
            var root = new Uri(callback.RedirectUri, "/");

            Assert.That(await StatusAsync(HttpMethod.Get, $"{callback.RedirectUri}?code=x&state=state-2"), Is.EqualTo(400));
            Assert.That(await StatusAsync(HttpMethod.Get, $"{callback.RedirectUri}?code=x"), Is.EqualTo(400));
            Assert.That(await StatusAsync(HttpMethod.Get, $"{callback.RedirectUri}?state={State}"), Is.EqualTo(400));
            Assert.That(await StatusAsync(HttpMethod.Get, $"{root}favicon.ico?code=x&state={State}"), Is.EqualTo(404));
            Assert.That(await StatusAsync(HttpMethod.Post, $"{callback.RedirectUri}?code=x&state={State}"), Is.EqualTo(404));
            Assert.That(waiting.IsCompleted, Is.False);

            await browser.GetStringAsync($"{callback.RedirectUri}?code=real&state={State}");
            Assert.That((await waiting).Code, Is.EqualTo("real"));
        }

        /// <summary>何も送らない接続がつながったままでも、結果を受け取れる。</summary>
        [Test]
        public async Task WaitAsync_SilentConnection_DoesNotBlock()
        {
            var waiting = callback.WaitAsync(State, stopping.Token);
            using var silent = new TcpClient();
            await silent.ConnectAsync(IPAddress.Loopback, callback.RedirectUri.Port);

            await AsyncAssert.CompletesWithinAsync(browser.GetStringAsync($"{callback.RedirectUri}?code=real&state={State}"), Limit);

            Assert.That((await waiting).Code, Is.EqualTo("real"));
        }

        /// <summary>取り消すと、待つのをやめる。</summary>
        [Test]
        public async Task WaitAsync_Canceled_Stops()
        {
            var waiting = callback.WaitAsync(State, stopping.Token);

            stopping.Cancel();

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await waiting);
        }

        /// <summary>戻り先は 127.0.0.1 の決まったパスで、2 つ目は、違うポートになる。</summary>
        [Test]
        public void Start_Twice_UsesAnotherPort()
        {
            using var second = SignInCallback.Start();

            Assert.That(callback.RedirectUri.ToString(), Does.Match(@"\Ahttp://127\.0\.0\.1:\d+/auth/callback\z"));
            Assert.That(second.RedirectUri.Port, Is.Not.EqualTo(callback.RedirectUri.Port));
        }

        /// <summary>この PC の、外から届く番地では待たない。</summary>
        [Test]
        public void Start_OtherAddress_IsNotListening()
        {
            foreach (var address in Dns.GetHostAddresses(Dns.GetHostName()))
            {
                if (address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(address)) continue;

                using var client = new TcpClient();
                Assert.Throws<SocketException>(() => client.Connect(address, callback.RedirectUri.Port));
            }
        }

        async Task<int> StatusAsync(HttpMethod method, string address)
        {
            using var request = new HttpRequestMessage(method, address);
            using var response = await browser.SendAsync(request);
            return (int)response.StatusCode;
        }
    }
}
