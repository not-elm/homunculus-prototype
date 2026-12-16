using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Actions.Host;
using Hmcs.Actions.Tests.Editor;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Memory.Sqlite;
using Hmcs.Memory.Tests.Editor;
using Hmcs.Planning;
using Hmcs.Planning.Tests.Editor;
using Newtonsoft.Json.Linq;
using SQLite;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;
using Object = UnityEngine.Object;

namespace Hmcs.Living.Tests.Editor
{
    /// <summary>テスト 1 つぶんの、データベース、偽の AI、偽の行動、手で進める時計、1 日を回す役、知らせの記録。</summary>
    /// <remarks>
    /// 計画も分解も行動の実行も、本物の部品である。行動は、<c>read</c>（本を読む）、<c>stretch</c>（体を伸ばす）、
    /// <c>sleep</c>（眠る）の 3 つを登録してある。括弧の中は表示名である。
    /// 時計は、12 月 13 日の 9 時 0 分に合わせてある。
    /// </remarks>
    internal sealed class LivingSandbox : IUniTaskAsyncDisposable
    {
        readonly TemporaryFolder folder = new TemporaryFolder();
        readonly List<FakeAction> created = new List<FakeAction>();
        readonly CancellationTokenSource stop = new CancellationTokenSource();

        MemoryDatabase database;
        bool started;

        LivingSandbox()
        {
        }

        /// <summary>偽の AI。</summary>
        internal FakeLanguageModel Model { get; } = new FakeLanguageModel();

        /// <summary>時計が返す時刻。テストが進める。</summary>
        internal DateTime Now { get; set; } = At(13, 9);

        /// <summary>何も指定しないときに、1 日を回すペルソナ。</summary>
        internal Persona Persona { get; } = PersonaSamples.Create();

        /// <summary>3 つの行動を登録した登録簿。</summary>
        internal ActionRegistry Registry { get; } = new ActionRegistry();

        /// <summary>偽の AI に頼む、計画を作る部品。</summary>
        internal DailyPlanner Planner { get; private set; }

        /// <summary>偽の AI に頼む、予定を分ける部品。</summary>
        internal PlanDecomposer Decomposer { get; private set; }

        /// <summary><see cref="Now"/> を時計にした、行動を実行する部品。行動が書いた文は、<see cref="Recorder"/> に渡す。</summary>
        internal ActionRunner Runner { get; private set; }

        /// <summary>試す相手。</summary>
        internal DayLoop Loop { get; private set; }

        /// <summary>記録の、偽の保存先。</summary>
        internal FakeActivityLogStore Log { get; } = new FakeActivityLogStore();

        /// <summary><see cref="Planner"/> と <see cref="Loop"/> の知らせを受け取る、記録する部品。時計は <see cref="Now"/> である。</summary>
        internal ActivityRecorder Recorder { get; private set; }

        /// <summary><see cref="Recorder"/> が作ったと知らせた記録。知らされた順に並ぶ。</summary>
        internal List<ActivityRecord> Records { get; } = new List<ActivityRecord>();

        /// <summary>行動 <c>read</c>。</summary>
        internal FakeAction Read { get; private set; }

        /// <summary>行動 <c>stretch</c>。</summary>
        internal FakeAction Stretch { get; private set; }

        /// <summary>行動 <c>sleep</c>。</summary>
        internal FakeAction Sleep { get; private set; }

        /// <summary><see cref="Start"/> で回し始めたものの終わり。何度でも待てる。</summary>
        internal UniTask Running { get; private set; }

        /// <summary>受け取った知らせを、起きた順に、短い文にしたもの。</summary>
        internal List<string> Events { get; } = new List<string>();

        /// <summary>終わったと知らされた行動と、その結果。</summary>
        internal List<(ActionStep Step, ActionResult Result)> Ended { get; } = new List<(ActionStep, ActionResult)>();

        /// <summary>頼み直しを待つと知らされた失敗と、次に頼む時刻。</summary>
        internal List<(LlmException Error, DateTime At)> Retries { get; } = new List<(LlmException, DateTime)>();

        string DatabasePath => folder.File("memory.db");

        /// <summary>空のデータベースを開いて作る。</summary>
        internal static async UniTask<LivingSandbox> CreateAsync()
        {
            var sandbox = new LivingSandbox();
            sandbox.database = await MemoryDatabase.OpenAsync(sandbox.DatabasePath, CancellationToken.None);
            sandbox.Assemble();
            return sandbox;
        }

        /// <summary>行動の並びを、求められる形の答えにする。</summary>
        /// <param name="steps">始まる時刻、行動の識別子、することの文の組。</param>
        internal static LanguageModelAnswer StepsAnswer(params (string Start, string ActionId, string Detail)[] steps)
        {
            var items = steps.Select(step => new JObject
            {
                ["start_time"] = step.Start, ["action_id"] = step.ActionId, ["detail"] = step.Detail
            });
            return new LanguageModelAnswer(new JObject { ["steps"] = new JArray(items) }.ToString(), null);
        }

