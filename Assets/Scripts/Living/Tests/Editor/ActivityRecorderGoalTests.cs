using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hmcs.Actions.Tests.Editor;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static Hmcs.Memory.Tests.Editor.ActivitySamples;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Living.Tests.Editor
{
    /// <summary>目標を書き換えて保存したときだけ、人物像の記録を足すことと、記録の文をログに出さないことを確かめる。</summary>
    public sealed class ActivityRecorderGoalTests
    {
        const string NewGoal = "月の満ち欠けを調べる";
        const string Reflection = "月を見るのが楽しい";

        readonly List<string> logs = new List<string>();
        LivingSandbox sandbox;

        /// <summary>
        /// テストごとに、空のデータベースに、ペルソナと、前回より後の内省の記憶を 1 件保存し、目標を書き換える部品を渡した、1 日を回す役を用意する。
        /// ログを集め始める。
        /// </summary>
        [SetUp]
        public async Task SetUp()
        {
            logs.Clear();
            Application.logMessageReceived += CollectLog;
            sandbox = await LivingSandbox.CreateAsync(reviseGoal: true);
            await sandbox.SaveReflectionAsync(Reflection, At(12, 20));
        }

        /// <summary>回しているものを止めて、片付ける。</summary>
        [TearDown]
        public async Task TearDown()
        {
            Application.logMessageReceived -= CollectLog;
            await sandbox.DisposeAsync();
        }

        /// <summary>
        /// 午前 4 時に目標を書き換え、そのあとで今日の計画が作られると、起きた時刻が午前 4 時、要約が「目標を書き換えた」で、補足がなく、
        /// 「前の目標」と「新しい目標」の組を持つ、ふつうの調子の人物像の記録が足され、そのあとに、計画を作ったことの記録が足される。
        /// </summary>
        [Test]
        public async Task Revised_RecordsPersonaBeforePlanCreated()
        {
            sandbox.Now = At(13, 4).AddSeconds(20);
            sandbox.MemoryModel.ReplyGoal(NewGoal, 1);
            sandbox.Model.Reply(("04:00", "眠る"), ("09:00", "本を読む"));
            sandbox.Model.ReplySteps(("04:00", "sleep", "眠っている"));

            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Log.Saved.Count >= 2);

            var expected = new[]
            {
                (
                    sandbox.Persona.Id, At(13, 4), ActivityKinds.Persona, ActivityTone.Normal, "目標を書き換えた", "",
                    $"前の目標=星座を覚える|新しい目標={NewGoal}"),
                (
                    sandbox.Persona.Id, At(13, 4), ActivityKinds.Plan, ActivityTone.Normal, "今日の計画を作った", "予定 2 件",
                    "04:00=眠る|09:00=本を読む")
            };
            Assert.That(ToTuples(sandbox.Records.Take(2)), Is.EqualTo(expected));
            Assert.That(ToTuples(sandbox.Log.Saved.Take(2)), Is.EqualTo(expected));
        }

        /// <summary>AI が目標をそのままにすると答えたら、人物像の記録は足されず、計画を作ったことは記録される。</summary>
        [Test]
        public async Task Kept_RecordsNoPersona()
        {
            sandbox.MemoryModel.ReplyKeepGoal();
            sandbox.ReplyPlan();

            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Records.Count == 1);

            Assert.That(sandbox.MemoryModel.GoalCalls.Count, Is.EqualTo(1));
            Assert.That(sandbox.Records.Select(record => record.Summary), Is.EqualTo(new[] { "今日の計画を作った" }));
        }

        /// <summary>書き換えの頼みが失敗し、前の目標のまま計画が作られたら、人物像の記録は足されず、計画を作ったことは記録される。</summary>
        [Test]
        public async Task RevisionFails_RecordsPlanOnly()
        {
            sandbox.MemoryModel.FailGoal(new LlmException(LlmFailureKind.Temporary, "混んでいます。"));
            sandbox.ReplyPlan();

            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Records.Count == 1);

            Assert.That(sandbox.MemoryModel.GoalCalls.Count, Is.EqualTo(1));
            Assert.That(sandbox.Records.Select(record => record.Kind), Is.EqualTo(new[] { ActivityKinds.Plan }));
        }

        /// <summary>目標が空のキャラクターで目標を書き換えると、記録の「前の目標」の文は「指定なし」である。</summary>
        [Test]
        public async Task Revised_EmptyPreviousGoal_WritesUnspecified()
        {
            sandbox.MemoryModel.ReplyGoal(NewGoal, 1);
            var persona = PersonaSamples.Create(sandbox.Persona.Id, currentGoal: "");

            await sandbox.Reviser.ReviseAsync(persona, At(13, 0), CancellationToken.None);

            Assert.That(ToText(sandbox.Records.Single().Details), Is.EqualTo($"前の目標=指定なし|新しい目標={NewGoal}"));
        }

        /// <summary>人物像の記録を保存できなくても、ログには種類だけが出て、前の目標、新しい目標、記憶の文は出ない。</summary>
        [Test]
        public async Task Revised_SaveFails_LogsOnlyKind()
        {
            LogAssert.Expect(LogType.Warning, "[Living] 記録を保存できなかった（種類: persona、IOException）。");
            sandbox.Log.Fail(new IOException($"{NewGoal} を書けません。"));
            sandbox.MemoryModel.ReplyGoal(NewGoal, 1);

            await sandbox.Reviser.ReviseAsync(sandbox.Persona, At(13, 0), CancellationToken.None);
            await Frames.UntilAsync(() => sandbox.Log.Requests == 1);
            await Frames.WaitAsync();

            Assert.That(sandbox.Records.Single().Kind, Is.EqualTo(ActivityKinds.Persona));
            foreach (var text in new[] { NewGoal, "星座を覚える", Reflection })
            {
                Assert.That(logs, Has.None.Contains(text));
            }
        }

        void CollectLog(string condition, string stackTrace, LogType type)
        {
            logs.Add(condition);
        }
    }
}
