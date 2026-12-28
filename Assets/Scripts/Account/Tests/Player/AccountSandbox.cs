using System;
using System.Collections;
using System.Collections.Generic;
using Hmcs.Overlay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UIElements;

namespace Hmcs.Account.Tests.Player
{
    /// <summary>ChatGPT の画面、カメラ、キャラクターの代わりの形を置く場。</summary>
    /// <remarks>
    /// 画面は、アプリと同じアセットから作る。アセットはパスで読むので、エディターでしか動かない。
    /// マウスは使わない。決定と Esc は、フォーカスのある要素に、イベントを直に送る。
    /// </remarks>
    internal sealed class AccountSandbox : IDisposable
    {
        const string SettingsPath = "Assets/UI Toolkit/ChatGptSettings.asset";
        const string TreePath = "Assets/UI Toolkit/chatgpt.uxml";

        readonly List<GameObject> owned = new List<GameObject>();
        readonly Camera camera;
        VisualElement root;

        /// <summary>場を作る。画面は閉じていて、ボタンは、役が替わってもすぐに押せる。</summary>
        internal AccountSandbox()
        {
            Create("EventSystem", typeof(EventSystem));
            camera = Create("Camera", typeof(Camera)).GetComponent<Camera>();
            camera.transform.position = new Vector3(0f, 0f, -10f);
            Panel = CreatePanel();
            Panel.SettleTime = 0f;
            Character = Create("Character", typeof(CapsuleCollider));
            Character.transform.position = camera.ViewportToWorldPoint(new Vector3(0.6f, 0.5f, 10f));
        }

        /// <summary>試す画面。</summary>
        internal ChatGptPanel Panel { get; }

        /// <summary>画面に渡す、つながりの持ち主の代わり。</summary>
        internal FakeAccount Account { get; } = new FakeAccount();

        /// <summary>キャラクターの代わりの GameObject。頭と胴の当たり判定が付いている。</summary>
        internal GameObject Character { get; }

        /// <summary>画面の面。</summary>
        internal VisualElement Surface => root.Q("gpt");

        /// <summary>上のボタン。</summary>
        internal Button Primary => root.Q<Button>("gpt-primary");

        /// <summary>下のボタン。</summary>
        internal Button Secondary => root.Q<Button>("gpt-secondary");

        /// <summary>閉じるボタン。</summary>
        internal Button CloseButton => root.Q<Button>("gpt-close");

        /// <summary>フォーカスのある要素。なければ null。</summary>
        internal Focusable Focused => root.panel.focusController.focusedElement;

        /// <summary>名前の要素の文を返す。</summary>
        /// <param name="name">要素の名前。</param>
        /// <returns>文。出ていなければ null。</returns>
        internal string ShownTextOf(string name)
        {
            var element = root.Q<TextElement>(name);
            return IsShown(element) ? element.text : null;
        }

        /// <summary>要素が、配置に入っているかを返す。</summary>
        /// <param name="element">調べる要素。</param>
        internal static bool IsShown(VisualElement element)
        {
            return element.resolvedStyle.display == DisplayStyle.Flex;
        }

        /// <summary>画面を開き、配置が行き渡るまで待つ。</summary>
        internal IEnumerator OpenAndWait()
        {
            Physics.SyncTransforms();
            Panel.Open(new[] { Character.GetComponent<Collider>() }, camera, Account);
            yield return WaitFrames();
        }

        /// <summary>キャラクターを動かす。</summary>
        /// <param name="move">動かす向きと長さ。</param>
        internal void MoveCharacterBy(Vector3 move)
        {
            Character.transform.position += move;
            Physics.SyncTransforms();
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

        /// <summary>フォーカスのある要素に、Esc を送る。</summary>
        internal IEnumerator PressEscape()
        {
            var target = (VisualElement)Focused;
            using (var pressed = KeyDownEvent.GetPooled('\0', KeyCode.Escape, EventModifiers.None))
            {
                pressed.target = target;
                target.SendEvent(pressed);
            }

            yield return WaitFrames();
        }

        /// <summary>頭と胴が映っている四角を、画面の座標で返す。</summary>
        internal Rect PanelRectOfTrunk()
        {
            Physics.SyncTransforms();
            return TrunkProjection.ToPanelRect(new[] { Character.GetComponent<Collider>() }, root.panel, camera);
        }

        /// <summary>画面の配置が行き渡るまで、数フレーム待つ。</summary>
        internal static IEnumerator WaitFrames()
        {
            for (var i = 0; i < 4; i++) yield return null;
        }

        /// <summary>置いたものを片付ける。</summary>
        public void Dispose()
        {
            foreach (var created in owned)
            {
                if (created != null) UnityEngine.Object.DestroyImmediate(created);
            }
        }

        ChatGptPanel CreatePanel()
        {
            var owner = Create("ChatGpt", typeof(PanelRenderer));
            var panel = owner.GetComponent<PanelRenderer>();
            panel.panelSettings = Load<PanelSettings>(SettingsPath);
            panel.visualTreeAsset = Load<VisualTreeAsset>(TreePath);
            panel.RegisterUIReloadCallback((PanelRenderer _, VisualElement element, int _) => root = element);
            return owner.AddComponent<ChatGptPanel>();
        }

        static T Load<T>(string path) where T : UnityEngine.Object
        {
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<T>(path);
#else
            throw new PlatformNotSupportedException("この場は、エディターでしか作れません。");
#endif
        }

        GameObject Create(string name, params Type[] components)
        {
            var created = new GameObject(name, components);
            owned.Add(created);
            return created;
        }
    }
}
