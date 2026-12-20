using System;

namespace Hmcs.Remembering
{
    /// <summary>キャラクターが思い出すための、1 件の記憶。作ったあとは変わらない。</summary>
    /// <remarks>記憶は、活動のログとは別に持つ。</remarks>
    public sealed class MemoryRecord
    {
        /// <summary>重要度のいちばん低い値。ありふれたこと。</summary>
        public const int LowestImportance = 1;

        /// <summary>重要度のいちばん高い値。心に強く残ること。</summary>
        public const int HighestImportance = 10;

        /// <summary>新しい記憶を作る。最後に使った時刻は作った時刻にし、重要度と埋め込みは、まだ付けない。</summary>
        /// <param name="personaId">どのキャラクターの記憶か。</param>
        /// <param name="kind">種類。</param>
        /// <param name="source">出どころ。種類が内省なら内省、内省でなければ内省以外にする。</param>
        /// <param name="text">記憶の文。空や空白だけにはできない。</param>
        /// <param name="created">作った時刻。PC の現地の時刻で渡す。秒より細かい部分は切り捨てる。</param>
        /// <param name="utterances">会話の記憶なら、まとめた発言の範囲。ほかは null。</param>
        /// <exception cref="ArgumentException">
        /// 値が決まりに合わない。<see cref="ArgumentException.ParamName"/> が、合わない項目を示す。
        /// </exception>
        public MemoryRecord(
            Guid personaId, MemoryKind kind, MemorySource source, string text, DateTime created, UtteranceRange utterances = null)
            : this(0, personaId, kind, source, text, created, created, null, null, utterances)
        {
        }

        /// <summary>保存してある記憶を作る。保存先が、読み戻すときに使う。</summary>
        /// <param name="seq">足した順の番号。まだ保存していなければ 0。</param>
        /// <param name="personaId">どのキャラクターの記憶か。</param>
        /// <param name="kind">種類。</param>
        /// <param name="source">出どころ。種類が内省なら内省、内省でなければ内省以外にする。</param>
        /// <param name="text">記憶の文。空や空白だけにはできない。</param>
        /// <param name="created">作った時刻。PC の現地の時刻で渡す。秒より細かい部分は切り捨てる。</param>
        /// <param name="lastUsed">最後に使った時刻。PC の現地の時刻で渡す。秒より細かい部分は切り捨てる。</param>
        /// <param name="importance">重要度。1〜10 の整数。まだ付いていなければ null。</param>
        /// <param name="embedding">埋め込み。まだなければ null。</param>
        /// <param name="utterances">会話の記憶なら、まとめた発言の範囲。ほかは null。</param>
        /// <exception cref="ArgumentException">
        /// 値が決まりに合わない。<see cref="ArgumentException.ParamName"/> が、合わない項目を示す。
        /// </exception>
        public MemoryRecord(
            long seq,
            Guid personaId,
            MemoryKind kind,
            MemorySource source,
            string text,
            DateTime created,
            DateTime lastUsed,
            int? importance,
            MemoryEmbedding embedding,
            UtteranceRange utterances)
        {
            Seq = seq >= 0 ? seq : throw new ArgumentOutOfRangeException(nameof(seq), seq, "番号は 0 以上にします。");
            PersonaId = personaId != Guid.Empty ? personaId : throw new ArgumentException("ID が空です。", nameof(personaId));
            Kind = RequireDefined(kind, nameof(kind));
            Source = RequirePairedSource(kind, RequireDefined(source, nameof(source)), nameof(source));
            Text = StorableText.RequireFilled(text, nameof(text));
            Created = RequireLocalTime(created, nameof(created));
            LastUsed = RequireLocalTime(lastUsed, nameof(lastUsed));
            Importance = importance.HasValue ? RequireImportance(importance.Value, nameof(importance)) : (int?)null;
            Embedding = embedding;
            Utterances = RequireUtterances(utterances, source, nameof(utterances));
        }

        /// <summary>足した順の番号。まだ保存していなければ 0。</summary>
        public long Seq { get; }

