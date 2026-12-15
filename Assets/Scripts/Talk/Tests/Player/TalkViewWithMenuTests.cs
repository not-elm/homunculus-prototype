using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hmcs.Talk.Tests.Player
{
    /// <summary>会話の画面が開いている間も、メニューを開いて選べること、開き直しても中身が残ることを確かめる。</summary>
    [UnityPlatform(RuntimePlatform.WindowsEditor, RuntimePlatform.OSXEditor)]
    public sealed class TalkViewWithMenuTests : TalkSandboxTests
    {
        List<string> selected;

        /// <summary>テストごとに、返事と打ちかけの文がある会話の画面を開き、メニューに項目を足しておく。</summary>
        [UnitySetUp]
        public IEnumerator OpenTalkWithContents()
        {
            selected = new List<string>();
            Sandbox.Menu.AddItem("A", () => selected.Add("A"));
            Sandbox.Menu.AddItem("B", () => selected.Add("B"));
            Sandbox.Menu.AddItem("話しかける", Sandbox.Open);
            Sandbox.MoveCharacterTo(0.3f);
            Sandbox.Open();
            yield return TalkSandbox.WaitFrames();
            Sandbox.Type("おはよう");
            yield return Sandbox.PressEnter();
            Sandbox.Reply.Deliver(new string('あ', 200));
            Sandbox.Reply.Complete();
            Sandbox.Type("打ちかけ");
            yield return TalkSandbox.WaitFrames();
        }

        /// <summary>すでに開いているときに、メニューから開くと、返事と打ちかけの文は残り、入力欄にフォーカスが戻る。打ちかけの文は、選ばれた状態にならない。</summary>
        [UnityTest]
        public IEnumerator Open_WhileOpen_KeepsContentsAndFocusesInput()
        {
            yield return Sandbox.RightClickAt(Sandbox.ScreenPlaceOfTrunk());
            yield return TalkSandbox.WaitFrames();
            Assert.That(Sandbox.IsInputFocused, Is.False);

            yield return Sandbox.Click(Sandbox.MenuItems.Single(button => button.text == "話しかける"));
            yield return TalkSandbox.WaitFrames();

            AssertContentsKept();
            Assert.That(Sandbox.IsInputFocused, Is.True);
            Assert.That(Sandbox.Input.textSelection.HasSelection(), Is.False);
            Assert.That(Sandbox.Reply.Texts, Is.EqualTo(new[] { "おはよう" }));
        }

        /// <summary>キャラクターを右クリックすると、メニューが会話の画面の上に開き、重なる所の項目を押せる。</summary>
        [UnityTest]
        public IEnumerator RightClick_OnTrunk_OpensMenuAboveTalk()
        {
            yield return Sandbox.RightClickAt(Sandbox.ScreenPlaceOfTrunk());

            Assert.That(Sandbox.IsMenuOpen, Is.True);
            Assert.That(Sandbox.View.IsOpen, Is.True);
            Assert.That(Sandbox.IsMenuAboveTalk, Is.True);
            var item = Sandbox.MenuItems.Single(button => button.text == "B");
            Assert.That(Sandbox.Talk.worldBound.Contains(item.worldBound.center), Is.True);

            yield return Sandbox.Click(item);

            Assert.That(selected, Is.EqualTo(new[] { "B" }));
            Assert.That(Sandbox.IsMenuOpen, Is.False);
            AssertContentsKept();
        }

        /// <summary>メニューを開いて、外を押して閉じても、会話の画面は開いたままで、中身も残る。</summary>
        /// <remarks>メニューが開いている間は、キーがメニューに届くよう、入力欄はフォーカスを取り返さない。閉じたら、入力欄に戻る。</remarks>
        [UnityTest]
        public IEnumerator Menu_ClosedByOutsideClick_KeepsTalk()
        {
            yield return Sandbox.RightClickAt(Sandbox.ScreenPlaceOfTrunk());
            yield return TalkSandbox.WaitFrames();
            Assert.That(Sandbox.IsMenuOpen, Is.True);
            Assert.That(Sandbox.IsInputFocused, Is.False);

            yield return Sandbox.LeftClickAt(TalkSandbox.EmptyPlace);
            yield return TalkSandbox.WaitFrames();

            Assert.That(Sandbox.IsMenuOpen, Is.False);
            Assert.That(selected, Is.Empty);
            AssertContentsKept();
            Assert.That(Sandbox.IsInputFocused, Is.True);
        }

        void AssertContentsKept()
        {
            Assert.That(Sandbox.View.IsOpen, Is.True);
            Assert.That(Sandbox.Text.text, Is.EqualTo(new string('あ', 200)));
            Assert.That(Sandbox.Input.value, Is.EqualTo("打ちかけ"));
        }
    }
}
