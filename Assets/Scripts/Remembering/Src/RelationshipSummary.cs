using System;

namespace Hmcs.Remembering
{
    /// <summary>1 人のキャラクターから見た、利用者との関係のまとめ。作ったあとは変わらない。</summary>
    public sealed class RelationshipSummary
    {
        /// <summary>値から作る。</summary>
        /// <param name="personaId">どのキャラクターのまとめか。</param>
        /// <param name="text">まとめの文。空や空白だけにはできない。</param>
        /// <param name="created">作った時刻。PC の現地の時刻で渡す。秒より細かい部分は切り捨てる。</param>
        /// <param name="lastConversationSeq">作ったときに選ぶ候補にあった、会話の記憶のいちばん大きい番号。なければ 0。</param>
        /// <exception cref="ArgumentException">
        /// 値が決まりに合わない。<see cref="ArgumentException.ParamName"/> が、合わない項目を示す。
        /// </exception>
        public RelationshipSummary(Guid personaId, string text, DateTime created, long lastConversationSeq)
        {
            PersonaId = personaId != Guid.Empty ? personaId : throw new ArgumentException("ID が空です。", nameof(personaId));
            Text = StorableText.RequireFilled(text, nameof(text));
            Created = created.Kind != DateTimeKind.Utc
                ? new DateTime(created.Ticks - created.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Unspecified)
                : throw new ArgumentException("現地の時刻で渡してください。", nameof(created));
            LastConversationSeq = lastConversationSeq >= 0
                ? lastConversationSeq
                : throw new ArgumentOutOfRangeException(nameof(lastConversationSeq), lastConversationSeq, "番号は 0 以上にします。");
        }

        /// <summary>どのキャラクターのまとめか。</summary>
        public Guid PersonaId { get; }

        /// <summary>まとめの文。空でも空白だけでもない。</summary>
        public string Text { get; }

        /// <summary>作った時刻。PC の現地の時刻で、秒までである。</summary>
        public DateTime Created { get; }

        /// <summary>作ったときに選ぶ候補にあった、会話の記憶のいちばん大きい番号。なければ 0。</summary>
        public long LastConversationSeq { get; }
    }
}
