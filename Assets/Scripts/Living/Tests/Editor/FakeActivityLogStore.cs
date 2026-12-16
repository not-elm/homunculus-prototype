using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Memory;

namespace Hmcs.Living.Tests.Editor
{
    /// <summary>足された記録を、メモリーの中に持つだけの、偽の保存先。</summary>
    internal sealed class FakeActivityLogStore : IActivityLogStore
    {
        readonly Queue<Exception> failures = new Queue<Exception>();
        UniTaskCompletionSource gate;

        /// <summary>保存し終えた記録。保存し終えた順に並ぶ。</summary>
        internal List<ActivityRecord> Saved { get; } = new List<ActivityRecord>();

        /// <summary>保存を頼まれた回数。</summary>
        internal int Requests { get; private set; }

        /// <summary>同時に行われた保存の数の、いちばん大きかった値。</summary>
        internal int MostAtOnce { get; private set; }

        int Running { get; set; }

        /// <summary>次の保存を、渡した例外で失敗させる。</summary>
        /// <param name="error">投げる例外。</param>
        internal void Fail(Exception error)
        {
            failures.Enqueue(error);
        }

        /// <summary>これからの保存を、<see cref="Release"/> まで終わらせない。</summary>
        internal void Hold()
        {
            gate = new UniTaskCompletionSource();
        }

        /// <summary><see cref="Hold"/> で止めていた保存を、終わらせる。</summary>
        internal void Release()
        {
            var held = gate;
            gate = null;
            held?.TrySetResult();
        }

        /// <inheritdoc />
        public async UniTask AppendAsync(ActivityRecord record, CancellationToken cancellationToken)
        {
            Requests++;
            Running++;
            MostAtOnce = Math.Max(MostAtOnce, Running);
            try
            {
                await UniTask.Yield();
                while (gate != null) await gate.Task;

                if (failures.Count > 0) throw failures.Dequeue();

                Saved.Add(record);
            }
            finally
            {
                Running--;
            }
        }

        /// <inheritdoc />
        public UniTask<IReadOnlyList<ActivityRecord>> ReadAsync(
            Guid personaId, DateTime from, DateTime to, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }
    }
}
