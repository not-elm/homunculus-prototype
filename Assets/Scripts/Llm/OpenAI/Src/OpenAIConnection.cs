using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Hmcs.Llm.OpenAI
{
    /// <summary>OpenAI への接続。API キーと通信を受け持ち、ここからモデルを作る。</summary>
    /// <remarks>
    /// 作った側が持ち主になり、使い終わったら閉じる。どのメンバーも、メインスレッドから呼ぶ。
    /// 閉じると、途中の頼みは取り消しとして終わる。
    /// </remarks>
    public sealed class OpenAIConnection : IDisposable
    {
        const int MaxConnections = 16;
        const string ApiKeyPattern = @"\A[\x21-\x7E]+\z";

        static readonly Uri ServiceAddress = new Uri("https://api.openai.com/v1/");
        static readonly TimeSpan DefaultSilenceLimit = TimeSpan.FromSeconds(120);

        readonly CancellationTokenSource closing = new CancellationTokenSource();
        readonly HttpClient client;
        readonly Uri address;
        readonly TimeSpan silenceLimit;

        /// <summary>API キーを確かめて、接続を作る。まだ何も送らない。</summary>
        /// <param name="apiKey">OpenAI の API キー。</param>
        /// <exception cref="ArgumentException">API キーが空か、使えない文字を含んでいる。</exception>
        public OpenAIConnection(string apiKey) : this(apiKey, ServiceAddress, DefaultSilenceLimit)
        {
        }

        /// <summary>接続先と、何も届かないまま待つ時間の上限を変えて、接続を作る。テストで使う。</summary>
        /// <param name="apiKey">API キー。</param>
        /// <param name="address">接続先の URL。「/」で終える。</param>
        /// <param name="silenceLimit">何も届かないまま待つ時間の上限。</param>
        internal OpenAIConnection(string apiKey, Uri address, TimeSpan silenceLimit)
        {
            client = CreateClient(RequireUsableKey(apiKey, nameof(apiKey)));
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

        /// <summary>文章を埋め込みに変えるモデルを作る。</summary>
        /// <param name="modelName">OpenAI のモデルの名前。正しいかどうかは、頼むまで分からない。</param>
        /// <param name="dimensions">埋め込みの長さ。使える長さは、モデルごとに違う。</param>
        /// <exception cref="ArgumentException">名前が空であるか、長さが 1 より小さい。</exception>
        public IEmbeddingModel CreateEmbeddingModel(string modelName, int dimensions)
        {
            if (dimensions < 1) throw new ArgumentOutOfRangeException(nameof(dimensions), dimensions, "1 以上にします。");

            return new OpenAIEmbeddingModel(this, RequireFilled(modelName, nameof(modelName)), dimensions);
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

            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(address, path))
            {
                Content = new StringContent(createBody().ToString(Formatting.None), Encoding.UTF8, "application/json")
            };
            using var response = await OpenAIResponse.ReceiveAsync(client, request, lifetime).ConfigureAwait(false);
            return await read(response).ConfigureAwait(false);
        }

        static HttpClient CreateClient(string apiKey)
        {
            var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
            {
                Timeout = Timeout.InfiniteTimeSpan
            };
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            return client;
        }

        /// <summary>見える ASCII 文字だけの API キーかを確かめる。</summary>
        /// <remarks><see cref="HttpClient"/> は、改行や日本語を含むキーも、断らずにそのまま送ってしまう。</remarks>
        /// <param name="apiKey">確かめる API キー。</param>
        /// <param name="paramName">例外に入れる、引数の名前。</param>
        static string RequireUsableKey(string apiKey, string paramName)
        {
            return apiKey != null && Regex.IsMatch(apiKey, ApiKeyPattern)
                ? apiKey
                : throw new ArgumentException("API キーが空か、使えない文字を含んでいます。", paramName);
        }

        static string RequireFilled(string value, string paramName)
        {
            return !string.IsNullOrWhiteSpace(value) ? value : throw new ArgumentException("空にはできません。", paramName);
        }
    }
}
