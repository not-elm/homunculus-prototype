using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Memory;

namespace Hmcs.PlanView.Tests.Player
{
    /// <summary>テストが手で動かす、偽の、計画の持ち主。作り直しは、テストが終わらせるまで終わらない。</summary>
    internal sealed class FakePlanSource : IPlanSource
    {
        readonly List<UniTaskCompletionSource> calls = new List<UniTaskCompletionSource>();
        int pending;

        /// <inheritdoc />
        public DailyPlan Plan { get; set; }

        /// <inheritdoc />
        public bool CanRemake { get; set; }

        /// <inheritdoc />
        public bool IsRemaking => IsRemakingElsewhere || pending > 0;

        /// <inheritdoc />
        public IReadOnlyList<PlanStep> Steps { get; set; } = Array.Empty<PlanStep>();

        /// <inheritdoc />
        public int CurrentStep { get; set; } = -1;

        /// <inheritdoc />
        public IReadOnlyList<ActivityRecord> Records { get; set; } = Array.Empty<ActivityRecord>();

        /// <inheritdoc />
        public ActivityRecord RunningStart { get; set; }

        /// <summary>画面のボタンのほか（会話の中の判断）から始まった作り直しが、途中であるか。</summary>
        internal bool IsRemakingElsewhere { get; set; }

        /// <summary>作り直しを頼まれた回数。</summary>
        internal int RemakeCount => calls.Count;

        /// <summary>取り消しが届いた回数。</summary>
        internal int CancelledCount { get; private set; }

        /// <inheritdoc />
        public UniTask RemakeAsync(CancellationToken cancellationToken)
        {
            var call = new UniTaskCompletionSource();
            calls.Add(call);
            pending++;
            cancellationToken.Register(() => CancelledCount++);
            return call.Task;
        }

        /// <summary>いちばん新しい作り直しを、成功で終わらせる。</summary>
        /// <param name="remade">作り直した計画。</param>
        internal void Complete(DailyPlan remade)
        {
            Plan = remade;
            pending--;
            calls[calls.Count - 1].TrySetResult();
        }

        /// <summary>いちばん新しい作り直しを、失敗で終わらせる。</summary>
        /// <param name="error">作り直しが投げる失敗。</param>
        internal void Fail(Exception error)
        {
            pending--;
            calls[calls.Count - 1].TrySetException(error);
        }
    }
}
