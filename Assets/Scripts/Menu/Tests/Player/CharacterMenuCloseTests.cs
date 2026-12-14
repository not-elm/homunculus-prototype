using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hmcs.Menu.Tests.Player
{
    /// <summary>外を押す、Esc、項目を選ぶ、キャラクターがいなくなる、のどれでもメニューが閉じることを確かめる。</summary>
    [UnityPlatform(RuntimePlatform.WindowsEditor, RuntimePlatform.OSXEditor)]
    public sealed class CharacterMenuCloseTests : MenuSandboxTests
    {
        List<string> selected;

        /// <summary>テストごとに、項目が 2 つあるメニューを開いておく。</summary>
        [UnitySetUp]
        public IEnumerator OpenMenu()
        {
            selected = new List<string>();
            Sandbox.Menu.AddItem("A", () => selected.Add($"A open={Sandbox.Menu.IsOpen}"));
            Sandbox.Menu.AddItem("B", () => selected.Add($"B open={Sandbox.Menu.IsOpen}"));
            yield return Sandbox.RightClickAt(Sandbox.ScreenPlaceOf(Sandbox.Trunk));
            Assert.That(Sandbox.Menu.IsOpen, Is.True);
        }

        /// <summary>メニューの外を左クリックすると閉じ、どの処理も実行しない。</summary>
        [UnityTest]
        public IEnumerator LeftClick_OutsideMenu_ClosesWithoutSelecting()
        {
            yield return Sandbox.LeftClickAt(MenuSandbox.EmptyPlace);

            Assert.That(Sandbox.Menu.IsOpen, Is.False);
            Assert.That(selected, Is.Empty);
        }

        /// <summary>開いているときにキャラクターを右クリックすると閉じ、離しても開き直さない。次の右クリックでは開く。</summary>
        [UnityTest]
        public IEnumerator RightClick_OnTrunkWhileOpen_ClosesAndStaysClosed()
        {
            yield return Sandbox.RightClickAt(Sandbox.ScreenPlaceOf(Sandbox.Trunk));
            Assert.That(Sandbox.Menu.IsOpen, Is.False);

            yield return Sandbox.RightClickAt(Sandbox.ScreenPlaceOf(Sandbox.Trunk));
            Assert.That(Sandbox.Menu.IsOpen, Is.True);
            Assert.That(selected, Is.Empty);
        }

        /// <summary>Esc を押すと閉じ、どの処理も実行しない。</summary>
        [UnityTest]
        public IEnumerator Escape_WhileOpen_ClosesWithoutSelecting()
        {
            yield return Sandbox.PressEscape();

            Assert.That(Sandbox.Menu.IsOpen, Is.False);
            Assert.That(selected, Is.Empty);
        }

        /// <summary>項目を選ぶと、閉じてから、その項目の処理だけを 1 回実行する。</summary>
        [UnityTest]
        public IEnumerator LeftClick_OnItem_ClosesThenRunsOnce()
        {
            yield return Sandbox.ClickItem("B");

            Assert.That(Sandbox.Menu.IsOpen, Is.False);
            Assert.That(selected, Is.EqualTo(new[] { "B open=False" }));
        }

        /// <summary>処理が例外を投げても、ログに残して閉じ、次に開いて別の項目を選べる。</summary>
        [UnityTest]
        public IEnumerator LeftClick_OnFailingItem_LogsAndStaysUsable()
        {
            yield return Sandbox.LeftClickAt(MenuSandbox.EmptyPlace);
            Sandbox.Menu.AddItem("C", () => throw new InvalidOperationException("項目の失敗"));
            yield return Sandbox.RightClickAt(Sandbox.ScreenPlaceOf(Sandbox.Trunk));
            LogAssert.Expect(LogType.Exception, new Regex("項目の失敗"));

            yield return Sandbox.ClickItem("C");
            Assert.That(Sandbox.Menu.IsOpen, Is.False);

            yield return Sandbox.RightClickAt(Sandbox.ScreenPlaceOf(Sandbox.Trunk));
            yield return Sandbox.ClickItem("A");
            Assert.That(selected, Is.EqualTo(new[] { "A open=False" }));
        }

        /// <summary>キャラクターが取り除かれたら閉じ、エラーは起きない。</summary>
        [UnityTest]
        public IEnumerator Character_Destroyed_Closes()
        {
            UnityEngine.Object.Destroy(Sandbox.Character);
            yield return MenuSandbox.WaitFrames();

            Assert.That(Sandbox.Menu.IsOpen, Is.False);
        }

        /// <summary>キャラクターが隠されたら閉じる。</summary>
        [UnityTest]
        public IEnumerator Character_Deactivated_Closes()
        {
            Sandbox.Character.SetActive(false);
            yield return MenuSandbox.WaitFrames();

            Assert.That(Sandbox.Menu.IsOpen, Is.False);
        }
    }
}
