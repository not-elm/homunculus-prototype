using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Hmcs.Llm.OpenAI
{
    /// <summary>ChatGPT のサインイン。状態と鍵の持ち主で、契約枠で頼むための鍵を <see cref="OpenAIConnection"/> に渡す。</summary>
    /// <remarks>
    /// 作った側が持ち主になり、使い終わったら閉じる。公開のメンバーは、メインスレッドから呼ぶ。
    /// 鍵、合言葉、URL、メールアドレスは、ログにも、エラーの文にも出さない。
    /// </remarks>
    public sealed partial class ChatGptSession : IDisposable, IChatGptAccess
    {
        const string LogPrefix = "[SignIn]";

        static readonly TimeSpan DefaultBrowserLimit = TimeSpan.FromMinutes(10);
        static readonly TimeSpan DefaultSilenceLimit = TimeSpan.FromSeconds(30);

        readonly CancellationTokenSource closing = new CancellationTokenSource();
        readonly AuthAddresses addresses;
        readonly Action<Uri> openBrowser;
        readonly Func<DateTimeOffset> clock;
        readonly TimeSpan browserLimit;
        readonly CredentialFile file;
        readonly AuthServer server;
        volatile Credential credential;
        volatile bool isUnsaved;

        /// <summary>サインインしていない状態で作る。まだ何も読まず、何も送らない。</summary>
        /// <param name="directory">サインインの記録を置く、すでにあるフォルダー。</param>
        /// <param name="openBrowser">URL を、OS の既定のブラウザーで開く処理。</param>
        public ChatGptSession(string directory, Action<Uri> openBrowser) : this(
            directory, AuthAddresses.Official, openBrowser, () => DateTimeOffset.UtcNow, DefaultBrowserLimit, DefaultSilenceLimit)
        {
        }

        /// <summary>接続先、時計、待つ時間を変えて作る。テストで使う。</summary>
        /// <param name="directory">サインインの記録を置く、すでにあるフォルダー。</param>
        /// <param name="addresses">認証の接続先。</param>
        /// <param name="openBrowser">URL を、ブラウザーで開く処理。</param>
        /// <param name="clock">今の時刻。どのスレッドからも呼ばれる。</param>
        /// <param name="browserLimit">ブラウザーから戻ってくるのを待つ上限。</param>
        /// <param name="silenceLimit">認証の接続先から、何も届かないまま待つ上限。</param>
        internal ChatGptSession(
            string directory,
            AuthAddresses addresses,
            Action<Uri> openBrowser,
            Func<DateTimeOffset> clock,
            TimeSpan browserLimit,
            TimeSpan silenceLimit)
        {
            this.addresses = addresses;
            this.openBrowser = openBrowser;
            this.clock = clock;
            this.browserLimit = browserLimit;
            file = new CredentialFile(directory);
            server = new AuthServer(addresses, clock, silenceLimit);
        }

        /// <summary>状態か、知らせることが変わったときに、メインスレッドで呼ばれる。</summary>
        public event Action Changed;

        /// <summary>つながりの状態。</summary>
        public ChatGptSessionState State { get; private set; }

        /// <summary>利用者に知らせること。</summary>
        public ChatGptNotice Notice { get; private set; }

        /// <summary>契約枠の上限で断られたあと、まだ頼みが成功していないか。</summary>
        public bool IsUsageLimited { get; private set; }

        /// <summary>使っているアカウントのメールアドレス。画面に出すためだけに使う。サインアウトし終えたか、分からなければ null。</summary>
        public string Email =>
            State is ChatGptSessionState.SignedIn or ChatGptSessionState.SigningOut ? credential?.Email : null;

        /// <summary>前に使ったアカウントを覚えているか。</summary>
        public bool KnowsAccount => credential?.Subject != null;

        /// <summary>契約枠を使うことの説明を、これから見せるべきか。</summary>
        public bool IsIntroductionDue => State == ChatGptSessionState.SignedIn && !credential.HasSeenIntroduction;

        /// <summary>前のサインインを読み戻す。記録がないか、読めなければ、サインインしていない状態のままにする。</summary>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <exception cref="OperationCanceledException">取り消された。</exception>
        public async UniTask RestoreAsync(CancellationToken cancellationToken)
        {
            credential = await Task.Run(TryRead, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            var isSignedIn = credential?.RefreshToken != null;
            Move(isSignedIn ? ChatGptSessionState.SignedIn : ChatGptSessionState.SignedOut, ChatGptNotice.None);
        }

        /// <summary>契約枠を使うことの説明を、もう見せないようにする。</summary>
        public async UniTask FinishIntroductionAsync()
        {
            credential = credential.WithIntroductionSeen();
            Changed?.Invoke();
            try
            {
                await Task.Run(() => ChangeFileAsync(latest => latest.WithIntroductionSeen()));
            }
            catch (Exception error) when (IsStorageError(error))
            {
                Debug.LogWarning($"{LogPrefix} 説明を見せたことを残せない。次の起動で、もう一度出る（{Describe(error)}）。");
            }
        }

        /// <summary>待っているサインインをやめて、閉じる。途中の鍵の更新は、終わらせてから閉じる。何度呼んでもよい。</summary>
        public void Dispose()
        {
            closing.Cancel();
            _ = CloseServerAsync();
        }

        async Task CloseServerAsync()
        {
            // NOTE: 更新の途中で通信を切ると、接続先だけが新しい鍵に替わり、次の起動でサインインが切れる。
            if (renewing is { } unfinished) await Task.WhenAny(unfinished).ConfigureAwait(false);
            server.Dispose();
        }

        Credential TryRead()
        {
            try
            {
                return file.Read();
            }
            catch (Exception error) when (IsStorageError(error))
            {
                Debug.LogWarning($"{LogPrefix} サインインの記録を開けない（{Describe(error)}）。");
                return null;
            }
        }

        /// <summary>いちばん新しい記録を返す。ほかのアプリが変えたかもしれないので、締め出してから、ファイルを読み直す。</summary>
        /// <returns>記録。まだなければ null。</returns>
        Credential ReadLatest()
        {
            return isUnsaved ? credential : file.Read();
        }

        void Save(Credential changed)
        {
            file.Write(changed);
            credential = changed;
            isUnsaved = false;
        }

        /// <summary>締め出している間に、記録を読み直して変え、置く。</summary>
        /// <param name="change">今の記録から、新しい記録を作る処理。</param>
        async Task ChangeFileAsync(Func<Credential, Credential> change)
        {
            using (await file.LockAsync(closing.Token).ConfigureAwait(false))
            {
                Save(change(ReadLatest() ?? credential));
            }
        }

        void Move(ChatGptSessionState state, ChatGptNotice notice)
        {
            if (closing.IsCancellationRequested) return;

            if (state != ChatGptSessionState.SignedIn) IsUsageLimited = false;
            State = state;
            Notice = notice;
            Changed?.Invoke();
        }

        static bool IsStorageError(Exception error)
        {
            return error is IOException or UnauthorizedAccessException or LlmException;
        }

        /// <summary>ログに出してよい説明を作る。ほかから来た例外の文には、URL が入ることがあるので、型の名前だけにする。</summary>
        /// <param name="error">起きた例外。</param>
        static string Describe(Exception error)
        {
            return error is SignInException or AuthRejectedException or LlmException ? error.Message : error.GetType().Name;
        }
    }
}
