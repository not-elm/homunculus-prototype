using System;
using System.Collections;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hmcs.Talk.Tests.Player
{
    /// <summary>発言を送ること、返事が届いたところから出ること、返事の間は送れないこと、失敗の知らせを確かめる。</summary>
    [UnityPlatform(RuntimePlatform.WindowsEditor, RuntimePlatform.OSXEditor)]
    public sealed class TalkViewSendTests : TalkSandboxTests
    {
        const string NoticeClass = "talk-text--notice";

        /// <summary>テストごとに、会話の画面を開いておく。</summary>
        [UnitySetUp]
        public IEnumerator OpenTalk()
        {
            Sandbox.Open();
            yield return TalkSandbox.WaitFrames();
            Assert.That(Sandbox.IsInputFocused, Is.True);
        }

        /// <summary>Enter を押すと、打ったままの文が 1 回だけ渡り、入力欄が空になる。入力欄には、続けて打てる。</summary>
        [UnityTest]
        public IEnumerator Enter_WithText_SendsOnceAndClearsInput()
        {
            Sandbox.Type(" おはよう ");

            yield return Sandbox.PressEnter();

            Assert.That(Sandbox.Reply.Texts, Is.EqualTo(new[] { " おはよう " }));
            Assert.That(Sandbox.Input.value, Is.Empty);
            Assert.That(Sandbox.IsInputFocused, Is.True);
        }

        /// <summary>「送る」を押すと、文が 1 回だけ渡り、入力欄が空になる。</summary>
        [UnityTest]
        public IEnumerator SendButton_WithText_SendsOnceAndClearsInput()
        {
            Sandbox.Type("おはよう");
            yield return TalkSandbox.WaitFrames();

            yield return Sandbox.Click(Sandbox.SendButton);

            Assert.That(Sandbox.Reply.Texts, Is.EqualTo(new[] { "おはよう" }));
            Assert.That(Sandbox.Input.value, Is.Empty);
            Assert.That(Sandbox.IsInputFocused, Is.True);
        }

        /// <summary>入力欄が空か、空白だけなら、Enter でも「送る」でも渡らず、「送る」は押せない。</summary>
        /// <param name="typed">入力欄の文。</param>
        [UnityTest]
        public IEnumerator Send_BlankText_DoesNothing([Values("", "   ", "　\t")] string typed)
        {
            Sandbox.Type(typed);
            yield return TalkSandbox.WaitFrames();

            yield return Sandbox.PressEnter();
            yield return Sandbox.Click(Sandbox.SendButton);

            Assert.That(Sandbox.Reply.Texts, Is.Empty);
            Assert.That(Sandbox.IsBubbleShown, Is.False);
            Assert.That(Sandbox.SendButton.enabledSelf, Is.False);
        }

        /// <summary>文を打つと「送る」を押せるようになり、消すと押せなくなる。</summary>
        [UnityTest]
        public IEnumerator SendButton_FollowsInput()
        {
            Assert.That(Sandbox.SendButton.enabledSelf, Is.False);

            Sandbox.Type("あ");
            yield return null;
            Assert.That(Sandbox.SendButton.enabledSelf, Is.True);

            Sandbox.Type("");
            yield return null;
            Assert.That(Sandbox.SendButton.enabledSelf, Is.False);
        }

        /// <summary>送ってから最初の部分が届くまで、待っている印が出る。</summary>
        [UnityTest]
        public IEnumerator Send_BeforeFirstPart_ShowsWaitingMark()
        {
            yield return SendText("おはよう");

            Assert.That(Sandbox.IsBubbleShown, Is.True);
            Assert.That(Sandbox.Text.text, Is.EqualTo("…"));
            Assert.That(Sandbox.Text.ClassListContains(NoticeClass), Is.False);
        }

        /// <summary>返事は、届いた部分から順に増える。待っている印は、最初の部分で消える。</summary>
        [UnityTest]
        public IEnumerator Reply_ArrivingInParts_GrowsInOrder()
        {
            yield return SendText("おはよう");

            Sandbox.Reply.Deliver("おは");
            Assert.That(Sandbox.Text.text, Is.EqualTo("おは"));
            Sandbox.Reply.Deliver("よう。");
            Assert.That(Sandbox.Text.text, Is.EqualTo("おはよう。"));
            Sandbox.Reply.Deliver("よく眠れた？");
            Sandbox.Reply.Complete();
            yield return TalkSandbox.WaitFrames();

            Assert.That(Sandbox.Text.text, Is.EqualTo("おはよう。よく眠れた？"));
            Assert.That(Sandbox.IsBubbleShown, Is.True);
        }

        /// <summary>次の発言を送ると、前の返事は消えて、待っている印が出る。新しい返事だけが出る。</summary>
        [UnityTest]
        public IEnumerator Send_AfterReply_ReplacesPreviousReply()
        {
            yield return SendText("おはよう");
            Sandbox.Reply.Deliver("おはよう。");
            Sandbox.Reply.Complete();
            yield return TalkSandbox.WaitFrames();

            yield return SendText("今日は何するの");
            Assert.That(Sandbox.Text.text, Is.EqualTo("…"));

            Sandbox.Reply.Deliver("本を読むよ。");
            Assert.That(Sandbox.Text.text, Is.EqualTo("本を読むよ。"));
            Assert.That(Sandbox.Reply.Texts, Is.EqualTo(new[] { "おはよう", "今日は何するの" }));
        }

        /// <summary>返事の途中は、Enter でも「送る」でも渡らず、打った文は入力欄に残る。返事が終わると、そのまま送れる。</summary>
        [UnityTest]
        public IEnumerator Send_WhileReplying_IsBlockedUntilReplyEnds()
        {
            yield return SendText("おはよう");
            Sandbox.Reply.Deliver("おは");

            Sandbox.Type("今日は何するの");
            yield return Sandbox.PressEnter();
            yield return Sandbox.Click(Sandbox.SendButton);

            Assert.That(Sandbox.Reply.Texts, Is.EqualTo(new[] { "おはよう" }));
            Assert.That(Sandbox.Input.value, Is.EqualTo("今日は何するの"));
            Assert.That(Sandbox.SendButton.enabledSelf, Is.False);
            Assert.That(Sandbox.Text.text, Is.EqualTo("おは"));

            Sandbox.Reply.Complete();
            yield return TalkSandbox.WaitFrames();
            Assert.That(Sandbox.SendButton.enabledSelf, Is.True);
            yield return Sandbox.PressEnter();

            Assert.That(Sandbox.Reply.Texts, Is.EqualTo(new[] { "おはよう", "今日は何するの" }));
        }

        /// <summary>返事を作れなかったら、途中まで出ていた返事を消して、知らせの文を、知らせの見た目で出す。そのあと送れる。</summary>
        [UnityTest]
        public IEnumerator Reply_Fails_ShowsNoticeInsteadOfPartialReply()
        {
            yield return SendText("おはよう");
            Sandbox.Reply.Deliver("おは");

            Sandbox.Reply.Fail(new TalkFailedException("少し待ってから、もう一度送ってください。", new Exception("元の失敗")));
            yield return TalkSandbox.WaitFrames();

            Assert.That(Sandbox.Text.text, Is.EqualTo("少し待ってから、もう一度送ってください。"));
            Assert.That(Sandbox.Text.ClassListContains(NoticeClass), Is.True);
            Assert.That(Sandbox.Reply.Texts, Is.EqualTo(new[] { "おはよう" }));

            yield return SendText("もう一度");
            Assert.That(Sandbox.Reply.Texts, Is.EqualTo(new[] { "おはよう", "もう一度" }));
            Assert.That(Sandbox.Text.text, Is.EqualTo("…"));
            Assert.That(Sandbox.Text.ClassListContains(NoticeClass), Is.False);
        }

        /// <summary>思わぬ例外で終わったら、ログに残して、決まった知らせを出す。</summary>
        [UnityTest]
        public IEnumerator Reply_ThrowsUnexpectedly_LogsAndShowsDefaultNotice()
        {
            yield return SendText("おはよう");
            LogAssert.Expect(LogType.Exception, new Regex("思わぬ失敗"));

            Sandbox.Reply.Fail(new InvalidOperationException("思わぬ失敗"));
            yield return TalkSandbox.WaitFrames();

            Assert.That(Sandbox.Text.text, Is.EqualTo("返事を受け取れませんでした。"));
            Assert.That(Sandbox.Text.ClassListContains(NoticeClass), Is.True);
            Assert.That(Sandbox.SendButton.enabledSelf, Is.False);
            Sandbox.Type("あ");
            yield return null;
            Assert.That(Sandbox.SendButton.enabledSelf, Is.True);
        }

        /// <summary>空白のない長い文は、吹き出しの幅で折り返され、横にはみ出さない。</summary>
        [UnityTest]
        public IEnumerator Reply_LongerThanWidth_WrapsInsideBubble()
        {
            yield return SendText("おはよう");
            Sandbox.Reply.Deliver("あ");
            yield return TalkSandbox.WaitFrames();
            var oneLine = Sandbox.Text.worldBound.height;

            Sandbox.Reply.Deliver(new string('あ', 60));
            yield return TalkSandbox.WaitFrames();

            Assert.That(Sandbox.Text.worldBound.height, Is.GreaterThan(oneLine * 2.5f));
            Assert.That(Sandbox.Text.worldBound.xMax, Is.LessThanOrEqualTo(Sandbox.Bubble.worldBound.xMax));
            Assert.That(Sandbox.Bubble.worldBound.width, Is.EqualTo(320f).Within(0.5f));
        }

        /// <summary>長い返事では、吹き出しの高さが上限で止まり、届いている間は末尾が見える。入力欄は動かない。届き終わると、初めの部分へ戻せる。</summary>
        [UnityTest]
        public IEnumerator Reply_TallerThanLimit_StopsAtLimitAndShowsEnd()
        {
            yield return SendText("おはよう");
            var entryBefore = Sandbox.Entry.worldBound;

            for (var i = 0; i < 8; i++)
            {
                Sandbox.Reply.Deliver(new string('あ', 80));
                yield return TalkSandbox.WaitFrames();
            }

            var view = Sandbox.Bubble.contentViewport.worldBound;
            Assert.That(Sandbox.Bubble.worldBound.height, Is.EqualTo(240f).Within(0.5f));
            Assert.That(Sandbox.Text.worldBound.height, Is.GreaterThan(view.height));
            Assert.That(Sandbox.Text.worldBound.yMax, Is.EqualTo(view.yMax).Within(1f));
            Assert.That(Sandbox.Entry.worldBound, Is.EqualTo(entryBefore));

            Sandbox.Reply.Complete();
            yield return TalkSandbox.WaitFrames();
            Sandbox.Bubble.scrollOffset = Vector2.zero;
            yield return TalkSandbox.WaitFrames();

            Assert.That(Sandbox.Text.worldBound.yMin, Is.EqualTo(view.yMin).Within(1f));
        }

        /// <summary>吹き出しが伸びても、入力欄の位置は変わらず、吹き出しは入力欄の上に出る。</summary>
        [UnityTest]
        public IEnumerator Reply_Grows_BubbleExtendsUpwardAboveEntry()
        {
            var entryBefore = Sandbox.Entry.worldBound;
            yield return SendText("おはよう");
            Sandbox.Reply.Deliver(new string('あ', 70));
            yield return TalkSandbox.WaitFrames();

            Assert.That(Sandbox.Entry.worldBound, Is.EqualTo(entryBefore));
            Assert.That(Sandbox.Bubble.worldBound.yMax, Is.LessThan(entryBefore.yMin));
            Assert.That(Sandbox.Bubble.worldBound.yMin, Is.GreaterThanOrEqualTo(0f));
        }

        IEnumerator SendText(string typed)
        {
            Sandbox.Type(typed);
            yield return Sandbox.PressEnter();
        }
    }
}
