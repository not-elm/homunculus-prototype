using System;

namespace Hmcs.Remembering
{
    /// <summary>保存する文の決まりを確かめる。SDK の <c>Hmcs.Memory</c> にある同じ名前の決まりと、同じ中身である。</summary>
    /// <remarks>SDK のものは SDK の内部にあり、アプリからは使えないので、写して持つ。片方を変えたら、もう片方も変える。</remarks>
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

        /// <summary>空でも空白だけでもなく、保存して読み戻しても変わらない文なら、そのまま返す。</summary>
        /// <param name="value">確かめる文。</param>
        /// <param name="paramName">例外に入れる、引数の名前。</param>
        /// <exception cref="ArgumentException">文が null、空、空白だけのどれかか、保存できない文字を含んでいる。</exception>
        internal static string RequireFilled(string value, string paramName)
        {
            if (value == null) throw new ArgumentNullException(paramName);
            if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException("空にはできません。", paramName);
            if (!CanBeStored(value)) throw new ArgumentException("保存できない文字を含んでいます。", paramName);

            return value;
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
