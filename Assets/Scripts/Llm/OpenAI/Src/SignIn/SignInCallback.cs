using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Hmcs.Llm.OpenAI
{
    /// <summary>127.0.0.1 で待ち、ブラウザーが戻ってきた結果を 1 つ受け取る。</summary>
    internal sealed class SignInCallback : IDisposable
    {
        const int PreferredPort = 1455;
        const int AnyPort = 0;
        const int MaxHeadLength = 16384;
        const string Path = "/auth/callback";
        const string HeadEnd = "\r\n\r\n";

        static readonly TimeSpan ReadLimit = TimeSpan.FromSeconds(10);

        readonly TcpListener listener;
        readonly TaskCompletionSource<SignInCallbackResult> received =
            new TaskCompletionSource<SignInCallbackResult>(TaskCreationOptions.RunContinuationsAsynchronously);

        SignInCallback(TcpListener listener)
        {
            this.listener = listener;
            RedirectUri = new Uri($"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}{Path}");
        }

        /// <summary>ブラウザーが戻ってくる先。</summary>
        internal Uri RedirectUri { get; }

        /// <summary>待つ口を開く。決まったポートがふさがっていれば、空いているポートにする。</summary>
        /// <exception cref="SocketException">どのポートも開けない。</exception>
        internal static SignInCallback Start()
        {
            return TryListen(PreferredPort) ?? new SignInCallback(Listen(AnyPort));
        }

        /// <summary>結果が届くまで待つ。合言葉の違う結果は、断って、待ち続ける。</summary>
        /// <param name="state">始めたサインインの合言葉。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <exception cref="OperationCanceledException">取り消された。</exception>
        internal async Task<SignInCallbackResult> WaitAsync(string state, CancellationToken cancellationToken)
        {
            using var canceling = cancellationToken.Register(() => received.TrySetCanceled(cancellationToken));
            _ = Task.Run(() => AcceptAsync(state));
            return await received.Task.ConfigureAwait(false);
        }

        /// <summary>待つ口を閉じる。</summary>
        public void Dispose()
        {
            listener.Stop();
        }

        static SignInCallback TryListen(int port)
        {
            try
            {
                return new SignInCallback(Listen(port));
            }
            catch (SocketException)
            {
                return null;
            }
        }

        static TcpListener Listen(int port)
        {
            var listener = new TcpListener(IPAddress.Loopback, port) { ExclusiveAddressUse = true };
            listener.Start();
            return listener;
        }

        async Task AcceptAsync(string state)
        {
            try
            {
                while (!received.Task.IsCompleted)
                {
                    var client = await listener.AcceptTcpClientAsync().ConfigureAwait(false);
                    _ = Task.Run(() => ServeAsync(client, state));
                }
            }
            catch (Exception error) when (IsClosed(error))
            {
                received.TrySetException(new SignInException(ChatGptNotice.SignInFailed, "ブラウザーを待つ口が閉じました。"));
                _ = received.Task.Exception;
            }
        }

        async Task ServeAsync(TcpClient client, string state)
        {
            // NOTE: Mono では、読んでいる間の CancellationToken が効かない。時間が来たら接続ごと閉じて、読むのをやめさせる。
            using var limit = new CancellationTokenSource(ReadLimit);
            using var closing = limit.Token.Register(client.Dispose);
            try
            {
                using (client)
                {
                    var result = ReadResult(await ReadHeadAsync(client).ConfigureAwait(false), state, out var status);
                    await SendPageAsync(client, status, PageFor(result)).ConfigureAwait(false);
                    if (result != null) received.TrySetResult(result);
                }
            }
            catch (Exception error) when (IsClosed(error))
            {
            }
        }

        static async Task<string> ReadHeadAsync(TcpClient client)
        {
            var head = new StringBuilder();
            var buffer = new byte[4096];
            while (head.Length < MaxHeadLength)
            {
                var count = await client.GetStream().ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false);
                if (count == 0) break;

                head.Append(Encoding.ASCII.GetString(buffer, 0, count));
                if (head.ToString().Contains(HeadEnd)) break;
            }

            return head.ToString();
        }

        /// <summary>届いた頼みから、結果を読む。</summary>
        /// <param name="head">頼みの、1 行目とヘッダー。</param>
        /// <param name="state">始めたサインインの合言葉。</param>
        /// <param name="status">ブラウザーに返す状態コード。</param>
        /// <returns>結果。このサインインへの答えでなければ null。</returns>
        static SignInCallbackResult ReadResult(string head, string state, out int status)
        {
            var line = head.Split(new[] { "\r\n" }, StringSplitOptions.None)[0].Split(' ');
            var target = line.Length == 3 && line[0] == "GET" ? line[1].Split(new[] { '?' }, 2) : Array.Empty<string>();
            status = 404;
            if (target.Length == 0 || target[0] != Path) return null;

            status = 400;
            var values = ReadPairs(target.Length == 2 ? target[1] : "");
            if (Find(values, "state") != state) return null;

            var result = new SignInCallbackResult(Find(values, "code"), Find(values, "client_id"), Find(values, "error"));
            if (result.Code == null && result.Error == null) return null;

            status = 200;
            return result;
        }

        static ILookup<string, string> ReadPairs(string query)
        {
            return query.Split('&').Select(pair => pair.Split(new[] { '=' }, 2)).Where(pair => pair.Length == 2)
                .ToLookup(pair => Unescape(pair[0]), pair => Unescape(pair[1]));
        }

        static string Find(ILookup<string, string> values, string name)
        {
            return values[name].FirstOrDefault(value => value.Length > 0);
        }

        static string Unescape(string text)
        {
            return Uri.UnescapeDataString(text.Replace('+', ' '));
        }

        static string PageFor(SignInCallbackResult result)
        {
            if (result == null) return "";

            return SignInPage.Create(result.Error == null ? "サインインの結果を受け取りました" : "サインインをやめました");
        }

        static Task SendPageAsync(TcpClient client, int status, string page)
        {
            var body = Encoding.UTF8.GetBytes(page);
            var head = string.Join("\r\n", new[]
            {
                $"HTTP/1.1 {status} {(status == 200 ? "OK" : "Refused")}",
                "Content-Type: text/html; charset=utf-8",
                $"Content-Length: {body.Length}",
                "Cache-Control: no-store",
                "Referrer-Policy: no-referrer",
                "Connection: close"
            });
            var bytes = Encoding.ASCII.GetBytes(head + HeadEnd).Concat(body).ToArray();
            return client.GetStream().WriteAsync(bytes, 0, bytes.Length);
        }

        static bool IsClosed(Exception error)
        {
            return error is IOException or SocketException or ObjectDisposedException or InvalidOperationException;
        }
    }
}
