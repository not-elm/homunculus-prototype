using System;
using System.Buffers.Binary;
using System.Globalization;
using System.IO;
using Hmcs.Remembering;
using SQLite;

namespace Hmcs.Memory.Sqlite
{
    /// <summary>
    /// memories 表の 1 行から、ペルソナの ID を除いたもの。どのプロパティにも <see cref="ColumnAttribute"/> を付ける。
    /// 付けないと、ビルドのときに、使われていないコードとして削られることがある。
    /// </summary>
    internal sealed class MemoryRow
    {
        /// <summary>chat_utterances 表の時刻と同じ書き方。文字の順が、時刻の順になる。</summary>
        const string TimeFormat = "yyyy-MM-dd'T'HH:mm:ss";

        /// <summary>埋め込みの数値 1 つの大きさ。32 ビットの浮動小数である。</summary>
        const int BytesPerValue = 4;

        /// <summary>足した順の番号。</summary>
        [Column("seq")]
        public long Seq { get; set; }

        /// <summary>種類。</summary>
        [Column("kind")]
        public string Kind { get; set; }

        /// <summary>出どころ。</summary>
        [Column("source")]
        public string Source { get; set; }

        /// <summary>記憶の文。</summary>
        [Column("text")]
        public string Text { get; set; }

        /// <summary>作った時刻。</summary>
        [Column("created")]
        public string Created { get; set; }

        /// <summary>最後に使った時刻。</summary>
        [Column("last_used")]
        public string LastUsed { get; set; }

        /// <summary>重要度。まだ付いていなければ null。</summary>
        [Column("importance")]
        public int? Importance { get; set; }

        /// <summary>埋め込み。32 ビットの浮動小数を、リトルエンディアンで並べたもの。まだなければ null。</summary>
        [Column("embedding")]
        public byte[] Embedding { get; set; }

        /// <summary>埋め込みを作ったモデルの名前。埋め込みがなければ null。</summary>
        [Column("embedding_model")]
        public string EmbeddingModel { get; set; }

        /// <summary>会話の記憶がまとめた、最初の発言の番号。会話の記憶でなければ null。</summary>
        [Column("first_utterance_seq")]
        public long? FirstUtteranceSeq { get; set; }

        /// <summary>会話の記憶がまとめた、最後の発言の番号。会話の記憶でなければ null。</summary>
        [Column("last_utterance_seq")]
        public long? LastUtteranceSeq { get; set; }

        /// <summary>種類を、表に入れる文字列にする。</summary>
        /// <param name="kind">文字列にする種類。</param>
        internal static string ToText(MemoryKind kind)
        {
            return kind switch
            {
                MemoryKind.Observation => "observation",
                MemoryKind.Thought => "thought",
                MemoryKind.Reflection => "reflection",
                _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
            };
        }

        /// <summary>出どころを、表に入れる文字列にする。</summary>
        /// <param name="source">文字列にする出どころ。</param>
        internal static string ToText(MemorySource source)
        {
            return source switch
            {
                MemorySource.Action => "action",
                MemorySource.Conversation => "conversation",
                MemorySource.Reflection => "reflection",
                _ => throw new ArgumentOutOfRangeException(nameof(source), source, null)
            };
        }

        /// <summary>時刻を、表に入れる文字列にする。</summary>
        /// <param name="time">文字列にする時刻。</param>
        internal static string ToTimeText(DateTime time)
        {
            return time.ToString(TimeFormat, CultureInfo.InvariantCulture);
        }

        /// <summary>埋め込みを、表に入れるバイトの並びにする。32 ビットの浮動小数を、リトルエンディアンで並べる。</summary>
        /// <param name="embedding">バイトの並びにする埋め込み。なければ null。</param>
        /// <returns>バイトの並び。埋め込みがなければ null。</returns>
        internal static byte[] ToBlob(MemoryEmbedding embedding)
        {
            if (embedding == null) return null;

            var blob = new byte[embedding.Vector.Count * BytesPerValue];
            for (var i = 0; i < embedding.Vector.Count; i++)
            {
                BinaryPrimitives.WriteInt32LittleEndian(
                    blob.AsSpan(i * BytesPerValue), BitConverter.SingleToInt32Bits(embedding.Vector[i]));
            }

            return blob;
        }

        /// <summary>この行を記憶にする。</summary>
        /// <param name="personaId">どのキャラクターの記憶か。</param>
        /// <exception cref="IOException">値が記憶の決まりに合わない。ほかのツールで書き換えられたときに起きる。</exception>
        internal MemoryRecord ToRecord(Guid personaId)
        {
            try
            {
                return new MemoryRecord(
                    Seq, personaId, ParseKind(Kind), ParseSource(Source), Text, ParseTime(Created), ParseTime(LastUsed),
                    Importance, ParseEmbedding(), ParseUtterances());
            }
            catch (Exception error) when (error is ArgumentException or FormatException)
            {
                throw new IOException($"保存されている記憶を読めませんでした: {error.Message}", error);
            }
        }

        static MemoryKind ParseKind(string text)
        {
            return text switch
            {
                "observation" => MemoryKind.Observation,
                "thought" => MemoryKind.Thought,
                "reflection" => MemoryKind.Reflection,
                _ => throw new FormatException($"種類 '{text}' は、決まっている値ではありません。")
            };
        }

        static MemorySource ParseSource(string text)
        {
            return text switch
            {
                "action" => MemorySource.Action,
                "conversation" => MemorySource.Conversation,
                "reflection" => MemorySource.Reflection,
                _ => throw new FormatException($"出どころ '{text}' は、決まっている値ではありません。")
            };
        }

        /// <summary>表に入っている時刻の文字列を、時刻にする。</summary>
        /// <param name="text">読む文字列。</param>
        /// <exception cref="FormatException">文字列が、表の時刻の書き方に合わない。</exception>
        internal static DateTime ParseTime(string text)
        {
            return DateTime.ParseExact(text, TimeFormat, CultureInfo.InvariantCulture);
        }

        /// <summary>埋め込みの列と、モデルの名前の列から、埋め込みを作る。どちらもなければ null。</summary>
        /// <exception cref="FormatException">片方だけがあるか、バイトの数が、数値の大きさで割り切れない。</exception>
        MemoryEmbedding ParseEmbedding()
        {
            if (Embedding == null && EmbeddingModel == null) return null;
            if (Embedding == null || Embedding.Length % BytesPerValue != 0)
            {
                throw new FormatException("埋め込みのバイトの数が、32 ビットの浮動小数の並びになっていません。");
            }

            var vector = new float[Embedding.Length / BytesPerValue];
            for (var i = 0; i < vector.Length; i++)
            {
                vector[i] = BitConverter.Int32BitsToSingle(
                    BinaryPrimitives.ReadInt32LittleEndian(Embedding.AsSpan(i * BytesPerValue)));
            }

            return new MemoryEmbedding(vector, EmbeddingModel);
        }

        /// <summary>まとめた発言の範囲を作る。どちらの番号もなければ null。</summary>
        /// <exception cref="FormatException">片方の番号だけがある。</exception>
        UtteranceRange ParseUtterances()
        {
            if (FirstUtteranceSeq == null && LastUtteranceSeq == null) return null;
            if (FirstUtteranceSeq == null || LastUtteranceSeq == null)
            {
                throw new FormatException("まとめた発言の範囲の、片方の番号がありません。");
            }

            return new UtteranceRange(FirstUtteranceSeq.Value, LastUtteranceSeq.Value);
        }
    }
}
