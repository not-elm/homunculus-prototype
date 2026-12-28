using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Hmcs.Llm.OpenAI
{
    /// <summary>OpenAI への接続。通信を受け持ち、ここからモデルを作る。鍵は、頼むたびに、サインインの持ち主からもらう。</summary>
    /// <remarks>
    /// 作った側が持ち主になり、使い終わったら閉じる。どのメンバーも、メインスレッドから呼ぶ。
    /// 閉じると、途中の頼みは取り消しとして終わる。
    /// </remarks>
    public sealed class OpenAIConnection : IDisposable
    {
        const int MaxConnections = 16;

        static readonly Uri ServiceAddress = new Uri("https://api.openai.com/v1/");
        static readonly TimeSpan DefaultSilenceLimit = TimeSpan.FromSeconds(120);

        readonly CancellationTokenSource closing = new CancellationTokenSource();
        readonly HttpClient client = CreateClient();
        readonly IChatGptAccess access;
        readonly Uri address;
        readonly TimeSpan silenceLimit;

        /// <summary>接続を作る。まだ何も送らない。サインインしていなくても作れて、頼むと断られる。</summary>
        /// <param name="session">契約枠で頼むための、ChatGPT のサインイン。持ち主は、渡した側のままである。</param>
        public OpenAIConnection(ChatGptSession session) : this(session, ServiceAddress, DefaultSilenceLimit)
        {
        }

        /// <summary>接続先と、何も届かないまま待つ時間の上限を変えて、接続を作る。テストで使う。</summary>
        /// <param name="access">鍵を渡すもの。</param>
        /// <param name="address">接続先の URL。「/」で終える。</param>
        /// <param name="silenceLimit">何も届かないまま待つ時間の上限。</param>
        internal OpenAIConnection(IChatGptAccess access, Uri address, TimeSpan silenceLimit)
        {
            this.access = access ?? throw new ArgumentNullException(nameof(access));
            this.address = address;
            this.silenceLimit = silenceLimit;
        }

        /// <summary>文章と JSON の答えを頼むモデルを作る。</summary>
        /// <param name="modelName">OpenAI のモデルの名前。正しいかどうかは、頼むまで分からない。</param>
        /// <exception cref="ArgumentException">名前が空である。</exception>
        public ILanguageModel CreateLanguageModel(string modelName)
        {
            return new OpenAILanguageModel(this, RequireFilled(modelName, nameof(modelName)));
        }

        /// <summary>途中の頼みを取り消して、接続を閉じる。何度呼んでもよい。</summary>
        public void Dispose()
        {
            closing.Cancel();
            client.Dispose();
        }

        /// <summary>頼みを 1 つ始める。頼める状態でなければ、ここで断る。</summary>
        /// <param name="cancellationToken">呼ぶ側の取り消しの合図。</param>
        internal RequestLifetime Begin(CancellationToken cancellationToken)
        {
            if (!PlayerLoopHelper.IsMainThread)
            {
                throw new InvalidOperationException("言語モデルには、メインスレッドから頼んでください。");
            }

            if (closing.IsCancellationRequested) throw new ObjectDisposedException(nameof(OpenAIConnection));
            cancellationToken.ThrowIfCancellationRequested();

            return new RequestLifetime(silenceLimit, cancellationToken, closing.Token);
        }

        /// <summary>メインスレッドの外で、頼みを送り、応答を読む。</summary>
        /// <param name="path">送り先のパス。接続先の URL からの相対パスで渡す。</param>
        /// <param name="createBody">送る JSON を作る処理。</param>
        /// <param name="read">応答を読む処理。受け取った応答を外へ持ち出さない。</param>
        /// <param name="lifetime">この頼みを、いつ止めるかを受け持つもの。</param>
        internal Task<T> PostAsync<T>(
            string path,
            Func<JObject> createBody,
            Func<OpenAIResponse, Task<T>> read,
            RequestLifetime lifetime)
        {
            return Task.Run(() => lifetime.GuardAsync(() => SendAndReadAsync(path, createBody, read, lifetime)));
        }

        async Task<T> SendAndReadAsync<T>(
            string path,
            Func<JObject> createBody,
            Func<OpenAIResponse, Task<T>> read,
            RequestLifetime lifetime)
        {
            // NOTE: 初めの値の 2 では、3 つ目から待たされる。使わない間に初めの値へ戻るので、毎回決める。
            ServicePointManager.FindServicePoint(address).ConnectionLimit = MaxConnections;

            using var response = await SendAsync(path, createBody().ToString(Formatting.None), lifetime).ConfigureAwait(false);
            try
            {
                await response.ThrowIfFailedAsync().ConfigureAwait(false);
                var answer = await read(response).ConfigureAwait(false);
                access.NoteUsage(false);
                return answer;
            }
            catch (LlmException error) when (error.Kind == LlmFailureKind.UsageLimitReached)
            {
                access.NoteUsage(true);
                throw;
            }
        }

        /// <summary>頼みを送る。鍵を断られたら、鍵を新しくして、1 度だけ送り直す。</summary>
        /// <param name="path">送り先のパス。</param>
        /// <param name="body">送る JSON。</param>
        /// <param name="lifetime">この頼みを、いつ止めるかを受け持つもの。</param>
        async Task<OpenAIResponse> SendAsync(string path, string body, RequestLifetime lifetime)
        {
            var token = await access.GetTokenAsync(null, lifetime.Token).ConfigureAwait(false);
            var response = await SendOnceAsync(path, body, token, lifetime).ConfigureAwait(false);
            if (response.Status != (int)HttpStatusCode.Unauthorized) return response;

            response.Dispose();
            token = await access.GetTokenAsync(token, lifetime.Token).ConfigureAwait(false);
            return await SendOnceAsync(path, body, token, lifetime).ConfigureAwait(false);
        }

        async Task<OpenAIResponse> SendOnceAsync(string path, string body, string token, RequestLifetime lifetime)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(address, path))
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return await OpenAIResponse.SendAsync(client, request, lifetime).ConfigureAwait(false);
        }

        /// <summary>別の URL へ移されず、時間の上限を持たない、通信に使うものを作る。</summary>
        /// <remarks>上限は、<see cref="RequestLifetime"/> が受け持つ。</remarks>
        internal static HttpClient CreateClient()
        {
            return new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = Timeout.InfiniteTimeSpan };
        }

        static string RequireFilled(string value, string paramName)
        {
            return !string.IsNullOrWhiteSpace(value) ? value : throw new ArgumentException("空にはできません。", paramName);
        }
    }
}
