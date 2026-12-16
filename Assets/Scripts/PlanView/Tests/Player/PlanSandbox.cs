using System;
using System.Collections;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Hmcs.Menu;
using Hmcs.Overlay;
using Hmcs.Talk;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.UI;
using UnityEngine.UIElements;

namespace Hmcs.PlanView.Tests.Player
{
    /// <summary>計画の画面、メニュー、会話の画面、カメラ、キャラクターの代わりの形を置き、テスト用の入力で動かす場。</summary>
    /// <remarks>
    /// 画面は、アプリと同じアセットから作る。アセットはパスで読むので、エディターでしか動かない。
    /// 入力をテスト用に差し替える順番は、会話の画面のテストの場と同じである。<see cref="EventSystem"/> と画面を先に置き、
    /// 数フレーム待ってから、<see cref="ReplaceInput"/> で差し替える。
    /// キーは、テスト用のキーボードでは UI Toolkit に届かない。そのため、Esc と決定は、フォーカスのある要素に、イベントを直に送る。
    /// </remarks>
    internal sealed partial class PlanSandbox : IDisposable
    {
        const string PlanSettingsPath = "Assets/UI Toolkit/PlanSettings.asset";
        const string PlanTreePath = "Assets/UI Toolkit/plan.uxml";
        const string TalkSettingsPath = "Assets/UI Toolkit/TalkSettings.asset";
        const string TalkTreePath = "Assets/UI Toolkit/talk.uxml";
        const string MenuSettingsPath = "Assets/UI Toolkit/MenuSettings.asset";
        const string MenuTreePath = "Assets/UI Toolkit/menu.uxml";

        readonly InputTestFixture input = new InputTestFixture();
        readonly List<GameObject> owned = new List<GameObject>();
        readonly GameObject eventSystem;
        readonly Camera camera;
        Mouse mouse;
        DefaultInputActions actions;
        VisualElement planRoot;
        VisualElement talkRoot;
        VisualElement menuRoot;
        bool isInputReplaced;

        /// <summary>場を作る。計画の画面は閉じていて、入力はまだ差し替えない。今の時刻は、12 月 13 日の 13 時 20 分である。</summary>
        internal PlanSandbox()
        {
            eventSystem = Create("EventSystem", typeof(EventSystem));
            camera = Create("Camera", typeof(Camera), typeof(PhysicsRaycaster)).GetComponent<Camera>();
            camera.transform.position = new Vector3(0f, 0f, -10f);
            Panel = CreatePanel<PlanPanel>("Plan", PlanSettingsPath, PlanTreePath, root => planRoot = root);
            Panel.Clock = () => Now;
            Talk = CreatePanel<TalkView>("Talk", TalkSettingsPath, TalkTreePath, root => talkRoot = root);
            Menu = CreatePanel<CharacterMenu>("Menu", MenuSettingsPath, MenuTreePath, root => menuRoot = root);
            Character = Create("Character");
            Trunk = AddTrunk();
            CharacterMenuTrigger.Attach(Character, Menu, new[] { Trunk });
            Clicks = Character.AddComponent<ClickProbe>();
        }

        /// <summary>試す計画の画面。</summary>
        internal PlanPanel Panel { get; }

        /// <summary>一緒に置く会話の画面。</summary>
        internal TalkView Talk { get; }

        /// <summary>一緒に置くメニュー。</summary>
        internal CharacterMenu Menu { get; }

        /// <summary>キャラクターの代わりの GameObject。</summary>
        internal GameObject Character { get; }

        /// <summary>頭と胴にあたる当たり判定。</summary>
        internal Collider Trunk { get; }

        /// <summary>キャラクターの代わりの形に届いた左クリックを数えるもの。</summary>
        internal ClickProbe Clicks { get; }

        /// <summary>計画の画面に渡す、偽の、計画の持ち主。</summary>
        internal FakePlanSource Source { get; } = new FakePlanSource();