        /// <summary>用意してあるペルソナの 1 日を、回し始める。止めるのは <see cref="Stop"/> である。</summary>
        internal void Start()
        {
            Running = Loop.RunAsync(Persona, stop.Token).Preserve();
            started = true;
        }

        /// <summary><see cref="Start"/> で回し始めたものを、止めるよう頼む。</summary>
        internal void Stop()
        {
            stop.Cancel();
        }

        /// <summary>行動を作って、登録簿に登録する。片付けは <see cref="DisposeAsync"/> が行う。</summary>
        /// <param name="id">行動の識別子。</param>
        /// <param name="description">行動の説明。</param>
        /// <param name="displayName">行動の表示名。null なら、識別子を入れる。</param>
        internal FakeAction Register(string id, string description, string displayName = null)
        {
            var action = FakeAction.Create(id, description, displayName);
            created.Add(action);
            Registry.Register(action);
            return action;
        }

        /// <summary>次の頼みに、9 時に「本を読む」、12 時に「昼食を作る」、23 時に「眠る」が始まる計画を答えるようにする。</summary>
        internal void ReplyPlan()
        {
            Model.Reply(("09:00", "本を読む"), ("12:00", "昼食を作る"), ("23:00", "眠る"));
        }

        /// <summary>12 月 13 日の、<see cref="ReplyPlan"/> と同じ予定の計画を、AI に頼まずに保存する。</summary>
        internal UniTask SavePlanAsync()
        {
            return SavePlanAsync(Create(Persona.Id, (At(13, 9), "本を読む"), (At(13, 12), "昼食を作る"), (At(13, 23), "眠る")));
        }

        /// <summary>計画を、AI に頼まずに保存する。</summary>
        /// <param name="plan">保存する計画。</param>
        internal UniTask SavePlanAsync(DailyPlan plan)
        {
            return database.DailyPlans.SaveAsync(plan, CancellationToken.None);
        }

        /// <summary>12 月の指定した日と、それより前の計画のうち、いちばん新しいものを読む。なければ null。</summary>
        /// <param name="day">12 月の日。</param>
        internal UniTask<DailyPlan> FindPlanAsync(int day)
        {
            return database.DailyPlans.FindLatestAsync(Persona.Id, At(day, 0).Date, CancellationToken.None);
        }

        /// <summary>ほかのツールと同じように、別の接続から SQL を実行する。</summary>
        /// <param name="sql">実行する SQL。</param>
        internal UniTask ExecuteAsync(string sql)
        {
            return UniTask.RunOnThreadPool(() =>
            {
                using var connection = new SQLiteConnection(DatabasePath);
                connection.Execute(sql);
            });
        }

        /// <summary>回しているものを止めて、データベースを閉じ、ファイルと行動を片付ける。</summary>
        public async UniTask DisposeAsync()
        {
            stop.Cancel();
            foreach (var action in created) action.ReleaseAfterStop();

            await EndOfRunAsync();
            await database.DisposeAsync();
            folder.Dispose();
            stop.Dispose();
            foreach (var action in created) Object.DestroyImmediate(action);
        }

        void Assemble()
        {
            Planner = new DailyPlanner(Model, database.DailyPlans);
            Decomposer = new PlanDecomposer(Model);
            Recorder = new ActivityRecorder(Log, () => Now);
            Runner = new ActionRunner(() => Now, new FakeBody(), Recorder.RecordNote);
            Read = Register("read", "椅子に座って、本を読む。", "本を読む");
            Stretch = Register("stretch", "立ち上がって、体を伸ばす。", "体を伸ばす");
            Sleep = Register("sleep", "ベッドで眠る。", "眠る");
            Loop = new DayLoop(Planner, Decomposer, Registry, Runner, () => Now);
            Record(Loop);
            Recorder.Follow(Planner, Loop);
            Recorder.Recorded += Records.Add;
        }

        void Record(DayLoop loop)
        {
            loop.PlanReady += plan => Events.Add($"plan {plan.Date:MM/dd}");
            loop.ScheduleReady += schedule => Events.Add($"schedule {schedule.Start:HH:mm}-{schedule.End:HH:mm}");
            loop.StepStarted += step => Events.Add($"start {step.Action.Id} {step.Start:HH:mm}-{step.End:HH:mm}");
            loop.StepEnded += RecordEnd;
            loop.RetryScheduled += RecordRetry;
        }

        void RecordEnd(ActionStep step, ActionResult result)
        {
            Ended.Add((step, result));
            Events.Add($"end {step.Action.Id} {result.Outcome}");
        }

        void RecordRetry(LlmException error, DateTime at)
        {
            Retries.Add((error, at));
            Events.Add($"retry {error.Kind} {at:HH:mm:ss}");
        }

        /// <summary>回し始めたものが終わるのを待つ。終わり方は、テストが確かめるので、ここでは捨てる。</summary>
        async UniTask EndOfRunAsync()
        {
            if (!started) return;

            try
            {
                await Running;
            }
            catch (Exception)
            {
                // NOTE: 取り消しでも失敗でも、片付けは続ける。終わり方を確かめるのは、テストの本体である。
            }
        }
    }
}
