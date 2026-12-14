using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.UI;
using UnityEngine.UIElements;

namespace Hmcs.Menu.Tests.Player
{
    /// <summary>メニュー、カメラ、キャラクターの代わりの形を置き、テスト用のマウスとキーボードで動かす場。</summary>
    /// <remarks>
    /// キャラクターの代わりは、頭と胴にあたるカプセルと、その外側にある手にあたる球である。
    /// メニューの画面は、アプリと同じアセットから作る。アセットはパスで読むので、エディターでしか動かない。
    /// UI Toolkit に内蔵の入力は、<see cref="EventSystem"/> がなく画面だけがあるフレームに動き出し、<see cref="EventSystem"/> ができると止まる。
    /// 入力をテスト用に差し替えている間に止まると、元の入力に登録が残り、そのあとのテストがすべて失敗する。
    /// そのため、<see cref="EventSystem"/> と画面を先に置き、数フレーム待ってから、<see cref="ReplaceInput"/> で差し替える。
    /// </remarks>
    internal sealed class MenuSandbox : IDisposable
    {
        const string SettingsPath = "Assets/UI Toolkit/MenuSettings.asset";
        const string TreePath = "Assets/UI Toolkit/menu.uxml";

        static MenuSandbox current;

        readonly InputTestFixture input = new InputTestFixture();
        readonly List<GameObject> owned = new List<GameObject>();
        readonly GameObject eventSystem;
        readonly Camera camera;
        Mouse mouse;
        Keyboard keyboard;
        DefaultInputActions actions;
        VisualElement root;
        bool isInputReplaced;

        /// <summary>場を作る。メニューに項目はなく、入力はまだ差し替えない。前の場が残っていれば、先に片付ける。</summary>
        internal MenuSandbox()
        {
            DisposeCurrent();
            current = this;
            eventSystem = Create("EventSystem", typeof(EventSystem));
            camera = Create("Camera", typeof(Camera), typeof(PhysicsRaycaster)).GetComponent<Camera>();
            camera.transform.position = new Vector3(0f, 0f, -10f);
            Menu = CreateMenu();
            Character = Create("Character");
            Trunk = AddPart<CapsuleCollider>("Trunk", Vector3.zero);
            Hand = AddPart<SphereCollider>("Hand", new Vector3(-2f, 0f, 0f));
            CharacterMenuTrigger.Attach(Character, Menu, new[] { Trunk });
        }

        /// <summary>試すメニュー。</summary>
        internal CharacterMenu Menu { get; }

        /// <summary>キャラクターの代わりの GameObject。</summary>
        internal GameObject Character { get; }

        /// <summary>頭と胴にあたる当たり判定。</summary>
        internal Collider Trunk { get; }

        /// <summary>手にあたる当たり判定。頭と胴には入らない。</summary>
        internal Collider Hand { get; }

        /// <summary>並んでいる項目の名前。上から順に並べる。</summary>
        internal string[] Labels => root.Query<Button>().ToList().Select(button => button.text).ToArray();

        /// <summary>メニューの外枠。</summary>
        internal VisualElement List => root.Q("menu");

        /// <summary>画面の大きさ。メニューの座標で返す。</summary>
        internal Vector2 PanelSize => root.layout.size;

        /// <summary>何もない所の、画面の上の位置。左下の角の近くである。</summary>
        internal static Vector2 EmptyPlace => new Vector2(5f, 5f);

        /// <summary>入力を、テスト用のマウスとキーボードに差し替える。場を作って、数フレーム待ってから呼ぶ。</summary>
        internal void ReplaceInput()
        {
            input.Setup();
            isInputReplaced = true;
            mouse = InputSystem.AddDevice<Mouse>();
            keyboard = InputSystem.AddDevice<Keyboard>();
            actions = new DefaultInputActions();
            AddInputModule();
        }

        /// <summary>世界の中の位置が映っている、画面の上の位置を返す。</summary>
        /// <param name="target">調べる当たり判定。その中心の位置を使う。</param>
        internal Vector2 ScreenPlaceOf(Collider target)
        {
            return camera.WorldToScreenPoint(target.transform.position);
        }

        /// <summary>頭と胴の中心が映っている、メニューの座標での位置を返す。</summary>
        internal Vector2 PanelPlaceOfTrunk()
        {
            return RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, Trunk.transform.position, camera);
        }

