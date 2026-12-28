using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;
using Hmcs.Memory;

namespace Hmcs.Remembering
{
    /// <summary>返事のあとの判断で区切られた会話と、起動のときや話しかける前に閉じた会話を、AI にまとめさせて、会話の観察にする。</summary>
    /// <remarks>
    /// どのメンバーもメインスレッドから呼ぶ。
    /// まとめるのに失敗したら、記憶を足す部品が記憶の文を新しく保存するまで、まとめを頼まない。起動し直したときも、また頼む。
    /// 区切りは保存先に残るので、まとめを止めている間に区切られた会話とも混ざらない。
    /// 失敗しても、例外を投げない。開発用のログに、失敗の種類までを出す。
    /// </remarks>
    public sealed class ConversationMemorizer
    {
        readonly MemoryKeeper keeper;
        readonly IMemoryStore store;
        readonly ILanguageModel model;
        readonly CancellationToken lifetime;

        /// <summary>まとめに失敗して、まとめを頼むのを止めているか。</summary>
        bool held;

        bool started;
        bool checking;

        /// <summary>まとめている間に、新しい区切りが足されたか。足されたら、まとめ終えたあとに、もう一度見る。</summary>
        bool checkAgain;

        /// <summary>保存先に頼んで、まだ終わっていない、区切りを足す仕事の数。</summary>
        int adding;

        /// <summary>記憶を足す部品、保存先、AI から作る。どれも閉じない。</summary>
        /// <param name="keeper">記憶を足す部品。まとめる会話のキャラクターと、足した記憶の埋め残しを片付けるのに使う。</param>
        /// <param name="store">記憶と発言と区切りの保存先。</param>
        /// <param name="model">まとめを頼む言語モデル。</param>
        /// <param name="lifetime">取り消されたら、残りの仕事をやめる合図。</param>
        public ConversationMemorizer(MemoryKeeper keeper, IMemoryStore store, ILanguageModel model, CancellationToken lifetime)
        {
            this.keeper = keeper ?? throw new ArgumentNullException(nameof(keeper));
            this.store = store ?? throw new ArgumentNullException(nameof(store));
            this.model = model ?? throw new ArgumentNullException(nameof(model));
            this.lifetime = lifetime;
        }

        /// <summary>区切られないまま残った会話を閉じ、区切りで終わっている会話をまとめ始める。待たずにすぐ返る。1 度だけ呼べる。</summary>
        /// <remarks>
        /// 会話の相手を用意する前に呼ぶ。閉じるための区切りは、呼んだときに保存先へ頼むので、このあとに保存された発言は、閉じた会話に入らない。
        /// </remarks>
        /// <exception cref="InvalidOperationException">もう始めている。</exception>
        public void Start()
        {
            if (started) throw new InvalidOperationException("会話をまとめる部品は、もう始めています。");

            started = true;
            keeper.Saved += Release;
            AddEndsThenCheckAsync(
                () => store.EndOpenConversationAsync(keeper.Persona.Id, lifetime), "区切られないまま残った会話を閉じられなかった").Forget();
        }

        /// <summary>返事のあとの判断の答えを受け取る。区切りがあれば、保存先に足してから、区切りで終わっている会話をまとめる。待たずにすぐ返る。</summary>
        /// <param name="reply">判断した返事。このキャラクターの発言を渡す。</param>
        /// <param name="newConversationStarted">返事より前のいちばん新しい利用者の発言から、新しい会話が始まったか。</param>
        /// <param name="conversationEnded">返事で、会話が終わったか。</param>
        /// <exception cref="ArgumentException">返事がない。または、このキャラクターの返事ではない。</exception>
        public void NoteJudgement(ChatUtterance reply, bool newConversationStarted, bool conversationEnded)
        {
            RequireOwnReply(reply);
            if (!newConversationStarted && !conversationEnded) return;

            AddEndsThenCheckAsync(
                () => store.AddConversationEndsAsync(reply, newConversationStarted, conversationEnded, lifetime),
                "会話の区切りを保存できなかった").Forget();
        }

        /// <summary>キャラクターから話しかける前に、区切られないまま残った会話を閉じる。区切りを保存先に足すところまで待ち、まとめは待たない。</summary>
        /// <remarks>閉じられなくても、例外を投げない。開発用のログに、失敗の種類までを出す。</remarks>
        /// <param name="cancellationToken">待つのをやめる合図。</param>
        /// <exception cref="OperationCanceledException">取り消された。</exception>
        public UniTask CloseOpenConversationAsync(CancellationToken cancellationToken)
        {
            return AddEndsThenCheckAsync(
                    () => store.EndOpenConversationAsync(keeper.Persona.Id, lifetime), "話しかける前の会話を閉じられなかった")
                .AttachExternalCancellation(cancellationToken);
        }

        /// <summary>区切りを足す仕事と、まとめが、すべて終わるまで待つ。</summary>
        internal async UniTask WaitUntilIdleAsync()
        {
            while (checking || adding > 0) await UniTask.Yield();
        }

