using Hmcs.Account.Tests.Player;
using Hmcs.Llm.OpenAI;
using NUnit.Framework;

namespace Hmcs.Account.Tests.Editor
{
    /// <summary>つながりの状態ごとに、了承された案のとおりの文とボタンになることを確かめる。</summary>
    public sealed class ChatGptViewTests
    {
        const string Invitation = "キャラクターは、ChatGPT の契約枠で考えて話します。\nサインインすると、1 日が始まります。";
        const string Connected = "ChatGPT の契約枠を使っています";
        const string Email = "user@example.com";

        FakeAccount account;

        /// <summary>サインインしていない持ち主を用意する。</summary>
        [SetUp]
        public void SetUp()
        {
            account = new FakeAccount();
        }

        /// <summary>サインインしていないときは、誘う文と「ChatGPT で続ける」が出る。前のアカウントを覚えていれば、替えるボタンも出る。</summary>
        /// <param name="knowsAccount">前のアカウントを覚えているか。</param>
        /// <param name="secondary">下のボタンの文。出ないなら空。</param>
        [TestCase(false, "")]
        [TestCase(true, "別のアカウントを使う")]
        public void Of_SignedOut_InvitesToSignIn(bool knowsAccount, string secondary)
        {
            account.KnowsAccount = knowsAccount;

            AssertView(Invitation, null, null, "ChatGPT で続ける", secondary);
        }

        /// <summary>つながらなかった理由ごとに、知らせの文が出る。</summary>
        /// <param name="notice">知らせること。</param>
        /// <param name="expected">知らせの文。</param>
        [TestCase(ChatGptNotice.SignInFailed, "サインインできませんでした。\nもう一度試してください。")]
        [TestCase(ChatGptNotice.NotPermitted, "契約枠を使う許可がありませんでした。\n使うには、ブラウザーのページで許可してください。")]
        [TestCase(ChatGptNotice.DifferentAccount, "前と違うアカウントでした。\n替えるときは、「別のアカウントを使う」を選んでください。")]
        [TestCase(ChatGptNotice.Expired, "サインインが切れました。\nもう一度サインインしてください。")]
        [TestCase(ChatGptNotice.RevocationUnconfirmed,
            "サインアウトしました。ChatGPT の側の解除は、確かめられませんでした。ChatGPT の設定から解除できます。")]
        public void Of_SignedOutWithNotice_ShowsReason(ChatGptNotice notice, string expected)
        {
            account.Notice = notice;

            AssertView(Invitation, null, expected, "ChatGPT で続ける", "");
        }

        /// <summary>ブラウザーを待っている間は、「やめる」だけが出る。</summary>
        [Test]
        public void Of_WaitingForBrowser_OffersCancel()
        {
            account.State = ChatGptSessionState.WaitingForBrowser;
            account.KnowsAccount = true;

            AssertView("ブラウザーで、\nサインインを続けてください。", null, null, "やめる", "");
        }

        /// <summary>初めてサインインした直後は、契約枠を使うことの説明が出る。</summary>
        [Test]
        public void Of_FirstSignIn_ExplainsUsage()
        {
            account.State = ChatGptSessionState.SignedIn;
            account.Email = Email;
            account.IsIntroductionDue = true;

            AssertView(
                Connected,
                "返事や計画など、AI への頼みに契約枠を使います。上限は、ほかのアプリと合わせて数えられます。使った量は、ChatGPT の設定で確かめられます。",
                null,
                "わかった",
                "利用状況を見る");
        }

        /// <summary>サインインしているときは、アカウントと、上限になっていればその知らせが出る。</summary>
        /// <param name="isLimited">上限になっているか。</param>
        /// <param name="notice">知らせの文。</param>
        [TestCase(false, null)]
        [TestCase(true, "契約枠の上限になりました。\n間を空けて、自動で頼み直します。")]
        public void Of_SignedIn_ShowsAccount(bool isLimited, string notice)
        {
            account.State = ChatGptSessionState.SignedIn;
            account.Email = Email;
            account.IsUsageLimited = isLimited;

            AssertView(Connected, Email, notice, "利用状況を見る", "サインアウト");
        }

        /// <summary>サインアウトしている間は、ボタンを押せず、途中であることが分かる。</summary>
        [Test]
        public void Of_SigningOut_IsBusy()
        {
            account.State = ChatGptSessionState.SigningOut;
            account.Email = Email;

            AssertView(Connected, Email, null, "利用状況を見る", "サインアウトしています…");
            Assert.That(ChatGptView.Of(account).IsBusy, Is.True);
        }

        void AssertView(string text, string detail, string notice, string primary, string secondary)
        {
            var view = ChatGptView.Of(account);

            Assert.That(view.Text, Is.EqualTo(text));
            Assert.That(view.Detail, Is.EqualTo(detail));
            Assert.That(view.Notice, Is.EqualTo(notice));
            Assert.That(view.LabelOf(view.Primary), Is.EqualTo(primary));
            Assert.That(view.LabelOf(view.Secondary), Is.EqualTo(secondary));
        }
    }
}
