using System;
using System.Collections.Generic;
using Hmcs.Memory;
using Hmcs.Remembering;

namespace Hmcs.Reacting
{
    /// <summary>1 回の反応の判断で、AI に渡す材料。</summary>
    internal sealed class ReactionMaterial
    {
        /// <summary>材料をまとめて作る。</summary>
        /// <param name="persona">判断するペルソナ。</param>
        /// <param name="now">今の時刻。</param>
        /// <param name="currentAction">今している行動の文。何もしていなければ null。</param>
        /// <param name="plan">今日の計画。</param>
        /// <param name="utterances">最近の発言。古い順に並べる。</param>
        /// <param name="observations">判断する観察。作った時刻の古い順に並べる。</param>
        /// <param name="memories">判断のために選んだ記憶。作った時刻の古い順に並べる。</param>
        internal ReactionMaterial(
            Persona persona,
            DateTime now,
            string currentAction,
            DailyPlan plan,
            IReadOnlyList<ChatUtterance> utterances,
            IReadOnlyList<MemoryRecord> observations,
            IReadOnlyList<MemoryRecord> memories)
        {
            Persona = persona;
            Now = now;
            CurrentAction = currentAction;
            Plan = plan;
            Utterances = utterances;
            Observations = observations;
            Memories = memories;
        }

        /// <summary>判断するペルソナ。</summary>
        internal Persona Persona { get; }

        /// <summary>今の時刻。</summary>
        internal DateTime Now { get; }

        /// <summary>今している行動の文。何もしていなければ null。</summary>
        internal string CurrentAction { get; }

        /// <summary>今日の計画。</summary>
        internal DailyPlan Plan { get; }

        /// <summary>最近の発言。古い順に並ぶ。</summary>
        internal IReadOnlyList<ChatUtterance> Utterances { get; }

        /// <summary>判断する観察。作った時刻の古い順に並ぶ。</summary>
        internal IReadOnlyList<MemoryRecord> Observations { get; }

        /// <summary>判断のために選んだ記憶。作った時刻の古い順に並ぶ。</summary>
        internal IReadOnlyList<MemoryRecord> Memories { get; }
    }
}
