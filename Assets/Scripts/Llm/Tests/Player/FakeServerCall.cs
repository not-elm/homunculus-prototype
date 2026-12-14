using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Hmcs.Llm.Tests.Player
{
    /// <summary>偽の接続先に届いた、1 つの頼み。答えを送るのにも使う。</summary>
    internal sealed class FakeServerCall
    {
        const string HeadEnd = "\r\n\r\n";

        static readonly TimeSpan CloseCheckInterval = TimeSpan.FromMilliseconds(10);

        readonly TcpClient client;

        FakeServerCall(TcpClient client, string head, string body)
        {
            this.client = client;
            Head = head;
            Body = body;
        }

        static Encoding HeadEncoding => Encoding.GetEncoding("iso-8859-1");

        /// <summary>1 行目とヘッダー。</summary>
        internal string Head { get; }

        /// <summary>本文。</summary>
        internal string Body { get; }

        /// <summary>本文を JSON として読んだもの。日付の形の文も、文のまま残す。</summary>
        internal JObject Json
        {
            get
            {
                using var reader = new JsonTextReader(new StringReader(Body)) { DateParseHandling = DateParseHandling.None };
                return JObject.Load(reader);
            }
        }

        /// <summary>次の頼みを 1 つ受け取る。</summary>
        /// <param name="client">頼みが届く接続。</param>
        /// <returns>届いた頼み。その前に接続が切れたら null。</returns>
        internal static async Task<FakeServerCall> ReceiveAsync(TcpClient client)
        {
            var received = new MemoryStream();
            var buffer = new byte[8192];
            int count;
            while ((count = await client.GetStream().ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false)) > 0)
            {
                received.Write(buffer, 0, count);
                if (TryParse(client, received.ToArray()) is { } call) return call;
            }

            return null;
        }

        /// <summary>ヘッダーと本文が最後まで届いていれば、頼みとして読む。</summary>
        /// <param name="client">頼みが届いた接続。</param>
        /// <param name="received">これまでに届いた中身。</param>
        static FakeServerCall TryParse(TcpClient client, byte[] received)
        {
            var all = HeadEncoding.GetString(received);
            var headLength = all.IndexOf(HeadEnd, StringComparison.Ordinal);
            if (headLength < 0) return null;

            var head = all.Substring(0, headLength);
            var bodyStart = headLength + HeadEnd.Length;
            var length = Regex.Match(head, @"Content-Length: (\d+)", RegexOptions.IgnoreCase);
            var bodyLength = length.Success ? int.Parse(length.Groups[1].Value) : 0;
            if (received.Length < bodyStart + bodyLength) return null;

            return new FakeServerCall(client, head, Encoding.UTF8.GetString(received, bodyStart, bodyLength));
        }

        /// <summary>まとめて答える。</summary>
        /// <param name="status">状態コード。</param>
        /// <param name="body">答えの本文。</param>
        /// <param name="extraHeaders">加えるヘッダー。1 行ごとに改行（CRLF）で終える。</param>
        internal Task SendAsync(int status, string body, string extraHeaders = "")
        {
            var length = Encoding.UTF8.GetByteCount(body);
            return WriteAsync(
                $"HTTP/1.1 {status} Test\r\nContent-Type: application/json\r\nContent-Length: {length}\r\n{extraHeaders}\r\n{body}");
        }

        /// <summary>まだ続きがあることにして、本文の途中までを送る。</summary>
        /// <param name="part">送る、本文の途中まで。</param>
        internal Task SendPartAsync(string part)
        {
            const int missing = 100;
            var length = Encoding.UTF8.GetByteCount(part) + missing;
            return WriteAsync($"HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: {length}\r\n\r\n{part}");
        }

        /// <summary>文章を 1 つ送るたびに待ちながら、終わりの知らせまで送る。</summary>
        /// <param name="texts">順に送る文章。</param>
        /// <param name="waitAsync">1 つ送るたびに待つ処理。</param>
        internal async Task SendTextsAsync(IEnumerable<string> texts, Func<Task> waitAsync)
        {
            await StartEventsAsync();
            foreach (var text in texts)
            {
                await SendEventAsync(FakeEvents.Text(text));
                await waitAsync();
            }

            await SendEventAsync(FakeEvents.Completed());
            await EndEventsAsync();
        }

        /// <summary>少しずつ答え始める。</summary>
        internal Task StartEventsAsync()
        {
            return WriteAsync("HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\nTransfer-Encoding: chunked\r\n\r\n");
        }

        /// <summary>知らせを 1 つ送る。</summary>
        /// <param name="data"><see cref="FakeEvents"/> で作った知らせ。</param>
        internal Task SendEventAsync(string data)
        {
            return SendRawEventAsync(data, $"event: {(string)JObject.Parse(data)["type"]}\n");
        }

        /// <summary>JSON かどうかを確かめずに、知らせを 1 つ送る。</summary>
        /// <param name="data">知らせの中身。</param>
        /// <param name="eventLine">中身の前に入れる、知らせの名前の行。改行で終える。なければ空にする。</param>
        internal Task SendRawEventAsync(string data, string eventLine = "")
        {
            var text = $"{eventLine}data: {data}\n\n";
            return WriteAsync($"{Encoding.UTF8.GetByteCount(text):x}\r\n{text}\r\n");
        }

        /// <summary>少しずつの答えを終える。</summary>
        internal Task EndEventsAsync()
        {
            return WriteAsync("0\r\n\r\n");
        }

        /// <summary>渡された知らせを続けて送り、答えを終える。</summary>
        /// <param name="events">送る知らせ。<see cref="FakeEvents"/> で作る。</param>
        internal async Task SendEventsAsync(params string[] events)
        {
            await StartEventsAsync().ConfigureAwait(false);
            foreach (var data in events) await SendEventAsync(data).ConfigureAwait(false);
            await EndEventsAsync().ConfigureAwait(false);
        }

        /// <summary>答えの途中でも、接続を切る。</summary>
        internal void Cut()
        {
            client.Dispose();
        }

        /// <summary>頼んだ側が接続を閉じるまで待つ。</summary>
        internal async Task WaitForCloseAsync()
        {
            var socket = client.Client;
            while (!(socket.Poll(0, SelectMode.SelectRead) && socket.Available == 0))
            {
                await Task.Delay(CloseCheckInterval).ConfigureAwait(false);
            }
        }

        Task WriteAsync(string text)
        {
            var bytes = Encoding.UTF8.GetBytes(text);
            return client.GetStream().WriteAsync(bytes, 0, bytes.Length);
        }
    }
}
