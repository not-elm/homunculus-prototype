using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Hmcs.Llm.OpenAI
{
    /// <summary>応答 1 つの本文を読む。読んでいる途中で頼みが止まったら、応答を捨てて、読むのをやめる。</summary>
    internal sealed class OpenAIResponse : IDisposable
    {
        const int BufferLength = 4096;

        readonly HttpResponseMessage message;
        readonly StreamReader body;
        readonly RequestLifetime lifetime;
        readonly CancellationTokenRegistration discarding;

        OpenAIResponse(HttpResponseMessage message, Stream body, RequestLifetime lifetime)
        {
            this.message = message;
            this.lifetime = lifetime;
            this.body = new StreamReader(body, Encoding.UTF8);

            // NOTE: Mono では、本文を読んでいる間の CancellationToken が効かない。応答を捨てると、読むのが止まる。
            discarding = lifetime.Token.Register(() => Task.Run(message.Dispose));
        }

        /// <summary>状態コード。</summary>
        internal int Status => (int)message.StatusCode;

        /// <summary>接続先が、頼みを受け付けたか。</summary>
        internal bool IsSuccess => message.IsSuccessStatusCode;

        /// <summary>頼みを送り、応答の本文が読めるようになるまで待つ。</summary>
        /// <param name="client">頼みを送るのに使うもの。</param>
        /// <param name="request">送る頼み。</param>
        /// <param name="lifetime">この頼みを、いつ止めるかを受け持つもの。</param>
        internal static async Task<OpenAIResponse> SendAsync(
            HttpClient client,
            HttpRequestMessage request,
            RequestLifetime lifetime)
        {
            var message = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, lifetime.Token)
                .ConfigureAwait(false);
            lifetime.NoteArrival();
            return new OpenAIResponse(message, await message.Content.ReadAsStreamAsync().ConfigureAwait(false), lifetime);
        }

        /// <summary>接続先が誤りを返していれば、その失敗を投げる。</summary>
        /// <exception cref="LlmException">接続先が誤りを返した。</exception>
        internal async Task ThrowIfFailedAsync()
        {
            if (!IsSuccess) throw OpenAIFailure.FromStatus(message, await ReadAllAsync().ConfigureAwait(false));
        }

        /// <summary>本文の次の 1 行を読む。</summary>
        /// <returns>改行を除いた行。本文が終わっていれば null。</returns>
        internal async Task<string> ReadLineAsync()
        {
            var line = await body.ReadLineAsync().ConfigureAwait(false);
            lifetime.NoteArrival();
            return line;
        }

        /// <summary>本文の全体を読む。<see cref="ReadLineAsync"/> と一緒には使わない。</summary>
        /// <exception cref="IOException">本文の途中で、接続が切れた。</exception>
        internal async Task<string> ReadAllAsync()
        {
            using var received = new MemoryStream();
            var buffer = new byte[BufferLength];
            int count;
            while ((count = await body.BaseStream.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false)) > 0)
            {
                lifetime.NoteArrival();
                received.Write(buffer, 0, count);
            }

            // NOTE: Mono は、知らされた長さより前に接続が切れても、エラーにせずに本文の終わりとして扱う。
            if (received.Length < message.Content.Headers.ContentLength) throw new IOException("本文の途中で、接続が切れました。");

            return Encoding.UTF8.GetString(received.GetBuffer(), 0, (int)received.Length);
        }

        /// <summary>応答を捨てる。最後まで読んでいなくても、待たされない。</summary>
        public void Dispose()
        {
            discarding.Dispose();
            body.Dispose();
            message.Dispose();
        }
    }
}
