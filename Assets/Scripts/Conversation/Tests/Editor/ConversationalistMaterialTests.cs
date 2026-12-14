using System;
using System.Linq;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.ChatSamples;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Conversation.Tests.Editor
{
    /// <summary>返事の材料が、AI への頼みに入っていることを確かめる。</summary>
    public sealed class ConversationalistMaterialTests
    {
        ConversationSandbox sandbox;

        /// <summary>テストごとに、空のデータベースを用意する。</summary>
        [SetUp]
        public async Task SetUp()
        {
            sandbox = await ConversationSandbox.CreateAsync();
        }

        /// <summary>データベースを片付ける。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await sandbox.DisposeAsync();
        }

        /// <summary>ペルソナの 8 つの項目と、今の日付、曜日、時刻が入る。</summary>
        [Test]
        public async Task ReplyAsync_Morning_SendsPersonaAndNow()
        {
            var instructions = await SayForInstructionsAsync(At(13, 10, 20));

            AssertContainsAll(instructions, "ミナ", "20", "女性", "わたし", "物静か", "星に興味がある", "8時に起きて23時に寝る", "星座を覚える");
            AssertContainsAll(instructions, "# 今\n2026年12月13日（日曜日） 10:20");
        }

        /// <summary>夜中でも、今の日付は、午前 4 時で区切らない暦の日付で入る。</summary>
        [Test]
        public async Task ReplyAsync_AfterMidnight_SendsCalendarDate()
        {
            AssertContainsAll(await SayForInstructionsAsync(At(14, 1, 30)), "# 今\n2026年12月14日（月曜日） 01:30");
        }

        /// <summary>その人物として、一人称と特徴に合う話し方で答えるよう頼む。</summary>
        [Test]
        public async Task ReplyAsync_Instructions_TellToSpeakAsPersona()
        {
            AssertContainsAll(await SayForInstructionsAsync(At(13, 10, 20)), "渡された人物として", "一人称と特徴に合う話し方");
        }

        /// <summary>これまでのやり取りが、古い順に、話し手が分かるように入り、最後が今の発言になる。</summary>
        [Test]
        public async Task ReplyAsync_ContinuedTalk_SendsHistoryInOrderWithSpeakers()
        {
            sandbox.Model.Reply("おはよう。よく眠れた？");
            sandbox.Model.Reply("よかった。");
            await sandbox.SayAsync("おはよう");

            await sandbox.SayAsync("うん、ぐっすり");

            Assert.That(sandbox.Model.Calls[0].Messages, Is.EqualTo(new[] { (ChatRole.User, "おはよう") }));
            Assert.That(sandbox.Model.Calls[1].Messages, Is.EqualTo(new[]
            {
                (ChatRole.User, "おはよう"), (ChatRole.Assistant, "おはよう。よく眠れた？"), (ChatRole.User, "うん、ぐっすり")
            }));
        }

        /// <summary>ほかのキャラクターとのやり取りは入らない。</summary>
        [Test]
        public async Task ReplyAsync_OtherPersonaHasHistory_IsNotSent()
        {
            var other = PersonaSamples.Create();
            await sandbox.AppendAsync(User(other.Id, "Aへの発言", At(13, 9)));
            await sandbox.AppendAsync(Character(other.Id, "Aの返事", At(13, 9)));
            sandbox.Model.Reply("はじめまして。");

            await sandbox.SayAsync("こんにちは");

            var call = sandbox.Model.Calls.Single();
            Assert.That(call.Messages, Is.EqualTo(new[] { (ChatRole.User, "こんにちは") }));
            Assert.That(call.Instructions, Does.Not.Contain("Aへの発言").And.Not.Contain("Aの返事"));
        }

        /// <summary>発言が 40 個を超えていたら、今の発言を含めて、新しいほうから 40 個だけが古い順に入る。保存は減らない。</summary>
        [Test]
        public async Task ReplyAsync_MoreThanFortyUtterances_SendsLatestForty()
        {
            for (var number = 1; number <= 50; number++) await AppendNumberedAsync(number);
            sandbox.Model.Reply("51 番目への返事");

            await sandbox.SayAsync("51 番目");

            var messages = sandbox.Model.Calls.Single().Messages;
            var expected = Enumerable.Range(12, 39).Select(number => number.ToString()).Append("51 番目");
            Assert.That(messages.Select(message => message.Text), Is.EqualTo(expected));
            Assert.That(messages[0].Role, Is.EqualTo(ChatRole.Assistant));
            Assert.That(messages[1].Role, Is.EqualTo(ChatRole.User));
            Assert.That((await sandbox.HistoryAsync()).Count, Is.EqualTo(52));
        }

        /// <summary>何日か空いたあとは、前の発言の日付と時刻が入る。</summary>
        [Test]
        public async Task ReplyAsync_AfterSeveralDays_SendsPreviousUtteranceTime()
        {
            await sandbox.AppendAsync(User(sandbox.Persona.Id, "おやすみ", At(10, 22, 9)));
            await sandbox.AppendAsync(Character(sandbox.Persona.Id, "おやすみ。", At(10, 22, 10)));

            AssertContainsAll(await SayForInstructionsAsync(At(13, 10, 20)), "# 前の発言\n2026年12月10日（木曜日） 22:10");
        }

        /// <summary>やり取りがなければ、初めての会話であることが入る。</summary>
        [Test]
        public async Task ReplyAsync_FirstTalk_SaysItIsFirst()
        {
            AssertContainsAll(await SayForInstructionsAsync(At(13, 10, 20)), "# 前の発言\nなし。これが初めての会話である。");
        }

        /// <summary>計画を渡すと、その日付、すべての予定と時刻、そのとおりに過ごしたとは限らないという説明が入る。</summary>
        [Test]
        public async Task ReplyAsync_WithPlan_SendsEveryEntry()
        {
            var plan = Create(sandbox.Persona.Id, (At(13, 9), "本を読む"), (At(13, 12), "昼食を作る"), (At(14, 1), "眠る"));

            var instructions = await SayForInstructionsAsync(At(13, 10, 20), plan);

            AssertContainsAll(
                instructions,
                "# 今日の計画\n2026年12月13日（日曜日）の予定。このとおりに過ごしたとは限らない。",
                "- 09:00 本を読む",
                "- 12:00 昼食を作る",
                "- 次の日の 01:00 眠る");
        }

        /// <summary>計画を渡さなければ、計画がないことが入る。</summary>
        [Test]
        public async Task ReplyAsync_WithoutPlan_SaysThereIsNoPlan()
        {
            AssertContainsAll(await SayForInstructionsAsync(At(13, 10, 20)), "# 今日の計画\nなし");
        }

        async UniTask<string> SayForInstructionsAsync(DateTime now, DailyPlan plan = null)
        {
            sandbox.Now = now;
            sandbox.Model.Reply("うん。");
            await sandbox.SayAsync("ねえ", plan);
            return sandbox.Model.Calls.Single().Instructions;
        }

        /// <summary>番号を文にした発言を保存する。奇数は利用者、偶数はキャラクターの発言にする。</summary>
        /// <param name="number">発言の番号。</param>
        UniTask AppendNumberedAsync(int number)
        {
            var speaker = number % 2 == 1 ? ChatSpeaker.User : ChatSpeaker.Character;
            return sandbox.AppendAsync(new ChatUtterance(sandbox.Persona.Id, speaker, number.ToString(), At(13, 9)));
        }

        static void AssertContainsAll(string text, params string[] expected)
        {
            foreach (var part in expected) Assert.That(text, Does.Contain(part));
        }
    }
}