        /// <summary>計画の画面が読む、今の時刻。</summary>
        internal DateTime Now { get; set; } = PlanScenes.At(13, 13, 20);

        /// <summary>会話の画面から送られた発言。送られた順に並ぶ。</summary>
        internal List<string> Sent { get; } = new List<string>();

        /// <summary>何もない所の、画面の上の位置。左下の角の近くである。</summary>
        internal static Vector2 EmptyPlace => new Vector2(5f, 5f);

        /// <summary>入力を、テスト用のマウスに差し替える。場を作って、数フレーム待ってから呼ぶ。</summary>
        internal void ReplaceInput()
        {
            input.Setup();
            isInputReplaced = true;
            mouse = InputSystem.AddDevice<Mouse>();
            actions = new DefaultInputActions();
            AddInputModule();
        }

        /// <summary>計画の画面を、キャラクターの代わりの形の横に開く。</summary>
        internal void Open()
        {
            Panel.Open(new[] { Trunk }, camera, Source);
        }

        /// <summary>計画の画面を開き、配置が行き渡るまで待つ。</summary>
        internal IEnumerator OpenAndWait()
        {
            Open();
            yield return WaitFrames();
        }

        /// <summary>会話の画面を、キャラクターの代わりの形の横に開く。送られた発言は、<see cref="Sent"/> に足す。</summary>
        internal void OpenTalk()
        {
            Talk.Open(new[] { Trunk }, camera, (text, _, _) =>
            {
                Sent.Add(text);
                return UniTask.CompletedTask;
            });
        }

        /// <summary>頭と胴が映っている四角を、計画の画面の座標で返す。</summary>
        internal Rect PanelRectOfTrunk()
        {
            Physics.SyncTransforms();
            return TrunkProjection.ToPanelRect(new[] { Trunk }, planRoot.panel, camera);
        }

        /// <summary>キャラクターを、画面に対する割合の位置へ動かす。</summary>
        /// <param name="across">左の端が 0、右の端が 1 の割合。</param>
        /// <param name="up">下の端が 0、上の端が 1 の割合。</param>
        internal void MoveCharacterTo(float across, float up = 0.5f)
        {
            Character.transform.position = camera.ViewportToWorldPoint(new Vector3(across, up, 10f));
            Physics.SyncTransforms();
        }

        /// <summary>頭と胴の大きさを、何倍かにする。</summary>
        /// <param name="scale">横、縦、奥行きの倍率。</param>
        internal void ScaleTrunk(Vector3 scale)
        {
            Trunk.transform.localScale = scale;
            Physics.SyncTransforms();
        }

        /// <summary>Esc を押す。計画の画面の、フォーカスのある要素に届く。</summary>
        internal IEnumerator PressEscape()
        {
            var target = FocusedInPlan as VisualElement ?? planRoot.panel.visualTree;
            using (var pressed = KeyDownEvent.GetPooled('\0', KeyCode.Escape, EventModifiers.None))
            {
                pressed.target = target;
                target.SendEvent(pressed);
            }

            yield return WaitFrames();
        }

        /// <summary>要素にフォーカスを当てて、決定のキーを押す。</summary>
        /// <param name="element">フォーカスを当てる要素。</param>
        internal IEnumerator Submit(VisualElement element)
        {
            element.Focus();
            using (var submitted = NavigationSubmitEvent.GetPooled())
            {
                submitted.target = element;
                element.SendEvent(submitted);
            }

            yield return WaitFrames();
        }

        /// <summary>要素の真ん中を左クリックする。</summary>
        /// <param name="element">押す要素。</param>
        internal IEnumerator Click(VisualElement element)
        {
            return LeftClickAt(ScreenPlaceOf(element));
        }

        /// <summary>要素の真ん中に、マウスを重ねる。押さない。</summary>
        /// <param name="element">重ねる要素。</param>
        internal IEnumerator Hover(VisualElement element)
        {
            input.Move(mouse.position, ScreenPlaceOf(element));
            yield return WaitFrames();
        }

