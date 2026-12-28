using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Conversation;
using Hmcs.Conversation.Tests.Editor;
using Hmcs.Memory;
using Hmcs.Memory.Tests.Editor;
using Hmcs.Remembering.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.App.Tests.Editor
{
    /// <summary>会話の相手が、キャラクターから話しかけ、返事を待つ話しかけを覚えて、忘れることを確かめる。会話をまとめる部品と保存先は、本物である。</summary>
    public sealed class TalkPartnerSpeechTests
    {
        const string Speech = "星座の本、半分まで読めたよ。";

        readonly List<string> received = new List<string>();
        FakeChatModel model;
        MemorySandbox sandbox;
        TalkPartner partner;

        /// <summary>テストごとに、9 時の、会話の相手と、会話をまとめる部品を用意する。</summary>
        [SetUp]
        public async Task SetUp()
        {
            received.Clear();
            model = new FakeChatModel();
            sandbox = await MemorySandbox.CreateAsync();
            sandbox.Now = At(16, 9);
            await sandbox.StartMemorizerAsync();
            partner = new TalkPartner(() => sandbox.Now);
        }

        /// <summary>片付ける。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await sandbox.DisposeAsync();
        }

        /// <summary>話しかけた文が、キャラクターの発言として残り、返事を待つ話しかけになる。</summary>
        [Test]
        public async Task SpeakAsync_KeepsSpeechWaitingForAnswer()
        {
            Use();

            var speech = await SpeakAsync(Speech);

            Assert.That((speech.Speaker, speech.Text, speech.Time), Is.EqualTo((ChatSpeaker.Character, Speech, At(16, 9))));
            Assert.That(await HistoryAsync(), Is.EqualTo(new[] { Speech }));
            Assert.That(partner.UnansweredSpeech, Is.EqualTo(Speech));
        }

        /// <summary>話しかける前に、前の会話が区切られて、記憶になる。話しかけた文は、次の会話の最初の発言になる。</summary>
        [Test]
        public async Task SpeakAsync_ClosesPreviousConversationFirst()
        {
            Use();
            sandbox.Model.ReplySummary("星の話をした。");
            await sandbox.TalkAsync(("星が好き", At(16, 7, 50)), ("いいね", At(16, 7, 55)));

            await SpeakAsync(Speech);
            await sandbox.SettleAsync();

            Assert.That((await sandbox.ReadMemoriesAsync()).Single().Text, Is.EqualTo("星の話をした。"));
            Assert.That(await sandbox.ReadUnsummarizedTextsAsync(), Is.EqualTo(new[] { Speech }));
        }

        /// <summary>番が来たときに、もう話しかけられなければ、前の会話を区切らず、何も残さない。</summary>
        [Test]
        public async Task SpeakAsync_NoLongerAllowed_LeavesNothing()
        {
            Use();
            await sandbox.TalkAsync(("星が好き", At(16, 7, 50)), ("いいね", At(16, 7, 55)));

            var speech = await partner.SpeakAsync(Speech, _ => UniTask.FromResult(false), CancellationToken.None);
            await sandbox.SettleAsync();

            Assert.That(speech, Is.Null);
            Assert.That(partner.UnansweredSpeech, Is.Null);
            Assert.That(await sandbox.ReadUnsummarizedTextsAsync(), Is.EqualTo(new[] { "星が好き", "いいね" }));
        }

        /// <summary>会話の相手を用意する前と、取り下げたあとは、話しかけない。</summary>
        /// <param name="withdrawn">取り下げたあとか。</param>
        [TestCase(true)]
        [TestCase(false)]
        public async Task SpeakAsync_WithoutPartner_DoesNothing(bool withdrawn)
        {
            if (withdrawn)
            {
                Use();
                partner.Withdraw();
            }

            Assert.That(await SpeakAsync(Speech), Is.Null);
            Assert.That(await HistoryAsync(), Is.Empty);
        }

        /// <summary>保存先に書けなければ、その失敗で終わり、返事を待つ話しかけにならない。</summary>
        [Test]
        public async Task SpeakAsync_CannotSave_FailsWithoutWaitingSpeech()
        {
            Use();
            await sandbox.ExecuteAsync(
                "CREATE TRIGGER refuse BEFORE INSERT ON chat_utterances BEGIN SELECT RAISE(ABORT, 'refused'); END");

            await AsyncAssert.ThrowsAsync<IOException>(async () => await SpeakAsync(Speech));

            Assert.That(partner.UnansweredSpeech, Is.Null);
        }

        /// <summary>利用者が発言を送ったら、返事を待たずに忘れる。</summary>
        [Test]
        public async Task UnansweredSpeech_UserSpeaks_IsForgotten()
        {
            Use();
            await SpeakAsync(Speech);
            model.Reply("うん。");

            var reply = SayAsync("おもしろかった？");
            Assert.That(partner.UnansweredSpeech, Is.Null);
            await reply;

            Assert.That(await HistoryAsync(), Is.EqualTo(new[] { Speech, "おもしろかった？", "うん。" }));
        }

        /// <summary>話しかけた文を残している間に、利用者が発言を送ったら、もう返事をしたことになる。</summary>
        [Test]
        public async Task UnansweredSpeech_UserSpeaksWhileSpeaking_IsNotKept()
        {
            Use();
            model.Reply("うん。");
            var reply = UniTask.CompletedTask;

            await partner.SpeakAsync(Speech, SayMeanwhileAsync, CancellationToken.None);
            await reply;

            Assert.That(partner.UnansweredSpeech, Is.Null);
            Assert.That(await HistoryAsync(), Is.EqualTo(new[] { Speech, "おはよう", "うん。" }));

            UniTask<bool> SayMeanwhileAsync(CancellationToken cancellationToken)
            {
                reply = SayAsync("おはよう");
                return UniTask.FromResult(true);
            }
        }

        /// <summary>次に話しかけたら、新しい文に替わる。</summary>
        [Test]
        public async Task UnansweredSpeech_SpeaksAgain_IsReplaced()
        {
            Use();
            await SpeakAsync(Speech);
            sandbox.Now = At(16, 11);

            await SpeakAsync("お茶をいれたよ。");

            Assert.That(partner.UnansweredSpeech, Is.EqualTo("お茶をいれたよ。"));
        }

        /// <summary>話しかけてから 4 時間たったら、忘れる。</summary>
        [Test]
        public async Task UnansweredSpeech_AfterFourHours_IsForgotten()
        {
            Use();
            await SpeakAsync(Speech);

            sandbox.Now = At(16, 12, 59);
            Assert.That(partner.UnansweredSpeech, Is.EqualTo(Speech));
            sandbox.Now = At(16, 13);
            Assert.That(partner.UnansweredSpeech, Is.Null);
        }

        /// <summary>サインアウトで取り下げたら忘れ、もう一度用意しても、戻らない。</summary>
        [Test]
        public async Task UnansweredSpeech_Withdrawn_IsForgotten()
        {
            Use();
            await SpeakAsync(Speech);

            partner.Withdraw();
            Assert.That(partner.UnansweredSpeech, Is.Null);
            Use();
            Assert.That(partner.UnansweredSpeech, Is.Null);
        }

        void Use()
        {
            var judgeModel = new FakeJudgeModel();
            judgeModel.ReplyBoundaries(false, false);
            var talker = new Conversationalist(model, sandbox.ChatHistory, () => sandbox.Now, new FakeReplyRecall());
            partner.Use(talker, sandbox.Persona);
            partner.JudgeWith(
                new ReplyJudge(judgeModel, sandbox.ChatHistory, () => sandbox.Now), new PlanKeeper(() => sandbox.Now),
                sandbox.Memorizer, CancellationToken.None);
        }

        UniTask<ChatUtterance> SpeakAsync(string text)
        {
            return partner.SpeakAsync(text, _ => UniTask.FromResult(true), CancellationToken.None);
        }

        UniTask SayAsync(string text)
        {
            return partner.ReplyAsync(text, received.Add, CancellationToken.None).Preserve();
        }

        async UniTask<string[]> HistoryAsync()
        {
            var utterances = await sandbox.ChatHistory.ReadLatestAsync(sandbox.Persona.Id, 20, CancellationToken.None);
            return utterances.Select(utterance => utterance.Text).ToArray();
        }
    }
}
