using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Memory;
using Hmcs.Memory.Sqlite;
using Hmcs.Memory.Tests.Editor;
using SQLite;

namespace Hmcs.Conversation.Tests.Editor
{
    /// <summary>テスト 1 つぶんの、データベース、偽の AI、偽の取り出し、手で進める時計、ペルソナ、会話の部品。</summary>
    internal sealed class ConversationSandbox : IUniTaskAsyncDisposable
    {
        const int EveryUtterance = 1000;

        readonly TemporaryFolder folder = new TemporaryFolder();

        MemoryDatabase database;

        ConversationSandbox()
        {
        }

        /// <summary>偽の AI。</summary>
        internal FakeChatModel Model { get; } = new FakeChatModel();

        /// <summary>会話の部品に渡す、偽の取り出し。</summary>
        internal FakeReplyRecall Recall { get; } = new FakeReplyRecall();

        /// <summary>時計が返す時刻。テストが書き換える。</summary>
        internal DateTime Now { get; set; } = DailyPlanSamples.At(13, 10, 20);

        /// <summary>試す相手。</summary>
        internal Conversationalist Talker { get; private set; }

        /// <summary>判断を答える、偽の AI。</summary>
        internal FakeJudgeModel JudgeModel { get; } = new FakeJudgeModel();

        /// <summary>試す相手。<see cref="JudgeModel"/> に頼み、時計は <see cref="Now"/> である。</summary>
        internal ReplyJudge Judge { get; private set; }

        /// <summary>何も指定しないときに、話しかけるペルソナ。</summary>
        internal Persona Persona { get; } = PersonaSamples.Create();

        /// <summary>何も指定しないときに、届いた返事の部分をためる所。</summary>
        internal List<string> Received { get; } = new List<string>();

        /// <summary>発言の保存先。開き直すたびに変わる。</summary>
        internal IChatHistoryStore ChatHistory => database.ChatHistory;

        string DatabasePath => folder.File("memory.db");

        /// <summary>空のデータベースを開いて作る。</summary>
        internal static async UniTask<ConversationSandbox> CreateAsync()
        {
            var sandbox = new ConversationSandbox();
            await sandbox.OpenAsync();
            return sandbox;
        }

        /// <summary>キャラクターに話しかける。渡さなかったものは、用意してあるものを使う。</summary>
        /// <param name="text">利用者の発言の文。</param>
        /// <param name="plan">今日の計画。なければ null。</param>
        /// <param name="persona">話しかけるペルソナ。</param>
        /// <param name="onText">返事の届いた部分を受け取る処理。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        internal UniTask<ChatUtterance> SayAsync(
            string text,
            DailyPlan plan = null,
            Persona persona = null,
            Action<string> onText = null,
            CancellationToken cancellationToken = default)
        {
            return Talker.ReplyAsync(persona ?? Persona, text, plan, onText ?? Received.Add, cancellationToken);
        }

        /// <summary>返事のあとの判断をしてもらう。渡さなかったものは、用意してあるものを使う。</summary>
        /// <param name="plan">今日の計画。null なら、計画のことは聞かない。</param>
        /// <param name="reply">判断する返事。</param>
        /// <param name="persona">会話をしているペルソナ。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        internal UniTask<ReplyJudgement> JudgeAsync(
            DailyPlan plan, ChatUtterance reply, Persona persona = null, CancellationToken cancellationToken = default)
        {
            return Judge.JudgeAsync(persona ?? Persona, plan, reply, cancellationToken);
        }

        /// <summary>保存されている発言を、足した順にすべて読む。</summary>
        /// <param name="persona">発言を読むペルソナ。渡さなければ、用意してあるペルソナにする。</param>
        internal UniTask<IReadOnlyList<ChatUtterance>> HistoryAsync(Persona persona = null)
        {
            return database.ChatHistory.ReadLatestAsync((persona ?? Persona).Id, EveryUtterance, CancellationToken.None);
        }

        /// <summary>保存されている発言の文を、足した順にすべて読む。</summary>
        /// <param name="persona">発言を読むペルソナ。渡さなければ、用意してあるペルソナにする。</param>
        internal async UniTask<string[]> HistoryTextsAsync(Persona persona = null)
        {
            return (await HistoryAsync(persona)).Select(utterance => utterance.Text).ToArray();
        }

        /// <summary>会話の部品を通さずに、発言を保存する。</summary>
        /// <param name="utterance">保存する発言。</param>
        internal UniTask AppendAsync(ChatUtterance utterance)
        {
            return database.ChatHistory.AppendAsync(utterance, CancellationToken.None);
        }

        /// <summary>待っている続きが進めるだけ進むように、数フレーム待ち、保存先の仕事が終わるのも待つ。</summary>
        internal async UniTask SettleAsync()
        {
            for (var frame = 0; frame < 5; frame++) await UniTask.Yield();

            await HistoryAsync();
        }

        /// <summary>アプリを閉じて開き直したときと同じ状態にする。</summary>
        internal async UniTask ReopenAsync()
        {
            await database.DisposeAsync();
            await OpenAsync();
        }

        /// <summary>ほかのツールと同じように、別の接続から、表の値の決まりを外して SQL を実行する。</summary>
        /// <param name="sql">実行する SQL。値を入れる所は「?」にする。</param>
        /// <param name="arguments">「?」に入れる値。</param>
        internal UniTask ExecuteAsync(string sql, params object[] arguments)
        {
            return UniTask.RunOnThreadPool(() =>
            {
                using var connection = new SQLiteConnection(DatabasePath);
                connection.Execute("PRAGMA ignore_check_constraints = ON");
                connection.Execute(sql, arguments);
            });
        }

        /// <summary>データベースを閉じて、ファイルを消す。</summary>
        public async UniTask DisposeAsync()
        {
            await database.DisposeAsync();
            folder.Dispose();
        }

        async UniTask OpenAsync()
        {
            database = await MemoryDatabase.OpenAsync(DatabasePath, CancellationToken.None);
            Talker = new Conversationalist(Model, database.ChatHistory, () => Now, Recall);
            Judge = new ReplyJudge(JudgeModel, database.ChatHistory, () => Now);
        }
    }
}
