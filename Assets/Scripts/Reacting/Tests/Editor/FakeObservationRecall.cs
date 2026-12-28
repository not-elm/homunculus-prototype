using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Memory;
using Hmcs.Remembering;

namespace Hmcs.Reacting.Tests.Editor
{
    /// <summary>決めておいた記憶を返し、渡された観察を覚える、偽の取り出し。</summary>
    internal sealed class FakeObservationRecall : IObservationRecall
    {
        /// <summary>選んだことにして返す記憶。</summary>
        internal IReadOnlyList<MemoryRecord> Memories { get; set; } = Array.Empty<MemoryRecord>();

        /// <summary>これまでに渡された観察の文。頼みごとに、渡された順に並ぶ。</summary>
        internal List<string[]> Requests { get; } = new List<string[]>();

        /// <inheritdoc />
        public UniTask<IReadOnlyList<MemoryRecord>> RecallAsync(
            Persona persona, IReadOnlyList<MemoryRecord> observations, CancellationToken cancellationToken)
        {
            Requests.Add(observations.Select(observation => observation.Text).ToArray());
            return UniTask.FromResult(Memories);
        }
    }
}