        void RequireOwnReply(ChatUtterance reply)
        {
            if (reply == null) throw new ArgumentNullException(nameof(reply));
            if (reply.PersonaId != keeper.Persona.Id)
            {
                throw new ArgumentException("このキャラクターの発言ではありません。", nameof(reply));
            }

            if (reply.Speaker != ChatSpeaker.Character)
            {
                throw new ArgumentException("返事には、キャラクターの発言を渡してください。", nameof(reply));
            }
        }

        /// <summary>区切りを足してから、まとめ始める。区切りを足せなくても、もう区切られている会話はまとめる。まとめが終わるのは、待たない。</summary>
        /// <remarks>区切りを足す仕事は、最初の待ちの前に、保存先へ頼む。</remarks>
        /// <param name="addEnds">区切りを足す仕事。</param>
        /// <param name="failure">足せなかったときに、ログに出す文。</param>
        async UniTask AddEndsThenCheckAsync(Func<UniTask> addEnds, string failure)
        {
            adding++;
            try
            {
                await Attempts.TryAsync(addEnds, failure, lifetime);
                RequestCheck();
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                adding--;
            }
        }

        /// <summary>まとめを止めていたら止めるのをやめて、すぐにまとめる。</summary>
        void Release()
        {
            if (!held) return;

            held = false;
            RequestCheck();
        }

        /// <summary>区切りで終わっている会話をまとめる。まとめている最中なら、まとめ終えたあとに、もう一度見る。</summary>
        void RequestCheck()
        {
            if (held || lifetime.IsCancellationRequested) return;

            if (checking)
            {
                checkAgain = true;
                return;
            }

            CheckAsync().Forget();
        }

        async UniTaskVoid CheckAsync()
        {
            checking = true;
            try
            {
                do
                {
                    checkAgain = false;
                    await SummarizeEndedAsync();
                }
                while (checkAgain && !held);
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                checking = false;
            }
        }

        /// <summary>区切りで終わっている会話を、古い順にまとめる。1 つでも失敗したら、そこでやめて、まとめるのを止める。</summary>
        async UniTask SummarizeEndedAsync()
        {
            IReadOnlyList<NumberedUtterance> unsummarized = null;
            var read = await Attempts.TryAsync(
                async () => unsummarized = await store.ReadUnsummarizedUtterancesAsync(keeper.Persona.Id, lifetime),
                "まだ記憶にしていない発言を読めなかった", lifetime);
            if (!read) return;

            foreach (var conversation in EndedConversations.Find(unsummarized))
            {
                if (await TrySummarizeAsync(conversation)) continue;

                held = true;
                return;
            }
        }

        /// <summary>
        /// 会話をまとめて、会話の観察として足し、その重要度と埋め込みを付けるように頼む。
        /// 利用者の発言が 1 つもない会話は、AI に頼まずに、返事がなかった話しかけとしてまとめる。
        /// </summary>
        /// <param name="conversation">まとめる会話の発言。話した順に並べる。</param>
        /// <returns>足せたら true。</returns>
        async UniTask<bool> TrySummarizeAsync(IReadOnlyList<NumberedUtterance> conversation)
        {
            string summary = null;
            var summarized = await Attempts.TryAsync(
                async () => summary = IsUnanswered(conversation) ? DescribeUnanswered(conversation) : await AskSummaryAsync(conversation),
                "会話をまとめられなかった", lifetime);
            if (!summarized) return false;

            var saved = await Attempts.TryAsync(
                async () => await store.AddConversationAsync(ToMemory(conversation, summary), lifetime), "会話の記憶を保存できなかった", lifetime);
            if (!saved) return false;

            keeper.FillPending();
            return true;
        }

        static bool IsUnanswered(IReadOnlyList<NumberedUtterance> conversation)
        {
            return conversation.All(item => item.Utterance.Speaker == ChatSpeaker.Character);
        }

        /// <summary>返事がなかった話しかけの、観察の文を作る。話しかけた文が 2 つ以上あれば、話した順に並べる。</summary>
        /// <param name="conversation">キャラクターの発言だけの会話。</param>
        static string DescribeUnanswered(IReadOnlyList<NumberedUtterance> conversation)
        {
            var speeches = string.Concat(conversation.Select(item => $"「{item.Utterance.Text}」"));
            return $"利用者に{speeches}と話しかけたが、返事はなかった。";
        }

        async UniTask<string> AskSummaryAsync(IReadOnlyList<NumberedUtterance> conversation)
        {
            var utterances = conversation.Select(item => item.Utterance).ToArray();
            var answer = await model.GenerateJsonAsync(
                ConversationSummaryPrompt.CreateRequest(keeper.Persona, utterances), ConversationSummaryPrompt.AnswerFormat, lifetime);
            return ConversationSummaryAnswer.Read(answer);
        }

        /// <summary>まとめの文から、会話の観察を作る。作った時刻は、会話の最後の発言の時刻である。</summary>
        /// <param name="conversation">まとめた会話の発言。</param>
        /// <param name="summary">まとめの文。</param>
        MemoryRecord ToMemory(IReadOnlyList<NumberedUtterance> conversation, string summary)
        {
            var first = conversation[0];
            var last = conversation[conversation.Count - 1];
            return new MemoryRecord(
                keeper.Persona.Id, MemoryKind.Observation, MemorySource.Conversation, summary, last.Utterance.Time,
                new UtteranceRange(first.Seq, last.Seq));
        }
    }
}
