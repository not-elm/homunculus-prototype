using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Actions;
using Hmcs.Actions.Tests.Editor;
using Hmcs.Memory;
using Hmcs.Memory.Tests.Editor;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;
using Object = UnityEngine.Object;

namespace Hmcs.Planning.Tests.Editor
{
    /// <summary>テスト 1 つぶんの、偽の AI、分ける部品、人物、計画、使える行動。</summary>
    /// <remarks>
    /// 計画は 12 月 13 日のもので、9 時に「本を読む」、12 時に「昼食を作る」、23 時に「眠る」が始まる。
    /// 行動は、<c>read</c>、<c>stretch</c>、<c>sleep</c> の 3 つである。
    /// </remarks>
    internal sealed class DecompositionSandbox : IDisposable
    {
        readonly List<FakeAction> created = new List<FakeAction>();

        /// <summary>計画と行動を用意して作る。</summary>
        internal DecompositionSandbox()
        {
            Decomposer = new PlanDecomposer(Model);
            Plan = Create(Persona.Id, (At(13, 9), "本を読む"), (At(13, 12), "昼食を作る"), (At(13, 23), "眠る"));
            Actions = new ActionDefinition[]
            {
                CreateAction("read", "椅子に座って、本を読む。"),
                CreateAction("stretch", "立ち上がって、体を伸ばす。"),
                CreateAction("sleep", "ベッドで眠る。")
            };
        }

        /// <summary>偽の AI。</summary>
        internal FakeLanguageModel Model { get; } = new FakeLanguageModel();

        /// <summary>偽の AI に頼む、分ける部品。</summary>
        internal PlanDecomposer Decomposer { get; }

        /// <summary>計画を立てた人物。</summary>
        internal Persona Persona { get; } = PersonaSamples.Create();

        /// <summary>12 月 13 日の計画。</summary>
        internal DailyPlan Plan { get; }

        /// <summary>使える 3 つの行動。</summary>
        internal IReadOnlyList<ActionDefinition> Actions { get; }

        /// <summary>行動を作る。片付けは <see cref="Dispose"/> が行う。</summary>
        /// <param name="id">行動の識別子。</param>
        /// <param name="description">行動の説明。</param>
        internal FakeAction CreateAction(string id, string description)
        {
            var action = FakeAction.Create(id, description);
            created.Add(action);
            return action;
        }

        /// <summary>今の予定を分けるよう頼む。渡さなかったものは、用意してあるものを使う。</summary>
        /// <param name="now">今の時刻。</param>
        /// <param name="plan">今の時刻を含む計画。</param>
        /// <param name="actions">使える行動。</param>
        /// <param name="persona">予定を持つペルソナ。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        internal UniTask<ActionSchedule> AskAsync(
            DateTime now,
            DailyPlan plan = null,
            IReadOnlyList<ActionDefinition> actions = null,
            Persona persona = null,
            CancellationToken cancellationToken = default)
        {
            return Decomposer.DecomposeAsync(persona ?? Persona, plan ?? Plan, actions ?? Actions, now, cancellationToken);
        }

        /// <summary>比べやすいように、並びを、始まり、終わり、行動の識別子、することの組にする。</summary>
        /// <param name="schedule">組にする行動の並び。</param>
        internal static (DateTime Start, DateTime End, string ActionId, string Detail)[] ToTuples(ActionSchedule schedule)
        {
            return schedule.Steps.Select(step => (step.Start, step.End, step.Action.Id, step.Detail)).ToArray();
        }

        /// <summary>作った行動を破棄する。</summary>
        public void Dispose()
        {
            foreach (var action in created)
            {
                if (action != null) Object.DestroyImmediate(action);
            }
        }
    }
}
