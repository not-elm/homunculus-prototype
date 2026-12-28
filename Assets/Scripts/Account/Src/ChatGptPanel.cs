using System;
using System.Collections.Generic;
using System.Linq;
using Hmcs.Llm.OpenAI;
using Hmcs.Overlay;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hmcs.Account
{
    /// <summary>キャラクターの横に開く、ChatGPT の画面。サインインと、契約枠の様子と、サインアウトを受け持つ。シーンに 1 つ置く。</summary>
    /// <remarks>
    /// 画面に重ねて描くパネルにつないだ、<see cref="PanelRenderer"/> と同じ GameObject に付ける。
    /// 待っているサインインは、画面を閉じるとやめる。
    /// </remarks>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PanelRenderer))]
    public sealed class ChatGptPanel : MonoBehaviour
    {
        const string PanelName = "gpt";
        const string CloseName = "gpt-close";
        const string TextName = "gpt-text";
        const string DetailName = "gpt-detail";
        const string NoticeName = "gpt-notice";
        const string PrimaryName = "gpt-primary";
        const string SecondaryName = "gpt-secondary";
        const string OpenClass = "gpt--open";
        const string HiddenClass = "gpt__part--hidden";

        PanelRenderer panelRenderer;
        int? loadedVersion;
        VisualElement root;
        VisualElement surface;
        Label text;
        Label detail;
        Label notice;
        Button primary;
        Button secondary;
        IReadOnlyList<Collider> trunk;
        Camera eventCamera;
        IChatGptAccount account;
        ChatGptView view;
        int openedFrame;
        float changedAt;
        bool isPlaced;

        /// <summary>画面が開いているか。</summary>
        public bool IsOpen => trunk != null;

        /// <summary>ボタンの役が替わってから、押せるようになるまでの秒数。</summary>
        /// <remarks>「ChatGPT で続ける」を続けて 2 回押すと、2 回目が「やめる」に当たる。それを防ぐ。</remarks>
        internal float SettleTime { get; set; } = 0.4f;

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

            if (IsCharacterGone())
            {
                Close();
                return;
            }

            if (Time.frameCount > openedFrame) PlaceBesideTrunk();
            ShowLatest();
        }

        void OnDisable()
        {
            Close();
            panelRenderer.UnregisterUIReloadCallback(OnUILoaded);
        }

        /// <summary>画面を、キャラクターの横に開く。すでに開いていれば、フォーカスだけを戻す。</summary>
        /// <param name="trunk">キャラクターの頭と胴の当たり判定。この横に出し、動けば付いていく。1 つ以上要る。</param>
        /// <param name="eventCamera">キャラクターを映しているカメラ。</param>
        /// <param name="account">つながりの状態の持ち主。開いている間、毎フレーム読む。</param>
        /// <exception cref="ArgumentException">頭と胴の当たり判定が 1 つもない。</exception>
        /// <exception cref="InvalidOperationException">画面が、まだ読み込まれていない。</exception>
        public void Open(IReadOnlyList<Collider> trunk, Camera eventCamera, IChatGptAccount account)
        {
            if (trunk == null) throw new ArgumentNullException(nameof(trunk));
            if (eventCamera == null) throw new ArgumentNullException(nameof(eventCamera));
            if (account == null) throw new ArgumentNullException(nameof(account));
            if (trunk.Count == 0) throw new ArgumentException("頭と胴の当たり判定がありません。", nameof(trunk));
            if (surface == null) throw new InvalidOperationException("ChatGPT の画面が読み込まれていません。PanelRenderer の設定を確かめてください。");
            if (IsOpen)
            {
                if (isPlaced) surface.Focus();
                return;
            }

            this.trunk = trunk;
            this.eventCamera = eventCamera;
            this.account = account;
            openedFrame = Time.frameCount;
            isPlaced = false;
            surface.style.opacity = 0f;
            surface.AddToClassList(OpenClass);
            Show(ChatGptView.Of(account));
        }

        /// <summary>画面を閉じる。待っているサインインがあれば、やめる。開いていなければ、何もしない。</summary>
        public void Close()
        {
            if (!IsOpen) return;

            var closing = account;
            trunk = null;
            eventCamera = null;
            account = null;
            FocusedInside()?.Blur();
            surface.RemoveFromClassList(OpenClass);
            if (closing.State == ChatGptSessionState.WaitingForBrowser) closing.CancelSignIn();
        }

        void OnUILoaded(PanelRenderer source, VisualElement root, int version)
        {
            if (version == loadedVersion) return;

            Close();
            loadedVersion = version;
            this.root = root;
            surface = Require<VisualElement>(root, PanelName);
            text = Require<Label>(surface, TextName);
            detail = Require<Label>(surface, DetailName);
            notice = Require<Label>(surface, NoticeName);
            primary = Require<Button>(surface, PrimaryName);
            secondary = Require<Button>(surface, SecondaryName);
            ConnectControls(Require<Button>(surface, CloseName));
        }

        static T Require<T>(VisualElement parent, string name) where T : VisualElement
        {
            return parent.Q<T>(name) ?? throw new InvalidOperationException($"ChatGPT の画面に、要素 {name} がありません。");
        }

        void ConnectControls(Button close)
        {
            close.clicked += Close;
            primary.clicked += () => Perform(view.Primary);
            secondary.clicked += () => Perform(view.Secondary);
            surface.RegisterCallback<NavigationCancelEvent>(_ => Close());
            surface.RegisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);
        }

        void OnKeyDown(KeyDownEvent pressed)
        {
            if (pressed.keyCode != KeyCode.Escape) return;

            pressed.StopPropagation();
            Close();
        }

        void Perform(ChatGptCommand command)
        {
            if (!IsOpen || Time.unscaledTime - changedAt < SettleTime) return;

            if (command == ChatGptCommand.Continue) account.SignIn(false);
            else if (command == ChatGptCommand.UseOtherAccount) account.SignIn(true);
            else if (command == ChatGptCommand.Cancel) account.CancelSignIn();
            else if (command == ChatGptCommand.ShowUsage) account.ShowUsage();
            else if (command == ChatGptCommand.SignOut) account.SignOut();
            else if (command == ChatGptCommand.FinishIntroduction) FinishIntroduction();
        }

        void FinishIntroduction()
        {
            account.FinishIntroduction();
            Close();
        }

        bool IsCharacterGone()
        {
            return eventCamera == null || trunk.Any(part => part == null || !part.gameObject.activeInHierarchy);
        }

        void PlaceBesideTrunk()
        {
            var place = SidePanelPlacement.Place(
                TrunkProjection.ToPanelRect(trunk, surface.panel, eventCamera), surface.layout.size, root.layout.size);
            surface.style.left = place.x;
            surface.style.top = place.y;
            if (isPlaced) return;

            isPlaced = true;
            surface.style.opacity = 1f;
            surface.Focus();
        }

        void ShowLatest()
        {
            var latest = ChatGptView.Of(account);
            if (!latest.Equals(view)) Show(latest);
        }

        /// <summary>文とボタンを替える。フォーカスのあったボタンが使えなくなったら、画面の根に移す。そのままだと、Esc が届かなくなる。</summary>
        /// <param name="latest">これから出すもの。</param>
        void Show(ChatGptView latest)
        {
            var hadFocus = FocusedInside() != null;
            if (latest.Primary != view.Primary) changedAt = Time.unscaledTime;
            view = latest;
            SetText(text, latest.Text);
            SetText(detail, latest.Detail);
            SetText(notice, latest.Notice);
            SetButton(primary, latest.Primary);
            SetButton(secondary, latest.Secondary);
            if (hadFocus && !(FocusedInside() is { } kept && IsUsable(kept))) surface.Focus();
        }

        static bool IsUsable(VisualElement element)
        {
            return element.enabledInHierarchy && !element.ClassListContains(HiddenClass);
        }

        static void SetText(Label label, string value)
        {
            label.text = value ?? "";
            label.EnableInClassList(HiddenClass, value == null);
        }

        void SetButton(Button button, ChatGptCommand command)
        {
            button.text = view.LabelOf(command);
            button.SetEnabled(!view.IsBusy);
            button.EnableInClassList(HiddenClass, command == ChatGptCommand.None);
        }

        /// <summary>画面の中の、フォーカスのある要素を返す。</summary>
        /// <returns>フォーカスのある要素。画面の中にフォーカスがなければ null。</returns>
        VisualElement FocusedInside()
        {
            return surface.focusController?.focusedElement is VisualElement focused && (focused == surface || surface.Contains(focused))
                ? focused
                : null;
        }
    }
}
