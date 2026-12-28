using System;
using Hmcs.Llm.OpenAI;

namespace Hmcs.Account
{
    /// <summary>ChatGPT の画面に出す文とボタン。つながりの状態から決まる。</summary>
    internal readonly struct ChatGptView : IEquatable<ChatGptView>
    {
        const string InvitationText = "キャラクターは、ChatGPT の契約枠で考えて話します。\nサインインすると、1 日が始まります。";
        const string WaitingText = "ブラウザーで、\nサインインを続けてください。";
        const string ConnectedText = "ChatGPT の契約枠を使っています";
        const string IntroductionText =
            "返事や計画など、AI への頼みに契約枠を使います。上限は、ほかのアプリと合わせて数えられます。使った量は、ChatGPT の設定で確かめられます。";
        const string UsageLimitText = "契約枠の上限になりました。\n間を空けて、自動で頼み直します。";

        ChatGptView(
            string text, string detail, string notice, ChatGptCommand primary, ChatGptCommand secondary, bool isBusy = false)
        {
            Text = text;
            Detail = detail;
            Notice = notice;
            Primary = primary;
            Secondary = secondary;
            IsBusy = isBusy;
        }

        /// <summary>はじめに出す文。</summary>
        internal string Text { get; }

        /// <summary>その下に、弱い色で出す文。なければ null。</summary>
        internal string Detail { get; }

        /// <summary>知らせの文。なければ null。</summary>
        internal string Notice { get; }

        /// <summary>面のあるボタンですること。</summary>
        internal ChatGptCommand Primary { get; }

        /// <summary>その下の、文字だけのボタンですること。</summary>
        internal ChatGptCommand Secondary { get; }

        /// <summary>終わるのを待っていて、ボタンを押せないか。</summary>
        internal bool IsBusy { get; }

        /// <summary>つながりの状態から決める。</summary>
        /// <param name="account">状態の持ち主。</param>
        internal static ChatGptView Of(IChatGptAccount account)
        {
            var limit = account.IsUsageLimited ? UsageLimitText : null;
            return account.State switch
            {
                ChatGptSessionState.WaitingForBrowser =>
                    new ChatGptView(WaitingText, null, null, ChatGptCommand.Cancel, ChatGptCommand.None),
                ChatGptSessionState.SignedIn when account.IsIntroductionDue => new ChatGptView(
                    ConnectedText, IntroductionText, limit, ChatGptCommand.FinishIntroduction, ChatGptCommand.ShowUsage),
                ChatGptSessionState.SignedIn => new ChatGptView(
                    ConnectedText, account.Email, limit, ChatGptCommand.ShowUsage, ChatGptCommand.SignOut),
                ChatGptSessionState.SigningOut => new ChatGptView(
                    ConnectedText, account.Email, null, ChatGptCommand.ShowUsage, ChatGptCommand.SignOut, true),
                _ => new ChatGptView(
                    InvitationText,
                    null,
                    TextOf(account.Notice),
                    ChatGptCommand.Continue,
                    account.KnowsAccount ? ChatGptCommand.UseOtherAccount : ChatGptCommand.None)
            };
        }

        /// <summary>同じ文とボタンかを返す。</summary>
        /// <param name="other">比べる相手。</param>
        public bool Equals(ChatGptView other)
        {
            return Text == other.Text
                && Detail == other.Detail
                && Notice == other.Notice
                && Primary == other.Primary
                && Secondary == other.Secondary
                && IsBusy == other.IsBusy;
        }

        /// <summary>ボタンの文を決める。</summary>
        /// <param name="command">ボタンですること。</param>
        internal string LabelOf(ChatGptCommand command)
        {
            return command switch
            {
                ChatGptCommand.Continue => "ChatGPT で続ける",
                ChatGptCommand.UseOtherAccount => "別のアカウントを使う",
                ChatGptCommand.Cancel => "やめる",
                ChatGptCommand.FinishIntroduction => "わかった",
                ChatGptCommand.ShowUsage => "利用状況を見る",
                ChatGptCommand.SignOut => IsBusy ? "サインアウトしています…" : "サインアウト",
                _ => ""
            };
        }

        static string TextOf(ChatGptNotice notice)
        {
            return notice switch
            {
                ChatGptNotice.SignInFailed => "サインインできませんでした。\nもう一度試してください。",
                ChatGptNotice.NotPermitted => "契約枠を使う許可がありませんでした。\n使うには、ブラウザーのページで許可してください。",
                ChatGptNotice.DifferentAccount => "前と違うアカウントでした。\n替えるときは、「別のアカウントを使う」を選んでください。",
                ChatGptNotice.Expired => "サインインが切れました。\nもう一度サインインしてください。",
                ChatGptNotice.RevocationUnconfirmed =>
                    "サインアウトしました。ChatGPT の側の解除は、確かめられませんでした。ChatGPT の設定から解除できます。",
                _ => null
            };
        }
    }
}