        /// <summary>左クリックする。</summary>
        /// <param name="place">画面の上の位置。</param>
        internal IEnumerator LeftClickAt(Vector2 place)
        {
            return ClickAt(mouse.leftButton, place);
        }

        /// <summary>右クリックする。</summary>
        /// <param name="place">画面の上の位置。</param>
        internal IEnumerator RightClickAt(Vector2 place)
        {
            return ClickAt(mouse.rightButton, place);
        }

        /// <summary>頭と胴の中心が映っている、画面の上の位置を返す。</summary>
        internal Vector2 ScreenPlaceOfTrunk()
        {
            return camera.WorldToScreenPoint(Trunk.transform.position);
        }

        /// <summary>入力と画面の配置が行き渡るまで、数フレーム待つ。</summary>
        internal static IEnumerator WaitFrames()
        {
            for (var i = 0; i < 4; i++) yield return null;
        }

        /// <summary>置いたものと、テスト用の入力を片付ける。2 回呼んでもよい。</summary>
        /// <remarks>片付けないと、テスト用の入力が、再生を止めたあともエディターに残り、本物のマウスとキーボードが効かなくなる。</remarks>
        public void Dispose()
        {
            RestoreInput();
            for (var i = owned.Count - 1; i >= 0; i--)
            {
                if (owned[i] != null) UnityEngine.Object.DestroyImmediate(owned[i]);
            }
        }

        static Vector2 ScreenPlaceOf(VisualElement element)
        {
            var center = element.worldBound.center;
            var scale = Screen.height / element.panel.visualTree.layout.height;
            return new Vector2(center.x * scale, Screen.height - center.y * scale);
        }

        void RestoreInput()
        {
            if (!isInputReplaced) return;

            isInputReplaced = false;
            eventSystem.SetActive(false);
            actions?.Dispose();
            input.TearDown();
        }

        void AddInputModule()
        {
            eventSystem.SetActive(false);
            var module = eventSystem.AddComponent<InputSystemUIInputModule>();
            module.actionsAsset = actions.asset;
            module.point = InputActionReference.Create(actions.UI.Point);
            module.leftClick = InputActionReference.Create(actions.UI.Click);
            module.rightClick = InputActionReference.Create(actions.UI.RightClick);
            module.cancel = InputActionReference.Create(actions.UI.Cancel);
            module.submit = InputActionReference.Create(actions.UI.Submit);
            eventSystem.SetActive(true);
        }

        T CreatePanel<T>(string name, string settingsPath, string treePath, Action<VisualElement> onLoaded) where T : Component
        {
            var owner = Create(name, typeof(PanelRenderer));
            var panel = owner.GetComponent<PanelRenderer>();
            panel.panelSettings = Load<PanelSettings>(settingsPath);
            panel.visualTreeAsset = Load<VisualTreeAsset>(treePath);
            panel.RegisterUIReloadCallback((PanelRenderer _, VisualElement element, int _) => onLoaded(element));
            return owner.AddComponent<T>();
        }

        static T Load<T>(string path) where T : UnityEngine.Object
        {
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<T>(path);
#else
            throw new PlatformNotSupportedException("この場は、エディターでしか作れません。");
#endif
        }

        Collider AddTrunk()
        {
            var part = new GameObject("Trunk");
            part.transform.SetParent(Character.transform);
            part.transform.localPosition = Vector3.zero;
            return part.AddComponent<CapsuleCollider>();
        }

        GameObject Create(string name, params Type[] components)
        {
            var created = new GameObject(name, components);
            owned.Add(created);
            return created;
        }

        IEnumerator ClickAt(ButtonControl button, Vector2 place)
        {
            Physics.SyncTransforms();
            input.Move(mouse.position, place);
            yield return WaitFrames();
            input.Press(button);
            yield return WaitFrames();
            input.Release(button);
            yield return WaitFrames();
        }
    }
}
