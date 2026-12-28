using System.Collections.Generic;
using Hmcs.Llm.OpenAI;

namespace Hmcs.Account.Tests.Player
{
    /// <summary>状態を自由に決められる、つながりの持ち主の代わり。頼まれたことを、順に覚える。</summary>
    internal sealed class FakeAccount : IChatGptAccount
    {
        /// <inheritdoc />
        public ChatGptSessionState State { get; set; }

        /// <inheritdoc />
        public ChatGptNotice Notice { get; set; }

        /// <inheritdoc />
        public string Email { get; set; }

        /// <inheritdoc />
        public bool KnowsAccount { get; set; }

        /// <inheritdoc />
        public bool IsUsageLimited { get; set; }

        /// <inheritdoc />
        public bool IsIntroductionDue { get; set; }

        /// <summary>画面から頼まれたこと。頼まれた順に並ぶ。</summary>
        internal List<string> Calls { get; } = new List<string>();

        /// <inheritdoc />
        public void SignIn(bool asNewAccount)
        {
            Calls.Add(asNewAccount ? "sign in as new" : "sign in");
        }

        /// <inheritdoc />
        public void CancelSignIn()
        {
            Calls.Add("cancel");
        }

        /// <inheritdoc />
        public void SignOut()
        {
            Calls.Add("sign out");
        }

        /// <inheritdoc />
        public void FinishIntroduction()
        {
            Calls.Add("finish introduction");
        }

        /// <inheritdoc />
        public void ShowUsage()
        {
            Calls.Add("show usage");
        }
    }
}
