using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hmcs.Talk
{
    public sealed partial class TalkView
    {
        const string AnswerName = "talk-answer";
        const string AnswerButtonName = "talk-answer-button";
        const string AnswerCloseName = "talk-answer-close";
        const string SpeechOnlyClass = "talk--speech-only";

        VisualElement answer;

        /// <summary>話しかけの吹き出しを、いつまで出しておくか。入力欄なしで出ている間だけ持つ。</summary>
        SpeechStay stay;

        /// <summary>返事をしていない話しかけを、覚えておく長さ。話しかけの吹き出しを出しておく長さと同じである。</summary>
        public static TimeSpan SpeechLifetime => SpeechStay.Longest;

        /// <summary>キャラクターから話しかけてよいか。前の話しかけが出ているとき、返事を作っているとき、打ちかけの文があるときは、偽である。</summary>
        public bool CanSpeak => talk != null && !IsSpeechOnly && !IsReplying && input.value.Length == 0;

        /// <summary>今の時刻の読み方。</summary>
        internal Func<DateTime> Clock { get; set; } = () => DateTime.Now;

        /// <summary>アプリが前にあるかの調べ方。</summary>
        internal Func<bool> IsInFront { get; set; } = () => Application.isFocused;

        /// <summary>話しかけの吹き出しが、入力欄なしで出ているか。</summary>
        internal bool IsSpeechOnly => stay != null;

        /// <summary>キャラクターから話しかけた文を、吹き出しに出す。フォーカスは変えない。</summary>
        /// <remarks>
        /// 閉じていれば、入力欄の代わりに「返事をする」を付けて出す。開いていれば、吹き出しの文だけを替える。
        /// 返事を作っている間なら、その返事のほうが後なので、吹き出しを替えない。
        /// </remarks>
        /// <param name="trunk">キャラクターの頭と胴の当たり判定。この横に出し、動けば付いていく。1 つ以上要る。</param>
        /// <param name="eventCamera">キャラクターを映しているカメラ。</param>
        /// <param name="speech">話しかけた文。</param>
        /// <param name="reply">「返事をする」のあとの、利用者の発言に、返事を返す処理。</param>
        /// <exception cref="ArgumentException">頭と胴の当たり判定が 1 つもない。または、文が空白だけである。</exception>
        /// <exception cref="InvalidOperationException">会話の画面が、まだ読み込まれていない。</exception>
        public void Speak(IReadOnlyList<Collider> trunk, Camera eventCamera, string speech, TalkReply reply)
        {
            RequireReady(trunk, eventCamera, reply);
            if (string.IsNullOrWhiteSpace(speech)) throw new ArgumentException("話しかけの文がありません。", nameof(speech));
            if (IsReplying) return;

            if (!IsOpen)
            {
                Show(trunk, eventCamera, reply);
                stay = new SpeechStay(Clock());
                talk.AddToClassList(SpeechOnlyClass);
            }

            ShowInBubble(speech, false);
            bubble.verticalScroller.value = 0f;
        }

        /// <summary>話しかけの吹き出しが、入力欄なしで出ていれば、閉じる。入力欄が出ている会話の画面は、閉じない。</summary>
        public void CloseSpeech()
        {
            if (IsSpeechOnly) Close();
        }

        void ConnectAnswer()
        {
            answer = Require<VisualElement>(talk, AnswerName);
            Require<Button>(answer, AnswerButtonName).clicked += StartAnswering;
            Require<Button>(answer, AnswerCloseName).clicked += Close;
        }

        /// <summary>「返事をする」を、入力欄に替える。吹き出しの文と場所は変えない。</summary>
        void StartAnswering()
        {
            if (!IsSpeechOnly) return;

            EndSpeechOnly();
            // NOTE: 入力欄は、画面が並べ直されるまで、フォーカスを受け取れない。開いたときと同じく、次のフレームで場所を決めてから移す。
            openedFrame = Time.frameCount;
            isPlaced = false;
            StartPlacingIme();
        }

        void EndSpeechOnly()
        {
            stay = null;
            talk.RemoveFromClassList(SpeechOnlyClass);
        }

        bool IsSpeechOver()
        {
            return IsSpeechOnly && stay.Advance(Clock(), IsInFront());
        }
    }
}