        /// <summary>どのキャラクターの記憶か。</summary>
        public Guid PersonaId { get; }

        /// <summary>種類。</summary>
        public MemoryKind Kind { get; }

        /// <summary>出どころ。</summary>
        public MemorySource Source { get; }

        /// <summary>記憶の文。空でも空白だけでもない。</summary>
        public string Text { get; }

        /// <summary>作った時刻。PC の現地の時刻で、秒までである。<see cref="DateTime.Kind"/> はいつも <see cref="DateTimeKind.Unspecified"/> である。</summary>
        public DateTime Created { get; }

        /// <summary>最後に使った時刻。PC の現地の時刻で、秒までである。作った時刻で始まる。</summary>
        public DateTime LastUsed { get; }

        /// <summary>重要度。1〜10 の整数。まだ付いていなければ null。</summary>
        public int? Importance { get; }

        /// <summary>埋め込み。まだなければ null。</summary>
        public MemoryEmbedding Embedding { get; }

        /// <summary>会話の記憶がまとめた発言の範囲。会話の記憶でなければ null。</summary>
        public UtteranceRange Utterances { get; }

        /// <summary>重要度を付けた記憶を返す。この記憶は変わらない。</summary>
        /// <param name="importance">付ける重要度。1〜10 の整数。</param>
        /// <exception cref="ArgumentOutOfRangeException">重要度が 1〜10 の外である。</exception>
        public MemoryRecord WithImportance(int importance)
        {
            return new MemoryRecord(Seq, PersonaId, Kind, Source, Text, Created, LastUsed, importance, Embedding, Utterances);
        }

        /// <summary>埋め込みを付けた記憶を返す。この記憶は変わらない。</summary>
        /// <param name="embedding">付ける埋め込み。</param>
        /// <exception cref="ArgumentNullException">埋め込みがない。</exception>
        public MemoryRecord WithEmbedding(MemoryEmbedding embedding)
        {
            if (embedding == null) throw new ArgumentNullException(nameof(embedding));

            return new MemoryRecord(Seq, PersonaId, Kind, Source, Text, Created, LastUsed, Importance, embedding, Utterances);
        }

        static T RequireDefined<T>(T value, string paramName) where T : Enum
        {
            return Enum.IsDefined(typeof(T), value)
                ? value
                : throw new ArgumentOutOfRangeException(paramName, value, "決まっている値ではありません。");
        }

        /// <summary>出どころの内省は、種類の内省と組みでだけ許す。</summary>
        /// <param name="kind">記憶の種類。</param>
        /// <param name="source">確かめる出どころ。</param>
        /// <param name="paramName">例外に入れる、引数の名前。</param>
        static MemorySource RequirePairedSource(MemoryKind kind, MemorySource source, string paramName)
        {
            return (kind == MemoryKind.Reflection) == (source == MemorySource.Reflection)
                ? source
                : throw new ArgumentException("種類と出どころは、両方とも内省にするか、両方とも内省以外にします。", paramName);
        }

        static DateTime RequireLocalTime(DateTime value, string paramName)
        {
            if (value.Kind == DateTimeKind.Utc) throw new ArgumentException("現地の時刻で渡してください。", paramName);

            return new DateTime(value.Ticks - value.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Unspecified);
        }

        static int RequireImportance(int value, string paramName)
        {
            return value >= LowestImportance && value <= HighestImportance
                ? value
                : throw new ArgumentOutOfRangeException(paramName, value, "重要度は 1〜10 の整数にします。");
        }

        /// <summary>発言の範囲は、会話の記憶にだけ許す。</summary>
        /// <param name="value">確かめる範囲。なければ null。</param>
        /// <param name="source">記憶の出どころ。</param>
        /// <param name="paramName">例外に入れる、引数の名前。</param>
        static UtteranceRange RequireUtterances(UtteranceRange value, MemorySource source, string paramName)
        {
            return value == null || source == MemorySource.Conversation
                ? value
                : throw new ArgumentException("発言の範囲は、会話の記憶にだけ付けられます。", paramName);
        }
    }
}
