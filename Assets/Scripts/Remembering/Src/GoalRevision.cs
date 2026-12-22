using System;

namespace Hmcs.Remembering
{
    /// <summary>1 人のキャラクターの「現在の目標」を、計画の日付ごとに 1 回見直した記録。作ったあとは変わらない。</summary>
    /// <remarks>そのままにした日は、前の目標とあとの目標が同じ文になる。</remarks>
    public sealed class GoalRevision
    {
        /// <summary>まだ保存していない記録を作る。番号は 0 になる。</summary>
        /// <param name="personaId">どのキャラクターの記録か。</param>
        /// <param name="planDate">見直した計画の日付。時刻のない日付で渡す。</param>
        /// <param name="revisedAt">見直した時刻。PC の現地の時刻で渡す。秒より細かい部分は切り捨てる。</param>
        /// <param name="previousGoal">見直す前の目標。空でもよい。</param>
        /// <param name="goal">見直したあとの目標。空でもよい。</param>
        /// <param name="memorySeq">見直すときに材料を読んだ、記憶のいちばん大きい番号。記憶がなければ 0。</param>
        /// <exception cref="ArgumentException">
        /// 値が決まりに合わない。<see cref="ArgumentException.ParamName"/> が、合わない項目を示す。
        /// </exception>
        public GoalRevision(
            Guid personaId, DateTime planDate, DateTime revisedAt, string previousGoal, string goal, long memorySeq)
            : this(0, personaId, planDate, revisedAt, previousGoal, goal, memorySeq)
        {
        }

        /// <summary>保存先から読んだ記録を作る。</summary>
        /// <param name="seq">保存先が付けた番号。まだ保存していなければ 0。</param>
        /// <param name="personaId">どのキャラクターの記録か。</param>
        /// <param name="planDate">見直した計画の日付。時刻のない日付で渡す。</param>
        /// <param name="revisedAt">見直した時刻。PC の現地の時刻で渡す。秒より細かい部分は切り捨てる。</param>
        /// <param name="previousGoal">見直す前の目標。空でもよい。</param>
        /// <param name="goal">見直したあとの目標。空でもよい。</param>
        /// <param name="memorySeq">見直すときに材料を読んだ、記憶のいちばん大きい番号。記憶がなければ 0。</param>
        /// <exception cref="ArgumentException">
        /// 値が決まりに合わない。<see cref="ArgumentException.ParamName"/> が、合わない項目を示す。
        /// </exception>
        public GoalRevision(
            long seq, Guid personaId, DateTime planDate, DateTime revisedAt, string previousGoal, string goal, long memorySeq)
        {
            Seq = RequireNotNegative(seq, nameof(seq));
            PersonaId = personaId != Guid.Empty ? personaId : throw new ArgumentException("ID が空です。", nameof(personaId));
            PlanDate = planDate.TimeOfDay == TimeSpan.Zero && planDate.Kind != DateTimeKind.Utc
                ? DateTime.SpecifyKind(planDate, DateTimeKind.Unspecified)
                : throw new ArgumentException("時刻のない、現地の日付で渡してください。", nameof(planDate));
            RevisedAt = revisedAt.Kind != DateTimeKind.Utc
                ? new DateTime(revisedAt.Ticks - revisedAt.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Unspecified)
                : throw new ArgumentException("現地の時刻で渡してください。", nameof(revisedAt));
            PreviousGoal = StorableText.Require(previousGoal, nameof(previousGoal));
            Goal = StorableText.Require(goal, nameof(goal));
            MemorySeq = RequireNotNegative(memorySeq, nameof(memorySeq));
        }

        /// <summary>保存先が付けた番号。まだ保存していなければ 0。</summary>
        public long Seq { get; }

        /// <summary>どのキャラクターの記録か。</summary>
        public Guid PersonaId { get; }

        /// <summary>見直した計画の日付。時刻は 0 時 0 分である。</summary>
        public DateTime PlanDate { get; }

        /// <summary>見直した時刻。PC の現地の時刻で、秒までである。</summary>
        public DateTime RevisedAt { get; }

        /// <summary>見直す前の目標。</summary>
        public string PreviousGoal { get; }

        /// <summary>見直したあとの目標。そのままにしたなら、<see cref="PreviousGoal"/> と同じ文である。</summary>
        public string Goal { get; }

        /// <summary>見直すときに材料を読んだ、記憶のいちばん大きい番号。次の見直しは、これより大きい番号の記憶を、新しい記憶とする。</summary>
        public long MemorySeq { get; }

        /// <summary>目標を書き換えたか。前の目標とあとの目標が違えば真。</summary>
        public bool Changed => !string.Equals(PreviousGoal, Goal, StringComparison.Ordinal);

        static long RequireNotNegative(long value, string paramName)
        {
            return value >= 0 ? value : throw new ArgumentOutOfRangeException(paramName, value, "番号は 0 以上にします。");
        }
    }
}
