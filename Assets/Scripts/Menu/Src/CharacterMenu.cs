using System;
using System.Collections.Generic;
using System.Linq;
using Hmcs.Overlay;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hmcs.Menu
{
    /// <summary>キャラクターの右クリックで、その横に開くメニュー。シーンに 1 つ置き、どのキャラクターも同じものを使う。</summary>
    /// <remarks>画面に重ねて描くパネルにつないだ、<see cref="PanelRenderer"/> と同じ GameObject に付ける。</remarks>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PanelRenderer))]
    public sealed class CharacterMenu : MonoBehaviour
    {
        const string BackdropName = "menu-backdrop";
        const string ListName = "menu";
        const string OpenClass = "menu-backdrop--open";
        const string ItemClass = "menu-item";

        readonly List<MenuItem> items = new List<MenuItem>();
        PanelRenderer panelRenderer;
        int? loadedVersion;
        VisualElement backdrop;
        VisualElement list;
        IReadOnlyList<Collider> trunk;
        Camera eventCamera;
        int openedFrame;
        bool isPlaced;

        /// <summary>メニューが開いているか。</summary>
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

            if (IsCharacterGone()) Close();
            else if (Time.frameCount > openedFrame) PlaceBesideTrunk();
        }

        void OnDisable()
        {
            Close();
            panelRenderer.UnregisterUIReloadCallback(OnUILoaded);
        }

        /// <summary>項目を、並びの最後に足す。開いている間に足した項目は、次に開いたときから並ぶ。</summary>
        /// <param name="label">表示する名前。</param>
        /// <param name="onSelected">選ばれたときの処理。メニューを閉じたあとに呼ぶ。</param>
        /// <param name="isShown">項目を出すかを返す処理。メニューを開くたびに調べる。渡さなければ、いつも出す。</param>
        /// <exception cref="ArgumentException">名前が空か、空白だけである。</exception>
        public void AddItem(string label, Action onSelected, Func<bool> isShown = null)
        {
            items.Add(new MenuItem(label, onSelected, isShown));
        }

        /// <summary>メニューを、キャラクターの横に開く。出す項目が 1 つもなければ、何もしない。</summary>
        /// <param name="trunk">キャラクターの頭と胴の当たり判定。この横に出し、動けば付いていく。</param>
        /// <param name="eventCamera">キャラクターを映しているカメラ。</param>
        /// <exception cref="InvalidOperationException">メニューの画面が、まだ読み込まれていない。</exception>
        internal void Open(IReadOnlyList<Collider> trunk, Camera eventCamera)
        {
            var shown = items.Where(item => item.IsShown()).ToArray();
            if (shown.Length == 0) return;
            if (list == null) throw new InvalidOperationException("メニューの画面が読み込まれていません。PanelRenderer の設定を確かめてください。");

            this.trunk = trunk;
            this.eventCamera = eventCamera;
            openedFrame = Time.frameCount;
            isPlaced = false;
            Show(shown);
        }

        void OnUILoaded(PanelRenderer source, VisualElement root, int version)
        {
            if (version == loadedVersion) return;

            Close();
            loadedVersion = version;
            backdrop = Require(root, BackdropName);
            list = Require(backdrop, ListName);
            backdrop.RegisterCallback<PointerDownEvent>(OnBackdropPressed);
            list.RegisterCallback<NavigationCancelEvent>(_ => Close());
        }

        static VisualElement Require(VisualElement parent, string name)
        {
            return parent.Q(name) ?? throw new InvalidOperationException($"メニューの画面に、要素 {name} がありません。");
        }

        void Show(IReadOnlyList<MenuItem> shown)
        {
            list.Clear();
            foreach (var item in shown)
            {
                var button = new Button(() => Select(item)) { text = item.Label };
                button.AddToClassList(ItemClass);
                list.Add(button);
            }

            list.style.opacity = 0f;
            backdrop.AddToClassList(OpenClass);
        }

        bool IsCharacterGone()
        {
            return eventCamera == null || trunk.Any(part => part == null || !part.gameObject.activeInHierarchy);
        }

        void PlaceBesideTrunk()
        {
            var place = MenuPlacement.Place(
                TrunkProjection.ToPanelRect(trunk, list.panel, eventCamera), list.layout.size, backdrop.layout.size);
            list.style.left = place.x;
            list.style.top = place.y;
            if (isPlaced) return;

            isPlaced = true;
            list.style.opacity = 1f;
            list.Focus();
        }

        void OnBackdropPressed(PointerDownEvent pressed)
        {
            if (pressed.target == backdrop) Close();
        }

        void Select(MenuItem item)
        {
            Close();
            try
            {
                item.OnSelected();
            }
            catch (Exception error)
            {
                Debug.LogException(error);
            }
        }

        void Close()
        {
            if (!IsOpen) return;

            trunk = null;
            eventCamera = null;
            list.Blur();
            backdrop.RemoveFromClassList(OpenClass);
        }
    }
}
