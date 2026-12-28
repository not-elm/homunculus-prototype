using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Hmcs.Talk.Tests.Player
{
    /// <summary>キャラクターから話しかけた文が、フォーカスを変えずに吹き出しに出て、「返事をする」で入力欄に替わることを確かめる。</summary>
    [UnityPlatform(RuntimePlatform.WindowsEditor, RuntimePlatform.OSXEditor)]
    public sealed class TalkViewSpeakTests : TalkSandboxTests
    {
        const string Speech = "星座の本、半分まで読めたよ。";

        /// <summary>テストごとに、キャラクターを、右に空きのある所へ置く。</summary>
        [SetUp]
        public void PlaceCharacter()
        {
            Sandbox.MoveCharacterTo(0.3f);
        }

        /// <summary>閉じているときに話しかけると、文と「返事をする」だけが、頭と胴の右に出る。入力欄は出ない。</summary>
        [UnityTest]
        public IEnumerator Speak_WhileClosed_ShowsSpeechWithoutEntry()
        {
            Sandbox.Speak(Speech);
            yield return TalkSandbox.WaitFrames();

            var trunk = Sandbox.PanelRectOfTrunk();
            Assert.That(Sandbox.Talk.resolvedStyle.opacity, Is.EqualTo(1f));
            Assert.That(Sandbox.IsBubbleShown, Is.True);
            Assert.That(Sandbox.Text.text, Is.EqualTo(Speech));
            Assert.That(Sandbox.IsAnswerShown, Is.True);
            Assert.That(Sandbox.IsEntryShown, Is.False);
            Assert.That(Sandbox.Talk.worldBound.xMin, Is.GreaterThan(trunk.xMax));
            Assert.That(Sandbox.Answer.worldBound.yMin, Is.EqualTo(trunk.center.y).Within(1f));
            Assert.That(Sandbox.Answer.worldBound.height, Is.EqualTo(40f).Within(0.5f));
        }

        /// <summary>話しかけの吹き出しが出ている間にキャラクターが動いたら、同じだけ付いていく。</summary>
        [UnityTest]
        public IEnumerator Character_MovesWhileSpeechShown_Follows()
        {
            Sandbox.Speak(Speech);
            yield return TalkSandbox.WaitFrames();
            var talkBefore = Sandbox.Talk.worldBound.xMin;
            var trunkBefore = Sandbox.PanelRectOfTrunk().xMax;

            Sandbox.MoveCharacterTo(0.4f);
            yield return TalkSandbox.WaitFrames();

            var moved = Sandbox.PanelRectOfTrunk().xMax - trunkBefore;
            Assert.That(moved, Is.GreaterThan(30f));
            Assert.That(Sandbox.Talk.worldBound.xMin - talkBefore, Is.EqualTo(moved).Within(1f));
        }

        /// <summary>ほかの UI が選ばれていても、何も選ばれていなくても、話しかけの吹き出しは、フォーカスを取らない。</summary>
        /// <param name="otherSelected">ほかの UI が選ばれているか。</param>
        [UnityTest]
        public IEnumerator Speak_WhileClosed_LeavesFocusAlone([Values(true, false)] bool otherSelected)
        {
            var selected = otherSelected ? Sandbox.Character : null;
            EventSystem.current.SetSelectedGameObject(selected);

            Sandbox.Speak(Speech);
            yield return TalkSandbox.WaitFrames();
            yield return TalkSandbox.WaitFrames();

            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(selected));
            Assert.That(Sandbox.IsAnythingFocused, Is.False);
        }

        /// <summary>「返事をする」を押すと、吹き出しの文と場所はそのままで、入力欄に替わり、入力欄を押さなくても打って送れる。</summary>
        [UnityTest]
        public IEnumerator AnswerButton_Click_TurnsIntoEntry()
        {
            Sandbox.Speak(Speech);
            yield return TalkSandbox.WaitFrames();
            var bubbleBefore = Sandbox.Bubble.worldBound;

            yield return Sandbox.Click(Sandbox.AnswerButton);

            Assert.That(Sandbox.IsAnswerShown, Is.False);
            Assert.That(Sandbox.IsEntryShown, Is.True);
            Assert.That(Sandbox.IsInputFocused, Is.True);
            Assert.That(Sandbox.Text.text, Is.EqualTo(Speech));
            Assert.That(Sandbox.Bubble.worldBound, Is.EqualTo(bubbleBefore));
            Assert.That(Sandbox.Reply.Texts, Is.Empty);

            Sandbox.Type("おもしろかった？");
            yield return Sandbox.PressEnter();
            Assert.That(Sandbox.Reply.Texts, Is.EqualTo(new[] { "おもしろかった？" }));
            Sandbox.Reply.Deliver("うん。");
            Assert.That(Sandbox.Text.text, Is.EqualTo("うん。"));
        }

        /// <summary>閉じるボタンを押すと消え、発言は送られない。次に開いた会話の画面にも、文は残らない。</summary>
        [UnityTest]
        public IEnumerator AnswerCloseButton_Click_Closes()
        {
            Sandbox.Speak(Speech);
            yield return TalkSandbox.WaitFrames();

            yield return Sandbox.Click(Sandbox.AnswerCloseButton);
            Assert.That(Sandbox.View.IsOpen, Is.False);
            Assert.That(Sandbox.Reply.Texts, Is.Empty);

            Sandbox.Open();
            yield return TalkSandbox.WaitFrames();
            Assert.That(Sandbox.IsBubbleShown, Is.False);
            Assert.That(Sandbox.IsAnswerShown, Is.False);
            Assert.That(Sandbox.IsEntryShown, Is.True);
        }

        /// <summary>吹き出しを押しても、入力欄にフォーカスは移らず、吹き出しは出たままである。</summary>
        [UnityTest]
        public IEnumerator Bubble_Click_KeepsSpeech()
        {
            Sandbox.Speak(Speech);
            yield return TalkSandbox.WaitFrames();

            yield return Sandbox.Click(Sandbox.Bubble);

            Assert.That(Sandbox.View.IsSpeechOnly, Is.True);
            Assert.That(Sandbox.IsInputFocused, Is.False);
        }

        /// <summary>入力欄が空で開いているときに話しかけると、吹き出しの文だけが替わり、入力欄とフォーカスは変わらない。</summary>
        [UnityTest]
        public IEnumerator Speak_WhileEntryShown_ReplacesOnlyText()
        {
            Sandbox.Open();
            yield return TalkSandbox.WaitFrames();
            Sandbox.Type("おはよう");
            yield return Sandbox.PressEnter();
            Sandbox.Reply.Deliver("おはよう。");
            Sandbox.Reply.Complete();
            yield return TalkSandbox.WaitFrames();

            Assert.That(Sandbox.View.CanSpeak, Is.True);
            Sandbox.Speak(Speech);
            yield return TalkSandbox.WaitFrames();

            Assert.That(Sandbox.Text.text, Is.EqualTo(Speech));
            Assert.That(Sandbox.IsEntryShown, Is.True);
            Assert.That(Sandbox.IsAnswerShown, Is.False);
            Assert.That(Sandbox.IsInputFocused, Is.True);
        }

        /// <summary>知らせのあとに話しかけると、知らせの色が残らない。</summary>
        [UnityTest]
        public IEnumerator Speak_AfterNotice_UsesUsualColor()
        {
            Sandbox.Open();
            yield return TalkSandbox.WaitFrames();
            Sandbox.Type("おはよう");
            yield return Sandbox.PressEnter();
            Sandbox.Reply.Fail(new TalkFailedException("返事を受け取れませんでした。", new Exception()));
            yield return TalkSandbox.WaitFrames();

            Sandbox.Speak(Speech);

            Assert.That(Sandbox.Text.ClassListContains("talk-text--notice"), Is.False);
        }

        /// <summary>返事を作っている間に話しかけても、吹き出しは替わらない。返事のほうが、あとに届くからである。</summary>
        [UnityTest]
        public IEnumerator Speak_WhileReplying_KeepsReply()
        {
            Sandbox.Open();
            yield return TalkSandbox.WaitFrames();
            Sandbox.Type("おはよう");
            yield return Sandbox.PressEnter();
            Sandbox.Reply.Deliver("おは");

            Assert.That(Sandbox.View.CanSpeak, Is.False);
            Sandbox.Speak(Speech);
            Sandbox.Reply.Deliver("よう。");

            Assert.That(Sandbox.Text.text, Is.EqualTo("おはよう。"));
        }

        /// <summary>話しかけてよいのは、閉じているときと、入力欄が空で開いているときである。</summary>
        [UnityTest]
        public IEnumerator CanSpeak_FollowsState()
        {
            Assert.That(Sandbox.View.CanSpeak, Is.True);

            Sandbox.Speak(Speech);
            Assert.That(Sandbox.View.CanSpeak, Is.False);
            Sandbox.View.CloseSpeech();
            Assert.That(Sandbox.View.CanSpeak, Is.True);

            Sandbox.Open();
            yield return TalkSandbox.WaitFrames();
            Assert.That(Sandbox.View.CanSpeak, Is.True);
            Sandbox.Type("お");
            Assert.That(Sandbox.View.CanSpeak, Is.False);
            Sandbox.Type("");
            Assert.That(Sandbox.View.CanSpeak, Is.True);
        }

        /// <summary>前に出したままなら、10 分で消える。</summary>
        [UnityTest]
        public IEnumerator Speech_InFrontForTenMinutes_Closes()
        {
            Sandbox.Speak(Speech);
            yield return Sandbox.PassMinutes(9);
            Assert.That(Sandbox.View.IsOpen, Is.True);

            yield return Sandbox.PassMinutes(1);

            Assert.That(Sandbox.View.IsOpen, Is.False);
        }

        /// <summary>後ろにある間は消えずに待ち、前に出してから 10 分で消える。後ろにあるままなら、話しかけてから 4 時間で消える。</summary>
        /// <param name="comesBack">1 時間後に、前に出すか。</param>
        [UnityTest]
        public IEnumerator Speech_Behind_Waits([Values(true, false)] bool comesBack)
        {
            Sandbox.IsInFront = false;
            Sandbox.Speak(Speech);
            yield return Sandbox.PassMinutes(60);
            Assert.That(Sandbox.View.IsOpen, Is.True);

            Sandbox.IsInFront = comesBack;
            yield return Sandbox.PassMinutes(comesBack ? 9 : 179);
            Assert.That(Sandbox.View.IsOpen, Is.True);
            yield return Sandbox.PassMinutes(1);

            Assert.That(Sandbox.View.IsOpen, Is.False);
        }

        /// <summary>「返事をする」を押したあとは、時間では消えない。</summary>
        [UnityTest]
        public IEnumerator Speech_AfterAnswerButton_NeverTimesOut()
        {
            Sandbox.Speak(Speech);
            yield return TalkSandbox.WaitFrames();
            yield return Sandbox.Click(Sandbox.AnswerButton);

            Sandbox.Now = Sandbox.Now.AddHours(5);
            yield return Sandbox.PassMinutes(11);

            Assert.That(Sandbox.View.IsOpen, Is.True);
            Assert.That(Sandbox.Text.text, Is.EqualTo(Speech));
        }

        /// <summary>キャラクターがいなくなったら消え、エラーは起きない。</summary>
        [UnityTest]
        public IEnumerator Character_DestroyedWhileSpeechShown_Closes()
        {
            Sandbox.Speak(Speech);
            yield return TalkSandbox.WaitFrames();

            UnityEngine.Object.Destroy(Sandbox.Character);
            yield return TalkSandbox.WaitFrames();

            Assert.That(Sandbox.View.IsOpen, Is.False);
            Assert.That(Sandbox.Talk.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
        }

        /// <summary>外から閉じると、入力欄なしの吹き出しは消え、入力欄が出ている会話の画面は残る。</summary>
        [UnityTest]
        public IEnumerator CloseSpeech_ClosesOnlySpeechWithoutEntry()
        {
            Sandbox.Speak(Speech);
            yield return TalkSandbox.WaitFrames();
            Sandbox.View.CloseSpeech();
            Assert.That(Sandbox.View.IsOpen, Is.False);

            Sandbox.Open();
            yield return TalkSandbox.WaitFrames();
            Sandbox.Type("打ちかけ");
            Sandbox.View.CloseSpeech();

            Assert.That(Sandbox.View.IsOpen, Is.True);
            Assert.That(Sandbox.Input.value, Is.EqualTo("打ちかけ"));
        }

        /// <summary>話しかけの吹き出しが出ているときに開くと、文を残して、入力欄に替わる。</summary>
        [UnityTest]
        public IEnumerator Open_WhileSpeechShown_TurnsIntoEntry()
        {
            Sandbox.Speak(Speech);
            yield return TalkSandbox.WaitFrames();

            Sandbox.OpenWith(Speech);
            yield return TalkSandbox.WaitFrames();

            Assert.That(Sandbox.IsAnswerShown, Is.False);
            Assert.That(Sandbox.IsEntryShown, Is.True);
            Assert.That(Sandbox.IsInputFocused, Is.True);
            Assert.That(Sandbox.Text.text, Is.EqualTo(Speech));
        }

        /// <summary>返事をしていない話しかけを渡して開くと、その文が吹き出しに出て、そのまま打てる。</summary>
        [UnityTest]
        public IEnumerator Open_WithUnansweredSpeech_ShowsIt()
        {
            Sandbox.OpenWith(Speech);
            yield return TalkSandbox.WaitFrames();

            Assert.That(Sandbox.IsBubbleShown, Is.True);
            Assert.That(Sandbox.Text.text, Is.EqualTo(Speech));
            Assert.That(Sandbox.IsEntryShown, Is.True);
            Assert.That(Sandbox.IsInputFocused, Is.True);
        }

        /// <summary>空白だけの文では、話しかけられない。</summary>
        [Test]
        public void Speak_BlankText_IsRefused()
        {
            Assert.Throws<ArgumentException>(() => Sandbox.Speak(" \n"));
        }
    }
}
