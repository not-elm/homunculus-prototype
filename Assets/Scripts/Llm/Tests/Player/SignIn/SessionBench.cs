using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Llm.OpenAI;

namespace Hmcs.Llm.Tests.Player
{
    /// <summary>偽の接続先と一時フォルダーを使う、サインインの持ち主。アプリを起動し直すのと同じことができる。</summary>
    internal sealed class SessionBench : IDisposable
    {
        static readonly TimeSpan SilenceLimit = TimeSpan.FromSeconds(5);

        readonly TemporaryFolder folder = new TemporaryFolder();
        readonly List<Uri> opened = new List<Uri>();
        readonly List<ChatGptSessionState> states = new List<ChatGptSessionState>();
        ChatGptSessionState lastState;

        /// <summary>まだサインインしていない状態で作る。</summary>
        internal SessionBench()
        {
            Browse = Auth.ApproveAsync;
            Session = CreateSession();
        }

        /// <summary>偽の接続先。</summary>
        internal FakeAuth Auth { get; } = new FakeAuth();

        /// <summary>サインインの持ち主。</summary>
        internal ChatGptSession Session { get; private set; }

        /// <summary>利用者の代わりに、ブラウザーですること。</summary>
        internal Func<Uri, Task> Browse { get; set; }

        /// <summary>今の時刻を、本当の時刻からずらす量。</summary>
        internal TimeSpan ClockShift { get; set; }

        /// <summary>ブラウザーから戻ってくるのを待つ上限。次に作る持ち主から効く。</summary>
        internal TimeSpan BrowserLimit { get; set; } = TimeSpan.FromSeconds(30);

        /// <summary>ブラウザーで開いた URL。</summary>
        internal IReadOnlyList<Uri> Opened => opened;

        /// <summary>移り変わった状態。同じ状態が続くときは 1 つにする。</summary>
        internal IReadOnlyList<ChatGptSessionState> States => states;

        /// <summary>記録を置くフォルダー。</summary>
        internal string Folder => folder.Path;

        /// <summary>サインインを、終わるまで行う。</summary>
        /// <param name="asNewAccount">別のアカウントとして始めるか。</param>
        internal UniTask SignInAsync(bool asNewAccount = false)
        {
            return Session.SignInAsync(asNewAccount, CancellationToken.None);
        }

        /// <summary>頼みに付ける鍵をもらう。</summary>
        /// <param name="rejected">接続先に断られた鍵。なければ null。</param>
        internal Task<string> GetTokenAsync(string rejected = null)
        {
            return ((IChatGptAccess)Session).GetTokenAsync(rejected, CancellationToken.None);
        }

        /// <summary>アプリを起動し直したのと同じように、持ち主を作り直して、記録を読む。</summary>
        internal UniTask RestartAsync()
        {
            Session.Dispose();
            Session = CreateSession();
            return Session.RestoreAsync(CancellationToken.None);
        }

        /// <summary>同じフォルダーを使う、もう 1 つのアプリの持ち主を作る。使い終わったら閉じる。</summary>
        internal ChatGptSession CreateSession()
        {
            var session = new ChatGptSession(
                folder.Path, Auth.Addresses, Open, () => DateTimeOffset.UtcNow + ClockShift, BrowserLimit, SilenceLimit);
            lastState = ChatGptSessionState.SignedOut;
            session.Changed += () => Note(session.State);
            return session;
        }

        /// <summary>すべて片付ける。</summary>
        public void Dispose()
        {
            Session.Dispose();
            Auth.Dispose();
            folder.Dispose();
        }

        void Open(Uri address)
        {
            opened.Add(address);
            _ = Browse(address);
        }

        void Note(ChatGptSessionState state)
        {
            if (state != lastState) states.Add(state);
            lastState = state;
        }
    }
}