        /// <summary>キャラクターを、画面の幅に対する割合の位置へ動かす。</summary>
        /// <param name="ratio">左の端が 0、右の端が 1 の割合。</param>
        internal void MoveCharacterAcross(float ratio)
        {
            Character.transform.position = camera.ViewportToWorldPoint(new Vector3(ratio, 0.5f, 10f));
        }

        /// <summary>右クリックする。</summary>
        /// <param name="place">画面の上の位置。</param>
        internal IEnumerator RightClickAt(Vector2 place)
        {
            return ClickAt(mouse.rightButton, place);
        }

        /// <summary>左クリックする。</summary>
        /// <param name="place">画面の上の位置。</param>
        internal IEnumerator LeftClickAt(Vector2 place)
        {
            return ClickAt(mouse.leftButton, place);
        }

        /// <summary>ある場所で右のボタンを押し、別の場所で離す。</summary>
        /// <param name="from">押す位置。</param>
        /// <param name="to">離す位置。</param>
        internal IEnumerator RightDrag(Vector2 from, Vector2 to)
        {
            yield return PressAt(mouse.rightButton, from);
            yield return ReleaseAt(mouse.rightButton, to);
        }

        /// <summary>項目を左クリックする。</summary>
        /// <param name="label">項目の名前。</param>
        internal IEnumerator ClickItem(string label)
        {
            var center = root.Query<Button>().ToList().Single(button => button.text == label).worldBound.center;
            var scale = Screen.height / PanelSize.y;
            return LeftClickAt(new Vector2(center.x * scale, Screen.height - center.y * scale));
        }

        /// <summary>Esc を押して離す。</summary>
        internal IEnumerator PressEscape()
        {
            input.Press(keyboard.escapeKey);
            yield return WaitFrames();
            input.Release(keyboard.escapeKey);
            yield return WaitFrames();
        }

        /// <summary>入力と画面の配置が行き渡るまで、数フレーム待つ。</summary>
        internal static IEnumerator WaitFrames()
        {
            for (var i = 0; i < 4; i++) yield return null;
        }

        /// <summary>片付けていない場があれば、片付ける。</summary>
        /// <remarks>片付けないと、テスト用の入力が、再生を止めたあともエディターに残り、本物のマウスとキーボードが効かなくなる。</remarks>
        internal static void DisposeCurrent()
        {
            current?.Dispose();
        }

        /// <summary>置いたものと、テスト用の入力を片付ける。</summary>
        public void Dispose()
        {
            if (current == this) current = null;

            RestoreInput();
            for (var i = owned.Count - 1; i >= 0; i--)
            {
                if (owned[i] != null) UnityEngine.Object.DestroyImmediate(owned[i]);
            }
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
            eventSystem.SetActive(true);
        }

        CharacterMenu CreateMenu()
        {
            var owner = Create("Menu", typeof(PanelRenderer));
            var panel = owner.GetComponent<PanelRenderer>();
            panel.panelSettings = Load<PanelSettings>(SettingsPath);
            panel.visualTreeAsset = Load<VisualTreeAsset>(TreePath);
            panel.RegisterUIReloadCallback((PanelRenderer _, VisualElement element, int _) => root = element);
            return owner.AddComponent<CharacterMenu>();
        }

        static T Load<T>(string path) where T : UnityEngine.Object
        {
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<T>(path);
#else
            throw new PlatformNotSupportedException("この場は、エディターでしか作れません。");
#endif
        }

        Collider AddPart<T>(string name, Vector3 place) where T : Collider
        {
            var part = new GameObject(name);
            part.transform.SetParent(Character.transform);
            part.transform.localPosition = place;
            return part.AddComponent<T>();
        }

        GameObject Create(string name, params Type[] components)
        {
            var created = new GameObject(name, components);
            owned.Add(created);
            return created;
        }

        IEnumerator ClickAt(ButtonControl button, Vector2 place)
        {
            yield return PressAt(button, place);
            yield return ReleaseAt(button, place);
        }

        IEnumerator PressAt(ButtonControl button, Vector2 place)
        {
            Physics.SyncTransforms();
            input.Move(mouse.position, place);
            yield return WaitFrames();
            input.Press(button);
            yield return WaitFrames();
        }

        IEnumerator ReleaseAt(ButtonControl button, Vector2 place)
        {
            input.Move(mouse.position, place);
            yield return WaitFrames();
            input.Release(button);
            yield return WaitFrames();
        }
    }
}
