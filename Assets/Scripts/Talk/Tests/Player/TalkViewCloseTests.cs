using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hmcs.Talk.Tests.Player
{
    /// <summary>Esc と閉じるボタンで閉じること、閉じたら返事を取り消して中身を残さないこと、外を押しても閉じないことを確かめる。</summary>
    [UnityPlatform(RuntimePlatform.WindowsEditor, RuntimePlatform.OSXEditor)]
    public sealed class TalkViewCloseTests : TalkSandboxTests
    {
        /// <summary>テストごとに、会話の画面を開いておく。</summary>
        [UnitySetUp]
        public IEnumerator OpenTalk()
        {
            Sandbox.MoveCharacterTo(0.3f);
            Sandbox.Open();
            yield return TalkSandbox.WaitFrames();
        }

        /// <summary>Esc を押すと閉じる。</summary>
        [UnityTest]
        public IEnumerator Escape_WhileOpen_Closes()
        {
            yield return Sandbox.PressEscape();

            Assert.That(Sandbox.View.IsOpen, Is.False);
            Assert.That(Sandbox.Talk.resolvedStyle.display, Is.EqualTo(UnityEngine.UIElements.DisplayStyle.None));
        }

        /// <summary>閉じるボタンを押すと閉じる。</summary>
        [UnityTest]
        public IEnumerator CloseButton_Click_Closes()
        {
            yield return Sandbox.Click(Sandbox.CloseButton);

            Assert.That(Sandbox.View.IsOpen, Is.False);
        }

        /// <summary>キャラクターの体か、何もない所を左クリックしても閉じず、中身も変わらない。体のクリックは、当たり判定に届く。</summary>
        [UnityTest]
        public IEnumerator LeftClick_OutsideTalk_KeepsOpenWithContents()
        {
            yield return ShowReplyAndDraft();

            yield return Sandbox.LeftClickAt(Sandbox.ScreenPlaceOfTrunk());
            yield return Sandbox.LeftClickAt(TalkSandbox.EmptyPlace);

            Assert.That(Sandbox.View.IsOpen, Is.True);
            Assert.That(Sandbox.Text.text, Is.EqualTo("おはよう。"));
            Assert.That(Sandbox.Input.value, Is.EqualTo("打ちかけ"));
            Assert.That(Sandbox.Clicks.LeftClicks, Is.EqualTo(1));
        }

        /// <summary>キャラクターの体や、何もない所を押したあとも、フォーカスは入力欄に戻り、Esc で閉じられる。</summary>
        [UnityTest]
        public IEnumerator LeftClick_OutsideTalk_ThenEscape_Closes()
        {
            yield return Sandbox.LeftClickAt(Sandbox.ScreenPlaceOfTrunk());
            yield return Sandbox.LeftClickAt(TalkSandbox.EmptyPlace);
            yield return TalkSandbox.WaitFrames();
            Assert.That(Sandbox.IsInputFocused, Is.True);

            yield return Sandbox.PressEscape();

            Assert.That(Sandbox.View.IsOpen, Is.False);
        }

        /// <summary>返事の途中で閉じると、返事を作ることが取り消され、知らせもエラーも出ない。</summary>
        [UnityTest]
        public IEnumerator Close_WhileReplying_CancelsWithoutNotice()
        {
            Sandbox.Type("おはよう");
            yield return Sandbox.PressEnter();
            Sandbox.Reply.Deliver("おは");

            yield return Sandbox.PressEscape();

            Assert.That(Sandbox.View.IsOpen, Is.False);
            Assert.That(Sandbox.Reply.CancelledCount, Is.EqualTo(1));
            Assert.That(Sandbox.Text.text, Is.Empty);
        }

        /// <summary>閉じてから開き直すと、吹き出しは出ておらず、入力欄は空である。</summary>
        [UnityTest]
        public IEnumerator Reopen_AfterClose_IsEmpty()
        {
            yield return ShowReplyAndDraft();
            yield return Sandbox.Click(Sandbox.CloseButton);

            Sandbox.Open();
            yield return TalkSandbox.WaitFrames();

            Assert.That(Sandbox.View.IsOpen, Is.True);
            Assert.That(Sandbox.IsBubbleShown, Is.False);
            Assert.That(Sandbox.Input.value, Is.Empty);
            Assert.That(Sandbox.SendButton.enabledSelf, Is.False);
            Assert.That(Sandbox.IsInputFocused, Is.True);
        }

        /// <summary>閉じたあとに届いた部分と終わりは、開き直した画面に出ない。開き直したあとは、新しく送れる。</summary>
        [UnityTest]
        public IEnumerator PartAfterClose_IsNotShownAndNextSendWorks()
        {
            Sandbox.Type("おはよう");
            yield return Sandbox.PressEnter();
            yield return Sandbox.PressEscape();
            Sandbox.Open();
            yield return TalkSandbox.WaitFrames();

            Sandbox.Reply.DeliverTo(0, "遅れて届いた部分");
            yield return TalkSandbox.WaitFrames();
            Assert.That(Sandbox.IsBubbleShown, Is.False);

            Sandbox.Type("もう一度");
            yield return Sandbox.PressEnter();
            Sandbox.Reply.DeliverTo(0, "遅れて届いた部分");
            Assert.That(Sandbox.Text.text, Is.EqualTo("…"));

            Sandbox.Reply.Deliver("こんにちは。");
            Sandbox.Reply.Complete();
            yield return TalkSandbox.WaitFrames();

            Assert.That(Sandbox.Reply.Texts, Is.EqualTo(new[] { "おはよう", "もう一度" }));
            Assert.That(Sandbox.Text.text, Is.EqualTo("こんにちは。"));
            Assert.That(Sandbox.Reply.CancelledCount, Is.EqualTo(1));
        }

        /// <summary>キャラクターがいなくなって閉じたときも、作っている途中の返事を取り消す。</summary>
        [UnityTest]
        public IEnumerator Character_DestroyedWhileReplying_Cancels()
        {
            Sandbox.Type("おはよう");
            yield return Sandbox.PressEnter();

            Object.Destroy(Sandbox.Character);
            yield return TalkSandbox.WaitFrames();

            Assert.That(Sandbox.View.IsOpen, Is.False);
            Assert.That(Sandbox.Reply.CancelledCount, Is.EqualTo(1));
        }

        /// <summary>会話の画面のコンポーネントが無効になったら、閉じて、返事を取り消す。</summary>
        [UnityTest]
        public IEnumerator View_Disabled_ClosesAndCancels()
        {
            Sandbox.Type("おはよう");
            yield return Sandbox.PressEnter();

            Sandbox.View.enabled = false;
            yield return TalkSandbox.WaitFrames();

            Assert.That(Sandbox.View.IsOpen, Is.False);
            Assert.That(Sandbox.Reply.CancelledCount, Is.EqualTo(1));
        }

        IEnumerator ShowReplyAndDraft()
        {
            Sandbox.Type("おはよう");
            yield return Sandbox.PressEnter();
            Sandbox.Reply.Deliver("おはよう。");
            Sandbox.Reply.Complete();
            Sandbox.Type("打ちかけ");
            yield return TalkSandbox.WaitFrames();
        }
    }
}
