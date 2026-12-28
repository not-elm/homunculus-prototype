using System.Linq;
using System.Threading.Tasks;
using Hmcs.Memory;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.ChatSamples;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Conversation.Tests.Editor
{
    /// <summary>返事のあとの判断の材料が、AI への頼みに入っていることを確かめる。</summary>
    public sealed class ReplyJudgeMaterialTests
    {
        ConversationSandbox sandbox;

        /// <summary>テストごとに、空のデータベースを用意し、変える必要はないと答えるようにする。</summary>
        [SetUp]
        public async Task SetUp()
        {
            sandbox = await ConversationSandbox.CreateAsync();
            sandbox.JudgeModel.Reply(false, "");
        }

        /// <summary>データベースを片付ける。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await sandbox.DisposeAsync();
        }

        /// <summary>ペルソナの 8 つの項目と、今の日付、曜日、時刻が入る。</summary>
        [Test]
        public async Task JudgeAsync_SendsPersonaAndNow()
        {
            var material = await JudgeThreeExchangesAsync();

            AssertContainsAll(material, "ミナ", "年齢: 20", "女性", "わたし", "物静か", "星に興味がある", "8時に起きて23時に寝る", "星座を覚える");
            AssertContainsAll(material, "# 人物\n", "# 今\n2026年12月13日（日曜日） 13:20");
        }

        /// <summary>今の時刻を含む予定と、それより後の予定が入る。もう終わった予定は入らない。</summary>
        [Test]
        public async Task JudgeAsync_SendsCurrentAndLaterEntriesOnly()
        {
            var material = await JudgeThreeExchangesAsync();

            AssertContainsAll(material, "# 今日のこれからの計画\n2026年12月13日（日曜日）の計画。\n- 12:00 昼食を作る\n- 15:00 散歩する\n- 次の日の 01:00 眠る");
            Assert.That(material, Does.Not.Contain("09:00").And.Not.Contain("本を読む"));
        }

        /// <summary>今の時刻が、最初の予定より前なら、すべての予定が入る。</summary>
        [Test]
        public async Task JudgeAsync_BeforeFirstEntry_SendsEveryEntry()
        {
            sandbox.Now = At(13, 8, 30);
            var reply = Character(sandbox.Persona.Id, "おはよう。", At(13, 8, 30));
            await sandbox.AppendAsync(reply);

            await sandbox.JudgeAsync(Plan(), reply);

            AssertContainsAll(sandbox.JudgeModel.Material, "- 09:00 本を読む\n- 12:00 昼食を作る\n- 15:00 散歩する");
        }

        /// <summary>日付が変わったあとの夜中は、「次の日」がどの日かを読めるように、前の日の計画であることが入る。</summary>
        [Test]
        public async Task JudgeAsync_AfterMidnight_TellsPlanDate()
        {
            sandbox.Now = At(14, 0, 30);
            var reply = Character(sandbox.Persona.Id, "まだ起きてるよ。", At(14, 0, 30));
            await sandbox.AppendAsync(reply);

            await sandbox.JudgeAsync(Plan(), reply);

            AssertContainsAll(
                sandbox.JudgeModel.Material,
                "# 今\n2026年12月14日（月曜日） 00:30",
                "# 今日のこれからの計画\n2026年12月13日（日曜日）の計画。\n- 15:00 散歩する\n- 次の日の 01:00 眠る");
        }

        /// <summary>発言が、古い順に、日付と時刻と話し手が分かるように入る。</summary>
        [Test]
        public async Task JudgeAsync_SendsUtterancesInOrderWithDateTimeAndSpeaker()
        {
            var material = await JudgeThreeExchangesAsync();

            AssertContainsAll(material, ThreeExchangesLines);
        }

        /// <summary>いちばん新しい 1 往復を見ること、計画に入っていることと明日より先のことは理由にしないことを頼む。</summary>
        [Test]
        public async Task JudgeAsync_Instructions_TellWhatCountsAsReason()
        {
            var material = await JudgeThreeExchangesAsync();

            AssertContainsAll(
                material,
                "渡された人物として",
                "いちばん新しい利用者の発言と、それへの私の返事",
                "もう入っていることなら、変える必要はない",
                "明日より先のことは、今日の計画を変える理由にしない",
                "HH:mm");
        }

        /// <summary>計画を渡しても渡さなくても、新しい会話が始まったかと、会話が終わったかの見方を頼む。</summary>
        /// <param name="withPlan">計画を渡すか。</param>
        [TestCase(true)]
        [TestCase(false)]
        public async Task JudgeAsync_Instructions_TellWhatCountsAsBoundary(bool withPlan)
        {
            var material = await JudgeThreeExchangesAsync(withPlan);

            AssertContainsAll(
                material,
                "new_conversation",
                "新しい会話が始まった",
                "間があいて",
                "前に発言がなければ",
                "conversation_ended",
                "会話が終わった",
                "別れのあいさつ");
        }

        /// <summary>計画を渡しても渡さなくても、話しかけへの返事を、新しい会話にしないように頼む。</summary>
        /// <param name="withPlan">計画を渡すか。</param>
        [TestCase(true)]
        [TestCase(false)]
        public async Task JudgeAsync_Instructions_KeepAnswerToSpeechInSameConversation(bool withPlan)
        {
            var material = await JudgeThreeExchangesAsync(withPlan);

            AssertContainsAll(material, "私から話しかけた発言に答えているなら、間があいていても、新しい会話ではない");
        }

        /// <summary>計画を渡したら、答えの形は、区切りの 2 つと、<c>replan</c> と <c>reason</c> を求める。</summary>
        [Test]
        public async Task JudgeAsync_WithPlan_AsksForBoundariesAndReplan()
        {
            await JudgeThreeExchangesAsync();

            var format = sandbox.JudgeModel.Calls.Single().Format;
            Assert.That(format.Name, Is.EqualTo("reply_judgement"));
            AssertContainsAll(
                format.Schema, "\"new_conversation\"", "\"conversation_ended\"", "\"replan\"", "\"boolean\"", "\"reason\"");
        }

        /// <summary>計画を渡さなければ、人物、今、会話だけが入り、計画を変える必要が出たかは聞かない。</summary>
        [Test]
        public async Task JudgeAsync_WithoutPlan_SendsNoPlanAndAsksOnlyBoundaries()
        {
            var material = await JudgeThreeExchangesAsync(withPlan: false);

            AssertContainsAll(material, "# 人物\n", "ミナ", "# 今\n2026年12月13日（日曜日） 13:20");
            AssertContainsAll(material, ThreeExchangesLines);
            Assert.That(material, Does.Not.Contain("計画").And.Not.Contain("replan").And.Not.Contain("reason"));

            var format = sandbox.JudgeModel.Calls.Single().Format;
            Assert.That(format.Name, Is.EqualTo("conversation_judgement"));
            AssertContainsAll(format.Schema, "\"new_conversation\"", "\"conversation_ended\"", "\"boolean\"");
            Assert.That(format.Schema, Does.Not.Contain("replan").And.Not.Contain("reason"));
        }

        /// <summary>計画を渡しても渡さなくても、発言が 10 個を超えていたら、新しいほうから 10 個だけが入る。</summary>
        /// <param name="withPlan">計画を渡すか。</param>
        [TestCase(true)]
        [TestCase(false)]
        public async Task JudgeAsync_MoreThanTenUtterances_SendsLatestTen(bool withPlan)
        {
            sandbox.Now = At(13, 13, 20);
            ChatUtterance last = null;
            for (var number = 1; number <= 30; number++) last = await AppendNumberedAsync(number);

            await sandbox.JudgeAsync(withPlan ? Plan() : null, last);

            var lines = ConversationLines(sandbox.JudgeModel.Material);
            Assert.That(lines.Length, Is.EqualTo(10));
            Assert.That(lines.First(), Is.EqualTo("12/13 13:00 利用者: 発言 21 番"));
            Assert.That(lines.Last(), Is.EqualTo("12/13 13:00 私: 発言 30 番"));
        }

        /// <summary>渡した返事より後の時刻の発言は、入らない。</summary>
        [Test]
        public async Task JudgeAsync_UtteranceAfterReply_IsNotSent()
        {
            sandbox.Now = At(13, 13, 21);
            var reply = await AppendThreeExchangesAsync();
            await sandbox.AppendAsync(User(sandbox.Persona.Id, "やっぱりやめよう", AtSecond(13, 13, 20, 40)));

            await sandbox.JudgeAsync(Plan(), reply);

            Assert.That(sandbox.JudgeModel.Material, Does.Not.Contain("やっぱりやめよう"));
            Assert.That(ConversationLines(sandbox.JudgeModel.Material).Length, Is.EqualTo(6));
        }

        /// <summary>ほかのキャラクターとの発言は、入らない。</summary>
        [Test]
        public async Task JudgeAsync_OtherPersonaHasHistory_IsNotSent()
        {
            var other = PersonaSamples.Create();
            await sandbox.AppendAsync(User(other.Id, "ほかの人への発言", At(13, 13)));

            var material = await JudgeThreeExchangesAsync();

            Assert.That(material, Does.Not.Contain("ほかの人への発言"));
        }

        /// <summary>3 往復の発言が、会話として入るときの文。</summary>
        static string[] ThreeExchangesLines => new[]
        {
            "# 会話\n12/13 10:01 利用者: おはよう\n12/13 10:01 私: おはよう。\n12/13 12:30 利用者: お昼は何にするの\n"
            + "12/13 12:31 私: パスタにする。\n12/13 13:19 利用者: 16 時から一緒に絵を描こう\n12/13 13:20 私: いいね、描こう。"
        };

        static string[] ConversationLines(string material)
        {
            var conversation = material.Substring(material.IndexOf("# 会話\n", System.StringComparison.Ordinal));
            return conversation.Split('\n').Skip(1).TakeWhile(line => line.Length > 0).ToArray();
        }

        static void AssertContainsAll(string text, params string[] expected)
        {
            foreach (var part in expected) Assert.That(text, Does.Contain(part));
        }

        /// <summary>9 時、12 時、15 時、次の日の 1 時に予定が始まる、12 月 13 日の計画。</summary>
        DailyPlan Plan()
        {
            return Create(
                sandbox.Persona.Id, (At(13, 9), "本を読む"), (At(13, 12), "昼食を作る"), (At(13, 15), "散歩する"), (At(14, 1), "眠る"));
        }

        /// <summary>3 往復の発言を保存し、13 時 20 分に、3 往復目の返事について判断を頼んで、頼みの全文を返す。</summary>
        /// <param name="withPlan">計画を渡すか。</param>
        async Task<string> JudgeThreeExchangesAsync(bool withPlan = true)
        {
            sandbox.Now = AtSecond(13, 13, 20, 30);
            var reply = await AppendThreeExchangesAsync();
            await sandbox.JudgeAsync(withPlan ? Plan() : null, reply);
            return sandbox.JudgeModel.Material;
        }

        /// <summary>3 往復の発言を保存し、最後の返事を返す。最後の返事の時刻は、13 時 20 分 30 秒である。</summary>
        async Task<ChatUtterance> AppendThreeExchangesAsync()
        {
            var id = sandbox.Persona.Id;
            await sandbox.AppendAsync(User(id, "おはよう", At(13, 10, 1)));
            await sandbox.AppendAsync(Character(id, "おはよう。", AtSecond(13, 10, 1, 5)));
            await sandbox.AppendAsync(User(id, "お昼は何にするの", At(13, 12, 30)));
            await sandbox.AppendAsync(Character(id, "パスタにする。", At(13, 12, 31)));
            await sandbox.AppendAsync(User(id, "16 時から一緒に絵を描こう", At(13, 13, 19)));
            var reply = Character(id, "いいね、描こう。", AtSecond(13, 13, 20, 30));
            await sandbox.AppendAsync(reply);
            return reply;
        }

        /// <summary>番号を文にした発言を保存して返す。奇数は利用者、偶数はキャラクターの発言にする。</summary>
        /// <param name="number">発言の番号。</param>
        async Task<ChatUtterance> AppendNumberedAsync(int number)
        {
            var speaker = number % 2 == 1 ? ChatSpeaker.User : ChatSpeaker.Character;
            var utterance = new ChatUtterance(sandbox.Persona.Id, speaker, $"発言 {number} 番", At(13, 13));
            await sandbox.AppendAsync(utterance);
            return utterance;
        }
    }
}
