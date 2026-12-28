using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Account;
using Hmcs.Llm.OpenAI;
using UnityEngine;

namespace Hmcs.App
{
    public partial class EntryPoint
    {
        /// <summary>サインインと契約枠の様子を受け持つ、ChatGPT の画面。シーンでつなぐ。</summary>
        [SerializeField] ChatGptPanel chatGptPanel;

        readonly UniTaskCompletionSource signInRestored = new UniTaskCompletionSource();
        ChatGptSession session;
        ChatGptAccount account;

        bool IsSignedIn => session.State == ChatGptSessionState.SignedIn;

        void Awake()
        {
            session = new ChatGptSession(Application.persistentDataPath, page => Application.OpenURL(page.AbsoluteUri));
            account = new ChatGptAccount(session, destroyCancellationToken);
        }

        void OnDestroy()
        {
            session?.Dispose();
        }

        /// <summary>前のサインインを読み戻し、待っている側に知らせる。サインインしていなければ、1 日が始まらない理由をログに出す。</summary>
        /// <param name="cancellationToken">取り消しの合図。</param>
        async UniTask RestoreSignInAsync(CancellationToken cancellationToken)
        {
            await session.RestoreAsync(cancellationToken);
            signInRestored.TrySetResult();
            if (!IsSignedIn) Debug.Log($"{LogPrefix} ChatGPT にサインインしていないので、キャラクターの 1 日を回さない。サインインしたら始める。");
        }

        /// <summary>メニューに、ChatGPT の画面を開く項目を足す。画面がつながれていなければ、ログで知らせて、足さない。</summary>
        /// <param name="trunk">キャラクターの頭と胴の当たり判定。画面を、この横に出す。</param>
        void AddAccountItems(IReadOnlyList<Collider> trunk)
        {
            if (chatGptPanel == null)
            {
                Debug.LogWarning($"{LogPrefix} ChatGPT の画面がつながれていないので、サインインできない。");
                return;
            }

            menu.AddItem("ChatGPT でサインイン", () => OpenAccount(trunk), () => !IsSignedIn);
            menu.AddItem("ChatGPT の利用", () => OpenAccount(trunk), () => IsSignedIn);
        }

        /// <summary>サインインしていない状態で起動していたら、ChatGPT の画面を 1 回開く。</summary>
        /// <param name="trunk">キャラクターの頭と胴の当たり判定。画面を、この横に出す。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        async UniTaskVoid InviteToSignInAsync(IReadOnlyList<Collider> trunk, CancellationToken cancellationToken)
        {
            await signInRestored.Task.AttachExternalCancellation(cancellationToken);
            if (chatGptPanel != null && session.State == ChatGptSessionState.SignedOut) OpenAccount(trunk);
        }

        /// <summary>ChatGPT の画面を開く。同じ場所に出る計画の画面は、閉じる。</summary>
        /// <param name="trunk">キャラクターの頭と胴の当たり判定。画面を、この横に出す。</param>
        void OpenAccount(IReadOnlyList<Collider> trunk)
        {
            var eventCamera = Camera.main;
            if (eventCamera == null)
            {
                Debug.LogWarning($"{LogPrefix} キャラクターを映すカメラが見つからないので、ChatGPT の画面を開かない。");
                return;
            }

            if (planPanel != null) planPanel.Close();
            chatGptPanel.Open(trunk, eventCamera, account);
        }
    }
}
