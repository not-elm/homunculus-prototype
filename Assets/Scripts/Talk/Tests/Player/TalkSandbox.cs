using System;
using System.Collections;
using System.Collections.Generic;
using Hmcs.Menu;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.UI;
using UnityEngine.UIElements;

namespace Hmcs.Talk.Tests.Player
{
    /// <summary>会話の画面、メニュー、カメラ、キャラクターの代わりの形を置き、テスト用の入力で動かす場。</summary>
    /// <remarks>
    /// 画面は、アプリと同じアセットから作る。アセットはパスで読むので、エディターでしか動かない。
    /// 入力をテスト用に差し替える順番は、メニューのテストの場と同じである。<see cref="EventSystem"/> と画面を先に置き、
    /// 数フレーム待ってから、<see cref="ReplaceInput"/> で差し替える。
    /// キーは、テスト用のキーボードでは UI Toolkit に届かない。キーのイベントは、OS が届けるキーからしか作られないためである。
    /// そのため、Enter と Esc は、フォーカスのある要素に、キーのイベントを直に送る。
    /// </remarks>
    internal sealed class TalkSandbox : IDisposable
    {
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
        VisualElement talkRoot;
        VisualElement menuRoot;
        bool isInputReplaced;

        /// <summary>場を作る。会話の画面は閉じていて、入力はまだ差し替えない。</summary>
        internal TalkSandbox()
        {
            eventSystem = Create("EventSystem", typeof(EventSystem));
            camera = Create("Camera", typeof(Camera), typeof(PhysicsRaycaster)).GetComponent<Camera>();
            camera.transform.position = new Vector3(0f, 0f, -10f);
            View = CreatePanel<TalkView>("Talk", TalkSettingsPath, TalkTreePath, root => talkRoot = root);
            Menu = CreatePanel<CharacterMenu>("Menu", MenuSettingsPath, MenuTreePath, root => menuRoot = root);
            Character = Create("Character");
            Trunk = AddTrunk();
            CharacterMenuTrigger.Attach(Character, Menu, new[] { Trunk });
            Clicks = Character.AddComponent<ClickProbe>();
            View.Clock = () => Now;
            View.IsInFront = () => IsInFront;
        }

        /// <summary>試す会話の画面。</summary>
        internal TalkView View { get; }

        /// <summary>一緒に置くメニュー。</summary>
        internal CharacterMenu Menu { get; }

        /// <summary>キャラクターの代わりの GameObject。</summary>
        internal GameObject Character { get; }

        /// <summary>頭と胴にあたる当たり判定。</summary>
        internal Collider Trunk { get; }

        /// <summary>キャラクターの代わりの形に届いた左クリックを数えるもの。</summary>
        internal ClickProbe Clicks { get; }

        /// <summary>会話の画面に渡す、偽の返事。</summary>
        internal FakeReply Reply { get; } = new FakeReply();

        /// <summary>会話の画面が読む、今の時刻。</summary>
        internal DateTime Now { get; set; } = new DateTime(2026, 12, 16, 9, 0, 0);

        /// <summary>アプリが前にあることにするか。</summary>
        internal bool IsInFront { get; set; } = true;

        /// <summary>吹き出しと入力欄のまとまり。</summary>
        internal VisualElement Talk => talkRoot.Q("talk");

        /// <summary>吹き出し。</summary>
        internal ScrollView Bubble => talkRoot.Q<ScrollView>("talk-bubble");

        /// <summary>吹き出しの文。</summary>
        internal Label Text => talkRoot.Q<Label>("talk-text");

        /// <summary>入力欄の並び。</summary>
        internal VisualElement Entry => talkRoot.Q("talk-entry");

        /// <summary>入力欄。</summary>
        internal TextField Input => talkRoot.Q<TextField>("talk-input");

        /// <summary>送るボタン。</summary>
        internal Button SendButton => talkRoot.Q<Button>("talk-send");

        /// <summary>閉じるボタン。</summary>
        internal Button CloseButton => talkRoot.Q<Button>("talk-close");

        /// <summary>「返事をする」の並び。</summary>
        internal VisualElement Answer => talkRoot.Q("talk-answer");

        /// <summary>「返事をする」のボタン。</summary>
        internal Button AnswerButton => talkRoot.Q<Button>("talk-answer-button");

        /// <summary>「返事をする」の並びの、閉じるボタン。</summary>
        internal Button AnswerCloseButton => talkRoot.Q<Button>("talk-answer-close");

        /// <summary>「返事をする」の並びが出ているか。</summary>
        internal bool IsAnswerShown => Answer.resolvedStyle.display == DisplayStyle.Flex;

        /// <summary>入力欄の並びが出ているか。</summary>
        internal bool IsEntryShown => Entry.resolvedStyle.display == DisplayStyle.Flex;

        /// <summary>会話の画面のどこかに、フォーカスがあるか。</summary>
        internal bool IsAnythingFocused => FocusedInTalk != null;

        /// <summary>吹き出しが出ているか。</summary>
        internal bool IsBubbleShown => Bubble.resolvedStyle.display == DisplayStyle.Flex;

        /// <summary>入力欄にフォーカスがあるか。</summary>
        internal bool IsInputFocused => FocusedInTalk is VisualElement focused && (focused == Input || Input.Contains(focused));

