using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Hmcs.Llm.OpenAI
{
    public sealed partial class ChatGptSession
    {
        static readonly TimeSpan RenewalMargin = TimeSpan.FromMinutes(5);

        readonly object renewalGate = new object();
        volatile Task<string> renewing;

        /// <inheritdoc />
        async Task<string> IChatGptAccess.GetTokenAsync(string rejected, CancellationToken cancellationToken)
        {
            var current = credential;
            if (current?.RefreshToken == null) throw NotSignedIn();

            return IsUsable(current, rejected)
                ? current.AccessToken
                : await WaitAsync(StartRenewal(rejected), cancellationToken).ConfigureAwait(false);
        }

        /// <inheritdoc />
        void IChatGptAccess.NoteUsage(bool isLimited)
        {
            UniTask.Post(() => ShowUsage(isLimited));
        }

        void ShowUsage(bool isLimited)
        {
            if (closing.IsCancellationRequested || State != ChatGptSessionState.SignedIn || IsUsageLimited == isLimited) return;

            IsUsageLimited = isLimited;
            Changed?.Invoke();
        }

        /// <summary>鍵の更新を始める。すでに始まっていれば、それを一緒に待つ。</summary>
        /// <param name="rejected">接続先に断られた鍵。なければ null。</param>
        Task<string> StartRenewal(string rejected)
        {
            lock (renewalGate)
            {
                if (renewing == null || renewing.IsCompleted) renewing = Task.Run(() => RenewAsync(rejected));
                return renewing;
            }
        }

        async Task<string> RenewAsync(string rejected)
        {
            try
            {
                using (await file.LockAsync(closing.Token).ConfigureAwait(false))
                {
                    var latest = ReadLatest();
                    if (latest?.RefreshToken == null) throw EndSignIn(latest);
                    if (!IsUsable(latest, rejected)) latest = await RefreshAsync(latest).ConfigureAwait(false);

                    credential = latest;
                    return latest.AccessToken;
                }
            }
            catch (Exception error) when (IsStorageError(error) && !(error is LlmException))
            {
                throw new LlmException(LlmFailureKind.Temporary, "サインインの記録を開けません。", error);
            }
        }

        /// <summary>接続先に鍵を新しくしてもらい、置く。もう使えない鍵だと返されたら、サインインを終わらせる。</summary>
        /// <param name="latest">いちばん新しい記録。</param>
        async Task<Credential> RefreshAsync(Credential latest)
        {
            try
            {
                var tokens = await server.RefreshAsync(latest.ClientId, latest.RefreshToken, CancellationToken.None).ConfigureAwait(false);
                var renewed = latest.WithTokens(tokens);
                TrySave(renewed);
                return renewed;
            }
            catch (AuthRejectedException error) when (error.IsTokenUnusable)
            {
                TrySave(latest.WithoutTokens());
                throw EndSignIn(latest.WithoutTokens());
            }
            catch (AuthRejectedException error)
            {
                throw new LlmException(LlmFailureKind.NeedsUserAction, error.Message);
            }
        }

        void TrySave(Credential changed)
        {
            try
            {
                Save(changed);
            }
            catch (Exception error) when (IsStorageError(error))
            {
                KeepUnsaved(changed, error);
            }
        }

        /// <summary>置けなかった記録を、アプリが動いている間だけ覚えておく。</summary>
        /// <param name="changed">置けなかった記録。</param>
        /// <param name="error">置けなかった理由。</param>
        void KeepUnsaved(Credential changed, Exception error)
        {
            credential = changed;
            isUnsaved = true;
            Debug.LogWarning($"{LogPrefix} サインインの記録を置けない。次の起動で、サインインが切れていることがある（{Describe(error)}）。");
        }

        /// <summary>使えない鍵を忘れ、サインインが切れたことにする。</summary>
        /// <param name="remaining">鍵を除いた記録。なければ null。</param>
        /// <returns>頼んだ側に投げる失敗。</returns>
        LlmException EndSignIn(Credential remaining)
        {
            credential = remaining;
            UniTask.Post(ShowExpired);
            return NotSignedIn();
        }

        void ShowExpired()
        {
            if (State != ChatGptSessionState.SignedIn || credential?.RefreshToken != null) return;

            Debug.LogWarning($"{LogPrefix} サインインが切れた。もう一度サインインするまで、AI には頼めない。");
            Move(ChatGptSessionState.SignedOut, ChatGptNotice.Expired);
        }

        bool IsUsable(Credential current, string rejected)
        {
            return current.AccessToken != null
                && current.AccessToken != rejected
                && current.ExpiresAt - clock() > RenewalMargin;
        }

        static LlmException NotSignedIn()
        {
            return new LlmException(LlmFailureKind.NeedsUserAction, "ChatGPT にサインインしていません。");
        }

        /// <summary>仕事が終わるか、取り消されるまで待つ。取り消されても、仕事は止めない。</summary>
        /// <param name="task">待つ仕事。</param>
        /// <param name="cancellationToken">待つのをやめる合図。</param>
        static async Task<T> WaitAsync<T>(Task<T> task, CancellationToken cancellationToken)
        {
            var canceled = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            using (cancellationToken.Register(() => canceled.TrySetCanceled(cancellationToken)))
            {
                var first = await Task.WhenAny(task, canceled.Task).ConfigureAwait(false);
                return await first.ConfigureAwait(false);
            }
        }
    }
}
