using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace Hmcs.Llm.Ruri.Tests.Editor
{
    /// <summary>元のモデルで作った、参照の値の 1 件。</summary>
    internal sealed class RuriReference
    {
        const string FilePath = "Assets/Scripts/Llm/Ruri/Tests/Editor/Data/ruri-reference.json";

        RuriReference(JToken item)
        {
            IsQuery = (string)item["kind"] == "query";
            Text = (string)item["text"];
            Tokens = item["ids"].Select(value => (int)value).ToArray();
            Vector = item["vector"].Select(value => (float)value).ToArray();
        }

        /// <summary>問いとして変えたか。そうでなければ、記憶の文として変えた。</summary>
        internal bool IsQuery { get; }

        /// <summary>頭書きを付ける前の文。</summary>
        internal string Text { get; }

        /// <summary>頭書きを付けた文の、区切りの番号。</summary>
        internal int[] Tokens { get; }

        /// <summary>長さ 1 の埋め込み。</summary>
        internal float[] Vector { get; }

        /// <summary>参照の値をすべて読む。</summary>
        internal static RuriReference[] ReadAll()
        {
            return JArray.Parse(File.ReadAllText(FilePath)).Select(item => new RuriReference(item)).ToArray();
        }

        /// <summary>この文を変える口を選ぶ。</summary>
        /// <param name="embeddings">選ぶ元のモデル。</param>
        internal IEmbeddingModel SelectFrom(RuriEmbeddings embeddings)
        {
            return IsQuery ? embeddings.Queries : embeddings.Documents;
        }
    }
}