        /// <summary>メニューが開いているか。</summary>
        internal bool IsMenuOpen => menuRoot.Q("menu-backdrop").resolvedStyle.display == DisplayStyle.Flex;

        /// <summary>メニューに並んでいる項目。</summary>
        internal List<Button> MenuItems => menuRoot.Query<Button>().ToList();

        /// <summary>メニューが、会話の画面より上に重なる順になっているか。</summary>
        internal bool IsMenuAboveTalk => OrderOf(Menu) > OrderOf(View);

        /// <summary>画面の大きさ。会話の画面の座標で返す。</summary>
        internal Vector2 PanelSize => talkRoot.layout.size;

        /// <summary>IME が変換の候補を出す位置。会話の画面の座標で返す。</summary>
        internal Vector2 ImePlace => RuntimePanelUtils.ScreenToPanel(talkRoot.panel, UnityEngine.Input.compositionCursorPos);

        /// <summary>何もない所の、画面の上の位置。左下の角の近くである。</summary>
        internal static Vector2 EmptyPlace => new Vector2(5f, 5f);

        Focusable FocusedInTalk => talkRoot.panel.focusController.focusedElement;

        /// <summary>入力を、テスト用のマウスに差し替える。場を作って、数フレーム待ってから呼ぶ。</summary>
        internal void ReplaceInput()
        {
            input.Setup();
            isInputReplaced = true;
            mouse = InputSystem.AddDevice<Mouse>();
            actions = new DefaultInputActions();
            AddInputModule();
        }

        /// <summary>会話の画面を、キャラクターの代わりの形の横に開く。</summary>
        internal void Open()
        {
            OpenWith(null);
        }

        /// <summary>返事をしていない話しかけを渡して、会話の画面を開く。</summary>
        /// <param name="speech">返事をしていない話しかけの文。なければ null。</param>
        internal void OpenWith(string speech)
        {
            View.Open(new[] { Trunk }, camera, Reply.ReplyAsync, speech);
        }

        /// <summary>キャラクターから話しかけたことにする。</summary>
        /// <param name="speech">話しかけた文。</param>
        internal void Speak(string speech)
        {
            View.Speak(new[] { Trunk }, camera, speech, Reply.ReplyAsync);
        }

        /// <summary>1 フレームに 1 分ずつ、時刻を進める。</summary>
        /// <param name="minutes">進める分の数。</param>
        internal IEnumerator PassMinutes(int minutes)
        {
            for (var i = 0; i < minutes; i++)
            {
                Now = Now.AddMinutes(1);
                yield return null;
            }

            yield return WaitFrames();
        }

        /// <summary>頭と胴が映っている四角を、会話の画面の座標で返す。</summary>
        internal Rect PanelRectOfTrunk()
        {
            Physics.SyncTransforms();
            var bounds = Trunk.bounds;
            var low = RuntimePanelUtils.CameraTransformWorldToPanel(talkRoot.panel, bounds.min, camera);
            var high = RuntimePanelUtils.CameraTransformWorldToPanel(talkRoot.panel, bounds.max, camera);
            return Rect.MinMaxRect(
                Mathf.Min(low.x, high.x), Mathf.Min(low.y, high.y), Mathf.Max(low.x, high.x), Mathf.Max(low.y, high.y));
        }

        /// <summary>キャラクターを、画面に対する割合の位置へ動かす。</summary>
        /// <param name="across">左の端が 0、右の端が 1 の割合。</param>
        /// <param name="up">下の端が 0、上の端が 1 の割合。</param>
        internal void MoveCharacterTo(float across, float up = 0.5f)
        {
            Character.transform.position = camera.ViewportToWorldPoint(new Vector3(across, up, 10f));
            Physics.SyncTransforms();
        }

        /// <summary>入力欄の文を、打ったことにして入れ替える。</summary>
        /// <param name="text">入力欄に入れる文。</param>
        internal void Type(string text)
        {
            Input.value = text;
        }

        /// <summary>Enter を押す。フォーカスのある要素に届く。</summary>
        internal IEnumerator PressEnter()
        {
            return PressKey(KeyCode.Return, '\n');
        }

        /// <summary>Esc を押す。フォーカスのある要素に届く。</summary>
        internal IEnumerator PressEscape()
        {
            return PressKey(KeyCode.Escape, '\0');
        }

        /// <summary>要素の真ん中を左クリックする。</summary>
        /// <param name="element">押す要素。</param>
        internal IEnumerator Click(VisualElement element)
        {
            var center = element.worldBound.center;
            var scale = Screen.height / element.panel.visualTree.layout.height;
            return LeftClickAt(new Vector2(center.x * scale, Screen.height - center.y * scale));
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

        static float OrderOf(Component panelOwner)
        {
            return panelOwner.GetComponent<PanelRenderer>().panelSettings.sortingOrder;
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

        IEnumerator PressKey(KeyCode key, char character)
        {
            var target = FocusedInTalk as VisualElement ?? talkRoot.panel.visualTree;
            Send(target, KeyDownEvent.GetPooled('\0', key, EventModifiers.None));
            if (character != '\0') Send(target, KeyDownEvent.GetPooled(character, KeyCode.None, EventModifiers.None));
            yield return WaitFrames();
        }

        static void Send(VisualElement target, KeyDownEvent pressed)
        {
            using (pressed)
            {
                pressed.target = target;
                target.SendEvent(pressed);
            }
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
