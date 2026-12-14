using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;

namespace Hmcs.Llm.Tests.Player
{
    /// <summary>127.0.0.1 で待つ、偽の接続先。届いた頼みを記録し、渡された処理で答える。</summary>
    internal sealed class FakeServer : IDisposable
    {
        readonly TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
        readonly ConcurrentQueue<FakeServerCall> calls = new ConcurrentQueue<FakeServerCall>();
        readonly ConcurrentBag<TcpClient> clients = new ConcurrentBag<TcpClient>();
        readonly Func<FakeServerCall, Task> respond;

        /// <summary>空いているポートで待ち始める。</summary>
        /// <param name="respond">頼みが 1 つ届くたびに、メインスレッドの外で呼ばれる。</param>
        internal FakeServer(Func<FakeServerCall, Task> respond)
        {
            this.respond = respond;
            listener.Start();
            Address = new Uri($"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/v1/");
            Task.Run(AcceptAsync);
        }

        /// <summary>この接続先の URL。</summary>
        internal Uri Address { get; }

        /// <summary>届いた頼み。届いた順に並ぶ。</summary>
        internal IReadOnlyList<FakeServerCall> Calls => calls.ToArray();

        /// <summary>待つのをやめ、つながっている接続をすべて切る。</summary>
        public void Dispose()
        {
            listener.Stop();
            foreach (var client in clients) client.Dispose();
        }

        async Task AcceptAsync()
        {
            try
            {
                while (true)
                {
                    var client = await listener.AcceptTcpClientAsync().ConfigureAwait(false);
                    clients.Add(client);
                    _ = Task.Run(() => ServeAsync(client));
                }
            }
            catch (Exception error) when (IsClosed(error))
            {
            }
        }

        /// <summary>1 本の接続で届く頼みに、接続が切れるまで順に答える。</summary>
        /// <param name="client">頼みが届く接続。</param>
        async Task ServeAsync(TcpClient client)
        {
            try
            {
                while (await FakeServerCall.ReceiveAsync(client).ConfigureAwait(false) is { } call)
                {
                    calls.Enqueue(call);
                    await respond(call).ConfigureAwait(false);
                }
            }
            catch (Exception error) when (IsClosed(error))
            {
            }
        }

        static bool IsClosed(Exception error)
        {
            return error is IOException or SocketException or ObjectDisposedException or InvalidOperationException;
        }
    }
}
