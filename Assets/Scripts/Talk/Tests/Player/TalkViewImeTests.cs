using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hmcs.Talk.Tests.Player
{
    /// <summary>IME が変換の候補を出す位置を、入力欄の並びの下に置くことを確かめる。</summary>
    /// <remarks>候補のウィンドウは OS が描くので、テストでは、OS に渡した位置だけを見る。</remarks>
    [UnityPlatform(RuntimePlatform.WindowsEditor, RuntimePlatform.OSXEditor)]
    public sealed class TalkViewImeTests : TalkSandboxTests
    {
        static readonly Vector2 Untouched = new Vector2(3f, 7f);

        /// <summary>入力欄にフォーカスがある間、候補を出す位置は、入力欄の並びの下の端より下で、横は入力欄の中にある。</summary>
        [UnityTest]
        public IEnumerator Open_ImePlace_IsBelowEntryAtCaret()
        {
            Sandbox.MoveCharacterTo(0.3f);

            Sandbox.Open();
            yield return TalkSandbox.WaitFrames();

            AssertImePlaceIsBelowEntry();
        }

        /// <summary>キャラクターが動いて、入力欄が付いていくと、候補を出す位置も付いていく。</summary>
        [UnityTest]
        public IEnumerator CharacterMoves_ImePlace_FollowsEntry()
        {
            Sandbox.MoveCharacterTo(0.3f, 0.7f);
            Sandbox.Open();
            yield return TalkSandbox.WaitFrames();
            var before = Sandbox.ImePlace;

            Sandbox.MoveCharacterTo(0.5f, 0.4f);
            yield return TalkSandbox.WaitFrames();

            Assert.That(Sandbox.ImePlace.y, Is.GreaterThan(before.y));
            AssertImePlaceIsBelowEntry();
        }

        /// <summary>メニューが開いて、入力欄からフォーカスが外れている間は、候補を出す位置を書き換えない。</summary>
        [UnityTest]
        public IEnumerator MenuOpen_ImePlace_IsLeftAlone()
        {
            Sandbox.Menu.AddItem("A", () => { });
            Sandbox.MoveCharacterTo(0.3f);
            Sandbox.Open();
            yield return TalkSandbox.WaitFrames();
            yield return Sandbox.RightClickAt(Sandbox.ScreenPlaceOfTrunk());
            yield return TalkSandbox.WaitFrames();
            Assert.That(Sandbox.IsInputFocused, Is.False);

            Input.compositionCursorPos = Untouched;
            yield return TalkSandbox.WaitFrames();

            Assert.That(Input.compositionCursorPos, Is.EqualTo(Untouched));
        }

        /// <summary>閉じたあとは、候補を出す位置を書き換えない。</summary>
        [UnityTest]
        public IEnumerator Close_ImePlace_IsLeftAlone()
        {
            Sandbox.Open();
            yield return TalkSandbox.WaitFrames();
            yield return Sandbox.PressEscape();
            yield return TalkSandbox.WaitFrames();
            Assert.That(Sandbox.View.IsOpen, Is.False);

            Input.compositionCursorPos = Untouched;
            yield return TalkSandbox.WaitFrames();

            Assert.That(Input.compositionCursorPos, Is.EqualTo(Untouched));
        }

        void AssertImePlaceIsBelowEntry()
        {
            Assert.That(Sandbox.IsInputFocused, Is.True);
            Assert.That(Sandbox.ImePlace.y, Is.GreaterThanOrEqualTo(Sandbox.Entry.worldBound.yMax));
            Assert.That(Sandbox.ImePlace.y, Is.LessThan(Sandbox.Entry.worldBound.yMax + 12f));
            Assert.That(Sandbox.ImePlace.x, Is.InRange(Sandbox.Input.worldBound.xMin, Sandbox.Input.worldBound.xMax));
        }
    }
}
