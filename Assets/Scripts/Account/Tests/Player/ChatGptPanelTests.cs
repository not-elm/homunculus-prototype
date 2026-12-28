using System.Collections;
using Hmcs.Llm.OpenAI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hmcs.Account.Tests.Player
{
    /// <summary>ChatGPT の画面が、状態に合わせて変わり、ボタンが決まった頼みを出し、閉じられることを確かめる。</summary>
    [UnityPlatform(RuntimePlatform.WindowsEditor, RuntimePlatform.OSXEditor)]
    public sealed class ChatGptPanelTests
    {
        const float Gap = 12f;

        AccountSandbox sandbox;

        /// <summary>場を作り、画面ができるのを待つ。</summary>
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            sandbox?.Dispose();
            sandbox = new AccountSandbox();
            yield return AccountSandbox.WaitFrames();
        }

        /// <summary>場を片付ける。</summary>
        [TearDown]
        public void TearDown()
        {
            sandbox?.Dispose();
        }

        /// <summary>頭と胴の左に、上の端をそろえて出て、キャラクターが動くと付いていく。</summary>
        [UnityTest]
        public IEnumerator Open_CharacterMoves_IsFollowed()
        {
            yield return sandbox.OpenAndWait();
            AssertBesideTrunk();

            sandbox.MoveCharacterBy(new Vector3(1f, 0.5f, 0f));
            yield return AccountSandbox.WaitFrames();

            AssertBesideTrunk();
        }

        /// <summary>初めて開くと、誘う文とボタンだけが出て、知らせと下のボタンは出ない。</summary>
        [UnityTest]
        public IEnumerator Open_SignedOut_ShowsOnlyNeededParts()
        {
            yield return sandbox.OpenAndWait();

            Assert.That(AccountSandbox.IsShown(sandbox.Surface), Is.True);
            Assert.That(sandbox.ShownTextOf("gpt-text"), Does.StartWith("キャラクターは"));
            Assert.That(sandbox.ShownTextOf("gpt-detail"), Is.Null);
            Assert.That(sandbox.ShownTextOf("gpt-notice"), Is.Null);
            Assert.That(sandbox.ShownTextOf("gpt-primary"), Is.EqualTo("ChatGPT で続ける"));
            Assert.That(sandbox.ShownTextOf("gpt-secondary"), Is.Null);
        }

        /// <summary>開いている間に状態が変わると、文とボタンが変わる。</summary>
        [UnityTest]
        public IEnumerator State_ChangesWhileOpen_IsShown()
        {
            yield return sandbox.OpenAndWait();

            sandbox.Account.State = ChatGptSessionState.SignedIn;
            sandbox.Account.Email = "user@example.com";
            sandbox.Account.IsUsageLimited = true;
            yield return AccountSandbox.WaitFrames();

            Assert.That(sandbox.ShownTextOf("gpt-detail"), Is.EqualTo("user@example.com"));
            Assert.That(sandbox.ShownTextOf("gpt-notice"), Does.StartWith("契約枠の上限になりました"));
            Assert.That(sandbox.ShownTextOf("gpt-secondary"), Is.EqualTo("サインアウト"));
        }

        /// <summary>状態ごとのボタンが、決まった頼みを出す。</summary>
        [UnityTest]
        public IEnumerator Buttons_EachState_AskAccount()
        {
            sandbox.Account.KnowsAccount = true;
            yield return sandbox.OpenAndWait();
            yield return sandbox.Submit(sandbox.Primary);
            yield return sandbox.Submit(sandbox.Secondary);
            sandbox.Account.State = ChatGptSessionState.WaitingForBrowser;
            yield return AccountSandbox.WaitFrames();
            yield return sandbox.Submit(sandbox.Primary);
            sandbox.Account.State = ChatGptSessionState.SignedIn;
            yield return AccountSandbox.WaitFrames();
            yield return sandbox.Submit(sandbox.Primary);
            yield return sandbox.Submit(sandbox.Secondary);

            Assert.That(sandbox.Account.Calls, Is.EqualTo(new[] { "sign in", "sign in as new", "cancel", "show usage", "sign out" }));
            Assert.That(sandbox.Panel.IsOpen, Is.True);
        }

        /// <summary>説明の「わかった」は、読み終えたことを伝えて、画面を閉じる。</summary>
        [UnityTest]
        public IEnumerator FinishIntroduction_ClosesPanel()
        {
            sandbox.Account.State = ChatGptSessionState.SignedIn;
            sandbox.Account.IsIntroductionDue = true;
            yield return sandbox.OpenAndWait();

            yield return sandbox.Submit(sandbox.Primary);

            Assert.That(sandbox.Account.Calls, Is.EqualTo(new[] { "finish introduction" }));
            Assert.That(sandbox.Panel.IsOpen, Is.False);
        }

        /// <summary>役が替わった直後のボタンは押せない。続けて 2 回押しても、始めたサインインをやめない。</summary>
        [UnityTest]
        public IEnumerator Primary_PressedTwice_DoesNotCancel()
        {
            sandbox.Panel.SettleTime = 0.3f;
            yield return sandbox.OpenAndWait();
            yield return new WaitForSecondsRealtime(0.35f);
            yield return sandbox.Submit(sandbox.Primary);
            sandbox.Account.State = ChatGptSessionState.WaitingForBrowser;
            yield return null;

            yield return sandbox.Submit(sandbox.Primary);
            Assert.That(sandbox.Account.Calls, Is.EqualTo(new[] { "sign in" }));

            yield return new WaitForSecondsRealtime(0.35f);
            yield return sandbox.Submit(sandbox.Primary);
            Assert.That(sandbox.Account.Calls, Is.EqualTo(new[] { "sign in", "cancel" }));
        }

        /// <summary>サインアウトしている間は、どちらのボタンも押せず、それでも Esc で閉じられる。</summary>
        [UnityTest]
        public IEnumerator SigningOut_ButtonsAreDisabledAndEscapeWorks()
        {
            sandbox.Account.State = ChatGptSessionState.SignedIn;
            yield return sandbox.OpenAndWait();
            sandbox.Secondary.Focus();

            sandbox.Account.State = ChatGptSessionState.SigningOut;
            yield return AccountSandbox.WaitFrames();

            Assert.That(sandbox.Primary.enabledInHierarchy || sandbox.Secondary.enabledInHierarchy, Is.False);
            Assert.That(sandbox.Focused, Is.SameAs(sandbox.Surface));
            yield return sandbox.PressEscape();
            Assert.That(sandbox.Panel.IsOpen, Is.False);
        }

        /// <summary>閉じるボタンで閉じる。待っていなければ、何も頼まない。閉じたあとも、もう一度開ける。</summary>
        [UnityTest]
        public IEnumerator CloseButton_ClosesAndReopens()
        {
            yield return sandbox.OpenAndWait();

            yield return sandbox.Submit(sandbox.CloseButton);

            Assert.That(sandbox.Panel.IsOpen, Is.False);
            Assert.That(AccountSandbox.IsShown(sandbox.Surface), Is.False);
            Assert.That(sandbox.Account.Calls, Is.Empty);
            yield return sandbox.OpenAndWait();
            Assert.That(sandbox.Panel.IsOpen, Is.True);
            Assert.That(sandbox.Focused, Is.SameAs(sandbox.Surface));
        }

        /// <summary>ブラウザーを待っている間に Esc で閉じるか、キャラクターがいなくなると、サインインをやめる。</summary>
        /// <param name="byEscape">Esc で閉じるか。</param>
        [UnityTest]
        public IEnumerator Close_WhileWaiting_CancelsSignIn([Values] bool byEscape)
        {
            sandbox.Account.State = ChatGptSessionState.WaitingForBrowser;
            yield return sandbox.OpenAndWait();

            if (byEscape) yield return sandbox.PressEscape();
            else sandbox.Character.SetActive(false);
            yield return AccountSandbox.WaitFrames();

            Assert.That(sandbox.Panel.IsOpen, Is.False);
            Assert.That(sandbox.Account.Calls, Is.EqualTo(new[] { "cancel" }));
        }

        void AssertBesideTrunk()
        {
            var trunk = sandbox.PanelRectOfTrunk();
            Assert.That(sandbox.Surface.layout.width, Is.EqualTo(320f).Within(0.5f));
            Assert.That(sandbox.Surface.worldBound.xMax, Is.EqualTo(trunk.xMin - Gap).Within(1f));
            Assert.That(sandbox.Surface.worldBound.yMin, Is.EqualTo(trunk.yMin).Within(1f));
        }
    }
}
