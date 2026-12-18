using System;
using System.Collections.Generic;
using System.Linq;

namespace Hmcs.Remembering
{
    /// <summary>記憶の文の埋め込みと、それを作ったモデルの名前。作ったあとは変わらない。</summary>
    /// <remarks>違うモデルや違う長さで作った埋め込みは、比べられない。</remarks>
    public sealed class MemoryEmbedding
    {
        /// <summary>数値の列とモデルの名前から作る。数値の列は写して持つ。</summary>
        /// <param name="vector">埋め込みの数値の列。空にはできない。</param>
        /// <param name="modelName">埋め込みを作ったモデルの名前。空や空白だけにはできない。</param>
        /// <exception cref="ArgumentException">
        /// 値が決まりに合わない。<see cref="ArgumentException.ParamName"/> が、合わない項目を示す。
        /// </exception>
        public MemoryEmbedding(IReadOnlyList<float> vector, string modelName)
        {
            Vector = CopyFilled(vector, nameof(vector));
            ModelName = StorableText.RequireFilled(modelName, nameof(modelName));
        }

        /// <summary>埋め込みの数値の列。空ではない。</summary>
        public IReadOnlyList<float> Vector { get; }

        /// <summary>埋め込みを作ったモデルの名前。空でも空白だけでもない。</summary>
        public string ModelName { get; }

        static IReadOnlyList<float> CopyFilled(IReadOnlyList<float> vector, string paramName)
        {
            if (vector == null) throw new ArgumentNullException(paramName);
            if (vector.Count == 0) throw new ArgumentException("数値が 1 つ以上要ります。", paramName);

            return Array.AsReadOnly(vector.ToArray());
        }
    }
}
