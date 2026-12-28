using System;
using System.Threading.Tasks;
using Hmcs.Memory;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.ActivitySamples;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Living.Tests.Editor
{
    /// <summary>キャラクターが自分から話しかけたことと、自分から計画を作り直したことの記録を確かめる。</summary>
    public sealed class ActivityRecorderSpeechTests
    {
        const string Speech = "星座の本、半分まで読めたよ。";
        const string Reason = "冬の星座を調べたくなったので、13:00 から星座の本を読む";

        LivingSandbox sandbox;

        /// <summary>テストごとに、空のデータベースを用意する。</summary>
        [SetUp]
        public async Task SetUp()
        {
            sandbox = await LivingSandbox.CreateAsync();
        }

        /// <summary>片付ける。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await sandbox.DisposeAsync();
        }

        /// <summary>話しかけた時刻の、種類が反応の記録になり、詳しい中身に、話しかけた文が入る。補足はない。</summary>
        [Test]
        public void RecordSpoken_RecordsReactionWithSpeech()
        {
            sandbox.Now = At(13, 9, 43);

            sandbox.Recorder.RecordSpoken(
                new ChatUtterance(sandbox.Persona.Id, ChatSpeaker.Character, Speech, At(13, 9, 41).AddSeconds(30)));

            Assert.That(ToTuples(sandbox.Records), Is.EqualTo(new[]
            {
                (sandbox.Persona.Id, At(13, 9, 41), "reaction", ActivityTone.Normal, "話しかけた", "", $"={Speech}")
            }));
        }

        /// <summary>発言がなければ断り、何も記録しない。</summary>
        [Test]
        public void RecordSpoken_Null_IsRefused()
        {
            Assert.Throws<ArgumentNullException>(() => sandbox.Recorder.RecordSpoken(null));
            Assert.That(sandbox.Records, Is.Empty);
        }

        /// <summary>反応からの作り直しは、きっかけを「自分から」と書き、理由の文と、これからの予定を、詳しい中身に入れる。</summary>
        [Test]
        public void RecordRemade_FromReaction_RecordsReasonAndEntriesAhead()
        {
            sandbox.Now = At(13, 12, 45);
            var plan = Create(sandbox.Persona.Id, (At(13, 9), "本を読む"), (At(13, 13), "星座の本を読む"), (At(13, 23), "眠る"));

            sandbox.Recorder.RecordRemade(ReplanTrigger.Reaction, Reason, 3, plan, At(13, 12, 45));

            Assert.That(ToTuples(sandbox.Records), Is.EqualTo(new[]
            {
                (
                    sandbox.Persona.Id, At(13, 12, 45), ActivityKinds.Plan, ActivityTone.Normal, "計画を作り直した",
                    "自分から・残り 3 件 → 2 件", $"={Reason}|13:00=星座の本を読む|23:00=眠る")
            }));
        }
    }
}
