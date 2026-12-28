using System;
using System.Collections.Generic;
using System.Linq;
using Hmcs.Overlay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UIElements;

namespace Hmcs.Talk
{
    /// <summary>キャラクターの横に開く、会話の画面。吹き出しと入力欄でできている。シーンに 1 つ置く。</summary>
    /// <remarks>画面に重ねて描くパネルにつないだ、<see cref="PanelRenderer"/> と同じ GameObject に付ける。</remarks>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PanelRenderer))]
    public sealed partial class TalkView : MonoBehaviour
    {
        const string TalkName = "talk";
        const string BubbleName = "talk-bubble";
        const string TextName = "talk-text";
        const string EntryName = "talk-entry";
        const string InputName = "talk-input";
        const string SendName = "talk-send";
        const string CloseName = "talk-close";
        const string OpenClass = "talk--open";

        PanelRenderer panelRenderer;
        int? loadedVersion;
        VisualElement root;
        VisualElement talk;
        ScrollView bubble;
        Label text;
        VisualElement entry;
        TextField input;
        Button send;
        IReadOnlyList<Collider> trunk;
        Camera eventCamera;
        TalkReply reply;
        int openedFrame;
        bool isPlaced;

        /// <summary>会話の画面が開いているか。</summary>
        internal bool IsOpen => trunk != null;

        void Awake()
        {
            panelRenderer = GetComponent<PanelRenderer>();
        }

        void OnEnable()
        {
            panelRenderer.RegisterUIReloadCallback(OnUILoaded);
        }

        void LateUpdate()
        {
            if (!IsOpen) return;

            if (IsCharacterGone() || IsSpeechOver()) Close();
            else if (Time.frameCount > openedFrame) PlaceBesideTrunk();

            if (IsOpen && isPlaced && !IsSpeechOnly) TakeBackFocus();
        }

        void OnDisable()
        {
            Close();
            panelRenderer.UnregisterUIReloadCallback(OnUILoaded);
        }

        /// <summary>会話の画面を、キャラクターの横に開く。すでに開いていれば、中身を残して、入力欄にフォーカスを移すだけである。</summary>
        /// <remarks>話しかけの吹き出しが、入力欄なしで出ていれば、「返事をする」が押されたときと同じく、入力欄に替える。</remarks>
        /// <param name="trunk">キャラクターの頭と胴の当たり判定。この横に出し、動けば付いていく。1 つ以上要る。</param>
        /// <param name="eventCamera">キャラクターを映しているカメラ。</param>
        /// <param name="reply">利用者の発言に、返事を返す処理。</param>
        /// <param name="speech">返事をしていない、キャラクターからの話しかけの文。閉じていたなら、吹き出しに出して開く。なければ null。</param>
        /// <exception cref="ArgumentException">頭と胴の当たり判定が 1 つもない。</exception>
        /// <exception cref="InvalidOperationException">会話の画面が、まだ読み込まれていない。</exception>
        public void Open(IReadOnlyList<Collider> trunk, Camera eventCamera, TalkReply reply, string speech = null)
        {
            RequireReady(trunk, eventCamera, reply);
            if (IsSpeechOnly)
            {
                StartAnswering();
                return;
            }

            if (IsOpen)
            {
                input.Focus();
                return;
            }

            Show(trunk, eventCamera, reply);
            if (speech != null) ShowInBubble(speech, false);
            StartPlacingIme();
        }

        void RequireReady(IReadOnlyList<Collider> trunk, Camera eventCamera, TalkReply reply)
        {
            if (trunk == null) throw new ArgumentNullException(nameof(trunk));
            if (eventCamera == null) throw new ArgumentNullException(nameof(eventCamera));
            if (reply == null) throw new ArgumentNullException(nameof(reply));
            if (trunk.Count == 0) throw new ArgumentException("頭と胴の当たり判定がありません。", nameof(trunk));
            if (talk == null) throw new InvalidOperationException("会話の画面が読み込まれていません。PanelRenderer の設定を確かめてください。");
        }

        /// <summary>閉じている画面を出す。場所が決まるまでは、見えないままにする。</summary>
        /// <param name="trunk">キャラクターの頭と胴の当たり判定。</param>
        /// <param name="eventCamera">キャラクターを映しているカメラ。</param>
        /// <param name="reply">利用者の発言に、返事を返す処理。</param>
        void Show(IReadOnlyList<Collider> trunk, Camera eventCamera, TalkReply reply)
        {
            this.trunk = trunk;
            this.eventCamera = eventCamera;
            this.reply = reply;
            openedFrame = Time.frameCount;
            isPlaced = false;
            talk.style.opacity = 0f;
            talk.AddToClassList(OpenClass);
        }

        void OnUILoaded(PanelRenderer source, VisualElement root, int version)
        {
            if (version == loadedVersion) return;

            Close();
            loadedVersion = version;
            this.root = root;
            talk = Require<VisualElement>(root, TalkName);
            bubble = Require<ScrollView>(talk, BubbleName);
            text = Require<Label>(bubble, TextName);
            entry = Require<VisualElement>(talk, EntryName);
            input = Require<TextField>(entry, InputName);
            send = Require<Button>(entry, SendName);
            Require<Button>(entry, CloseName).clicked += Close;
            ConnectEntry();
            ConnectAnswer();
        }

        static T Require<T>(VisualElement parent, string name) where T : VisualElement
        {
            return parent.Q<T>(name) ?? throw new InvalidOperationException($"会話の画面に、要素 {name} がありません。");
        }

        bool IsCharacterGone()
        {
            return eventCamera == null || trunk.Any(part => part == null || !part.gameObject.activeInHierarchy);
        }

        void PlaceBesideTrunk()
        {
            var place = TalkPlacement.Place(
                TrunkProjection.ToPanelRect(trunk, talk.panel, eventCamera),
                talk.layout.size,
                (IsSpeechOnly ? answer : entry).layout.height,
                root.layout.size);
            talk.style.left = place.x;
            talk.style.bottom = place.y;
            if (isPlaced) return;

            isPlaced = true;
            talk.style.opacity = 1f;
            if (!IsSpeechOnly) input.Focus();
        }

        /// <summary>どの UI にもフォーカスがなければ、フォーカスを入力欄に戻す。</summary>
        /// <remarks>
        /// キャラクターの体や何もない所を押すと、UI の選択が外れ、キーがどのパネルにも届かなくなる。
        /// そのままでは、Esc で閉じられず、文も打てない。メニューなど、ほかの UI にフォーカスがある間は、取り返さない。
        /// </remarks>
        void TakeBackFocus()
        {
            var events = EventSystem.current;
            if (events != null && !HoldsFocus(events.currentSelectedGameObject)) input.Focus();
        }

        /// <summary>選ばれている UI が、キーを受け取る相手を持っているかを調べる。</summary>
        /// <param name="selected">UI の中で選ばれている GameObject。選ばれていなければ null。</param>
        /// <returns>UI Toolkit のパネルなら、その中にフォーカスのある要素があるか。ほかの UI なら、いつも真。</returns>
        static bool HoldsFocus(GameObject selected)
        {
            if (selected == null) return false;
            if (!selected.TryGetComponent<PanelEventHandler>(out var handler)) return true;

            return handler.panel?.focusController.focusedElement != null;
        }

        void Close()
        {
            if (!IsOpen) return;

            trunk = null;
            eventCamera = null;
            reply = null;
            StopPlacingIme();
            EndSpeechOnly();
            DiscardContents();
            input.Blur();
            talk.RemoveFromClassList(OpenClass);
        }
    }
}
