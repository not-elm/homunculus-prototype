using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Account;
using Hmcs.Llm.OpenAI;
using UnityEngine;

namespace Hmcs.App
{
    /// <summary>ChatGPT の画面からの頼みを、サインインの持ち主に渡す。鍵には触らない。</summary>
    internal sealed class ChatGptAccount : IChatGptAccount
    {
        const string UsagePage = "https://chatgpt.com/settings/usage";

        readonly ChatGptSession session;
        readonly CancellationToken lifetime;
        CancellationTokenSource signingIn;

        /// <summary>サインインの持ち主から作る。持ち主は閉じない。</summary>
        /// <param name="session">サインインの持ち主。</param>
        /// <param name="lifetime">アプリの終わりの合図。待っているサインインを、やめる。</param>
        internal ChatGptAccount(ChatGptSession session, CancellationToken lifetime)
        {
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.lifetime = lifetime;
        }

        /// <inheritdoc />
        public ChatGptSessionState State => session.State;

        /// <inheritdoc />
        public ChatGptNotice Notice => session.Notice;

        /// <inheritdoc />
        public string Email => session.Email;

        /// <inheritdoc />
        public bool KnowsAccount => session.KnowsAccount;

        /// <inheritdoc />
        public bool IsUsageLimited => session.IsUsageLimited;

        /// <inheritdoc />
        public bool IsIntroductionDue => session.IsIntroductionDue;

        /// <inheritdoc />
        public void SignIn(bool asNewAccount)
        {
            if (State == ChatGptSessionState.SignedOut) SignInAsync(asNewAccount).Forget();
        }

        /// <inheritdoc />
        public void CancelSignIn()
        {
            signingIn?.Cancel();
        }

        /// <inheritdoc />
        public void SignOut()
        {
            if (State == ChatGptSessionState.SignedIn) session.SignOutAsync(lifetime).Forget();
        }

        /// <inheritdoc />
        public void FinishIntroduction()
        {
            session.FinishIntroductionAsync().Forget();
        }

        /// <inheritdoc />
        public void ShowUsage()
        {
            Application.OpenURL(UsagePage);
        }

        async UniTaskVoid SignInAsync(bool asNewAccount)
        {
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
            signingIn = stop;
            try
            {
                await session.SignInAsync(asNewAccount, stop.Token);
            }
            finally
            {
                signingIn = null;
            }
        }
    }
}
