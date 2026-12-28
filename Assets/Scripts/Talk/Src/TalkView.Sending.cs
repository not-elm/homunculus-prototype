using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hmcs.Talk
{
    public sealed partial class TalkView
    {
        const string BubbleShownClass = "talk-bubble--shown";
        const string NoticeClass = "talk-text--notice";
        const string WaitingMark = "…";
        const string DefaultNotice = "返事を受け取れませんでした。";

        CancellationTokenSource replying;
        int session;
        bool isWaiting;

        bool IsReplying => replying != null;

        void ConnectEntry()
        {
            talk.RegisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);
            talk.RegisterCallback<PointerDownEvent>(OnPressed, TrickleDown.TrickleDown);
            bubble.contentContainer.RegisterCallback<GeometryChangedEvent>(_ => ShowEndWhileReplying());
            input.RegisterValueChangedCallback(_ => RefreshSendButton());
            send.clicked += Send;
            RefreshSendButton();
        }

        void OnKeyDown(KeyDownEvent pressed)
        {
            if (pressed.keyCode == KeyCode.Escape)
            {
                pressed.StopPropagation();
                Close();
                return;
            }

            if (pressed.target is not VisualElement target || (target != input && !input.Contains(target))) return;

            // NOTE: Enter は、キーのイベントと、改行の文字のイベントの 2 つで届く。どちらも入力欄に渡すと、入力欄が編集を終えて、続けて打てなくなる。
            if (pressed.keyCode is KeyCode.Return or KeyCode.KeypadEnter) Send();
            else if (pressed.character != '\n' && pressed.character != '\r') return;

            pressed.StopPropagation();
        }

        void OnPressed(PointerDownEvent pressed)
        {
            if (pressed.target is VisualElement target && (target == input || input.Contains(target))) return;

            // NOTE: 吹き出しやボタンを押すと、入力欄からフォーカスが外れる。押したあとも続けて打てるように、押した処理が済んでから戻す。
            talk.schedule.Execute(FocusInputWhileOpen);
        }

        void FocusInputWhileOpen()
        {
            if (IsOpen && !IsSpeechOnly) input.Focus();
        }

        void ShowEndWhileReplying()
        {
            if (IsReplying) bubble.verticalScroller.value = bubble.verticalScroller.highValue;
        }

        void RefreshSendButton()
        {
            send.SetEnabled(!IsReplying && !string.IsNullOrWhiteSpace(input.value));
        }

        void Send()
        {
            if (!IsOpen || IsReplying || string.IsNullOrWhiteSpace(input.value)) return;

            var sent = input.value;
            replying = new CancellationTokenSource();
            input.value = string.Empty;
            ShowInBubble(WaitingMark, false);
            isWaiting = true;
            RefreshSendButton();
            ReplyAsync(sent, session, replying.Token).Forget();
        }

        /// <summary>返事を頼み、終わり方に合わせて吹き出しを直す。頼んだあとに閉じられていたら、何も直さない。</summary>
        /// <param name="sent">利用者が打ったままの文。</param>
        /// <param name="started">頼んだときの、開いている回の番号。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        async UniTaskVoid ReplyAsync(string sent, int started, CancellationToken cancellationToken)
        {
            string notice = null;
            try
            {
                await reply(sent, part => ShowPart(part, started), cancellationToken);
            }
            catch (OperationCanceledException)
            {
                if (started == session) HideBubble();
            }
            catch (TalkFailedException failure)
            {
                notice = failure.Notice;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                notice = DefaultNotice;
            }

            if (started == session) EndReply(notice);
        }

        void ShowPart(string part, int started)
        {
            if (started != session || !IsReplying) return;

            ShowInBubble(isWaiting ? part : text.text + part, false);
            isWaiting = false;
        }

        void EndReply(string notice)
        {
            replying.Dispose();
            replying = null;
            if (notice != null) ShowInBubble(notice, true);
            else if (isWaiting) HideBubble();

            isWaiting = false;
            RefreshSendButton();
        }

        void ShowInBubble(string shown, bool isNotice)
        {
            text.text = shown;
            text.EnableInClassList(NoticeClass, isNotice);
            bubble.AddToClassList(BubbleShownClass);
        }

        void HideBubble()
        {
            text.text = string.Empty;
            text.RemoveFromClassList(NoticeClass);
            bubble.RemoveFromClassList(BubbleShownClass);
        }

        void DiscardContents()
        {
            session++;
            var cancelled = replying;
            replying = null;
            isWaiting = false;
            cancelled?.Cancel();
            cancelled?.Dispose();
            input.SetValueWithoutNotify(string.Empty);
            HideBubble();
            RefreshSendButton();
        }
    }
}
