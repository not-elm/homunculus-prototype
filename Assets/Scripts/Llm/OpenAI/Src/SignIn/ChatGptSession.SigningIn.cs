using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Hmcs.Llm.OpenAI
{
    public sealed partial class ChatGptSession
    {
        /// <summary>ブラウザーを開いてサインインし、終わるまで待つ。できなかった理由は <see cref="Notice"/> で分かる。</summary>
        /// <param name="asNewAccount">覚えているアカウントで続けずに、新しい登録として始めるか。</param>
        /// <param name="cancellationToken">やめる合図。</param>
        /// <exception cref="InvalidOperationException">すでにサインインしているか、待っている途中である。</exception>
        /// <exception cref="OperationCanceledException">やめたか、閉じられた。</exception>
        public async UniTask SignInAsync(bool asNewAccount, CancellationToken cancellationToken)
        {
            if (State != ChatGptSessionState.SignedOut) throw new InvalidOperationException("サインインを、重ねて始めることはできません。");

            Move(ChatGptSessionState.WaitingForBrowser, ChatGptNotice.None);
            try
            {
                using var stopping = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, closing.Token);
                await ConnectAsync(asNewAccount, stopping.Token);
                Debug.Log($"{LogPrefix} サインインした。");
                Move(ChatGptSessionState.SignedIn, ChatGptNotice.None);
            }
            catch (OperationCanceledException)
            {
                Move(ChatGptSessionState.SignedOut, ChatGptNotice.None);
                throw;
            }
            catch (Exception error)
            {
                Debug.LogWarning($"{LogPrefix} サインインできなかった（{Describe(error)}）。");
                Move(ChatGptSessionState.SignedOut, (error as SignInException)?.Notice ?? ChatGptNotice.SignInFailed);
            }
        }

        /// <summary>サインアウトする。AI への頼みを止め、鍵を PC から消して、接続先にも取り消しを頼む。</summary>
        /// <param name="cancellationToken">取り消しの確かめを、待つのをやめる合図。鍵は、それでも消える。</param>
        /// <exception cref="OperationCanceledException">確かめる前に、待つのをやめた。</exception>
        public async UniTask SignOutAsync(CancellationToken cancellationToken)
        {
            if (State != ChatGptSessionState.SignedIn) return;

            Move(ChatGptSessionState.SigningOut, ChatGptNotice.None);
            var isConfirmed = false;
            try
            {
                isConfirmed = await Task.Run(() => ForgetAndRevokeAsync(cancellationToken));
                Debug.Log($"{LogPrefix} サインアウトした。接続先での取り消しは、確かめられ{(isConfirmed ? "た" : "なかった")}。");
            }
            finally
            {
                Move(ChatGptSessionState.SignedOut, isConfirmed ? ChatGptNotice.None : ChatGptNotice.RevocationUnconfirmed);
            }
        }

        async UniTask ConnectAsync(bool asNewAccount, CancellationToken cancellationToken)
        {
            var known = await Task.Run(() => PrepareAsync(cancellationToken));
            using var callback = SignInCallback.Start();
            var request = asNewAccount
                ? new AuthorizationRequest(known.HostId, null, callback.RedirectUri, false)
                : new AuthorizationRequest(known.HostId, known.ClientId, callback.RedirectUri, known.NeedsConsent);
            openBrowser(request.ToUri(addresses));

            var result = await WaitForBrowserAsync(callback, request, cancellationToken);
            var expected = asNewAccount ? null : known.Subject;
            await Task.Run(() => AcceptAsync(request, result, expected, cancellationToken));
        }

        /// <summary>今の記録を読む。なければ、PC の番号を決めて置く。</summary>
        /// <param name="cancellationToken">取り消しの合図。</param>
        async Task<Credential> PrepareAsync(CancellationToken cancellationToken)
        {
            using (await file.LockAsync(cancellationToken).ConfigureAwait(false))
            {
                var known = ReadLatest();
                if (known == null) Save(Credential.ForNewHost());
                else credential = known;
                return credential;
            }
        }

        async Task<SignInCallbackResult> WaitForBrowserAsync(
            SignInCallback callback, AuthorizationRequest request, CancellationToken cancellationToken)
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            limit.CancelAfter(browserLimit);
            try
            {
                return await callback.WaitAsync(request.State, limit.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new SignInException(ChatGptNotice.SignInFailed, "ブラウザーから戻ってこないまま、待つ上限の時間になりました。");
            }
        }

        /// <summary>戻ってきた結果を鍵と引き換え、アカウントを確かめて、置く。使わないと決めた鍵は、取り消す。</summary>
        /// <param name="request">始めたサインイン。</param>
        /// <param name="result">戻ってきた結果。</param>
        /// <param name="expected">続けるつもりのアカウントの識別子。どれでもよければ null。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        async Task AcceptAsync(
            AuthorizationRequest request, SignInCallbackResult result, string expected, CancellationToken cancellationToken)
        {
            if (result.Error != null) throw RefusalOf(result.Error);

            var clientId = result.ClientId ?? request.ClientId
                ?? throw new SignInException(ChatGptNotice.SignInFailed, "アプリの番号が届きませんでした。");
            var keys = await server.GetKeysAsync(cancellationToken).ConfigureAwait(false);
            var tokens = await server.ExchangeAsync(request, clientId, result.Code, cancellationToken).ConfigureAwait(false);
            try
            {
                var identity = IdTokenReader.Read(tokens.IdToken, keys, addresses.Issuer, clientId, request.Nonce, clock());
                RequireExpected(identity, expected);
                await KeepAsync(clientId, identity, tokens, cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                await server.RevokeAsync(clientId, tokens.RefreshToken, CancellationToken.None).ConfigureAwait(false);
                throw;
            }
        }

        async Task KeepAsync(string clientId, Identity identity, TokenSet tokens, CancellationToken cancellationToken)
        {
            using (await file.LockAsync(cancellationToken).ConfigureAwait(false))
            {
                var account = (ReadLatest() ?? credential).WithAccount(clientId, identity);
                Save(tokens.AllowsPlan ? account.WithTokens(tokens) : account.WithoutTokens().WithConsentNeeded());
            }

            if (!tokens.AllowsPlan) throw new SignInException(ChatGptNotice.NotPermitted, "契約枠を使う許可がありません。");
        }

        /// <summary>鍵を PC から消したあとで、接続先に取り消しを頼む。</summary>
        /// <param name="cancellationToken">取り消しの確かめを、待つのをやめる合図。</param>
        /// <returns>取り消されたことを確かめられたか。</returns>
        async Task<bool> ForgetAndRevokeAsync(CancellationToken cancellationToken)
        {
            var last = await ForgetAsync().ConfigureAwait(false);
            return last.RefreshToken == null
                || await server.RevokeAsync(last.ClientId, last.RefreshToken, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>鍵を PC から消す。</summary>
        /// <returns>消す前の、いちばん新しい記録。</returns>
        async Task<Credential> ForgetAsync()
        {
            var last = credential;
            try
            {
                using (await file.LockAsync(closing.Token).ConfigureAwait(false))
                {
                    last = ReadLatest() ?? last;
                    Save(last.WithoutTokens());
                }
            }
            catch (Exception error) when (IsStorageError(error))
            {
                KeepUnsaved(last.WithoutTokens(), error);
            }

            return last;
        }

        static void RequireExpected(Identity identity, string expected)
        {
            if (expected == null || identity.Subject == expected) return;

            throw new SignInException(ChatGptNotice.DifferentAccount, "前と違うアカウントでした。");
        }

        static SignInException RefusalOf(string error)
        {
            return error == "access_denied"
                ? new SignInException(ChatGptNotice.NotPermitted, "サインインのページで、許可されませんでした。")
                : new SignInException(ChatGptNotice.SignInFailed, "サインインのページが、誤りを返しました。");
        }
    }
}
