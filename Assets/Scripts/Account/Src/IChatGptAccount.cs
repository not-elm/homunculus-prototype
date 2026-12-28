using Hmcs.Llm.OpenAI;

namespace Hmcs.Account
{
    /// <summary>ChatGPT の画面が読む、つながりの状態と、画面から頼めること。画面は、開いている間、毎フレーム読む。</summary>
    public interface IChatGptAccount
    {
        /// <summary>つながりの状態。</summary>
        ChatGptSessionState State { get; }

        /// <summary>利用者に知らせること。</summary>
        ChatGptNotice Notice { get; }

        /// <summary>使っているアカウントのメールアドレス。分からなければ null。</summary>
        string Email { get; }

        /// <summary>前に使ったアカウントを覚えているか。</summary>
        bool KnowsAccount { get; }

        /// <summary>契約枠の上限で断られたあと、まだ頼みが成功していないか。</summary>
        bool IsUsageLimited { get; }

        /// <summary>契約枠を使うことの説明を、これから見せるべきか。</summary>
        bool IsIntroductionDue { get; }

        /// <summary>ブラウザーを開いて、サインインを始める。</summary>
        /// <param name="asNewAccount">覚えているアカウントで続けずに、別のアカウントとして始めるか。</param>
        void SignIn(bool asNewAccount);

        /// <summary>待っているサインインをやめる。</summary>
        void CancelSignIn();

        /// <summary>サインアウトする。</summary>
        void SignOut();

        /// <summary>契約枠を使うことの説明を、もう見せないようにする。</summary>
        void FinishIntroduction();

        /// <summary>契約枠を使った量を確かめるページを、ブラウザーで開く。</summary>
        void ShowUsage();
    }
}
