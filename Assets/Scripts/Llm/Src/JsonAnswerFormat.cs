using System;
using System.Text.RegularExpressions;

namespace Hmcs.Llm
{
    /// <summary>JSON の答えの形。</summary>
    public sealed class JsonAnswerFormat
    {
        const string NamePattern = @"\A[A-Za-z0-9_-]{1,64}\z";

        /// <summary>名前と JSON Schema から、答えの形を作る。</summary>
        /// <param name="name">形の名前。英数字と「_」と「-」だけを使い、64 文字以下にする。</param>
        /// <param name="schema">JSON Schema。いちばん外側はオブジェクトにする。</param>
        /// <exception cref="ArgumentException">
        /// 名前が決まりに合わないか、JSON Schema が null である。<see cref="ArgumentException.ParamName"/> が、合わない項目を示す。
        /// </exception>
        /// <remarks>どのオブジェクトも、すべての項目を必須にし、ほかの項目を認めない形にする。そうでないと、接続先が断ることがある。</remarks>
        public JsonAnswerFormat(string name, string schema)
        {
            Name = name != null && Regex.IsMatch(name, NamePattern)
                ? name
                : throw new ArgumentException("英数字と「_」と「-」だけの、64 文字以下の名前にしてください。", nameof(name));
            Schema = schema ?? throw new ArgumentNullException(nameof(schema));
        }

        /// <summary>形の名前。</summary>
        public string Name { get; }

        /// <summary>JSON Schema。</summary>
        public string Schema { get; }
    }
}
