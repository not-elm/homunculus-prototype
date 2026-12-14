using System;

namespace Hmcs.Memory
{
    /// <summary>保存する文の決まりを確かめる。</summary>
    internal static class StorableText
    {
        /// <summary>保存して読み戻しても変わらない文なら、そのまま返す。空でもよい。</summary>
        /// <param name="value">確かめる文。</param>
        /// <param name="paramName">例外に入れる、引数の名前。</param>
        /// <exception cref="ArgumentException">文が null か、保存できない文字を含んでいる。</exception>
        internal static string Require(string value, string paramName)
        {
            if (value == null) throw new ArgumentNullException(paramName);
            if (!CanBeStored(value)) throw new ArgumentException("保存できない文字を含んでいます。", paramName);

            return value;
        }

        /// <summary><see cref="Require"/> の決まりに合い、空でも空白だけでもない文なら、そのまま返す。</summary>
        /// <param name="value">確かめる文。</param>
        /// <param name="paramName">例外に入れる、引数の名前。</param>
        /// <exception cref="ArgumentException">文が null、空、空白だけのどれかか、保存できない文字を含んでいる。</exception>
        internal static string RequireFilled(string value, string paramName)
        {
            return !string.IsNullOrWhiteSpace(value)
                ? Require(value, paramName)
                : throw new ArgumentException("空にはできません。", paramName);
        }

        /// <summary>保存したときに、一部が消えたり、別の文字に変わったりしない文かを調べる。</summary>
        /// <remarks>NUL は、そこから後ろが消えることがある。片方だけのサロゲート（壊れた絵文字など）は、別の文字に変わる。</remarks>
        /// <param name="value">調べる文。</param>
        static bool CanBeStored(string value)
        {
            for (var i = 0; i < value.Length; i++)
            {
                if (value[i] == '\0') return false;
                if (!char.IsSurrogate(value[i])) continue;
                if (!char.IsSurrogatePair(value, i)) return false;

                i++;
            }

            return true;
        }
    }
}
