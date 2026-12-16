using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Hmcs.Actions
{
    /// <summary>キャラクターの行動。識別子、表示名、説明を持つアセットで、することは、継いだ型に書く。</summary>
    /// <remarks>
    /// 1 つのアセットを、何度も実行する。実行のたびに変わる値は、フィールドではなく、
    /// <see cref="RunAsync"/> の中のローカル変数に置く。
    /// </remarks>
    public abstract class ActionDefinition : ScriptableObject
    {
        [SerializeField] string id;
        [SerializeField] string displayName;
        [SerializeField] [TextArea] string description;

        /// <summary>ほかの行動と区別するための識別子。</summary>
        /// <remarks>英小文字、数字、<c>-</c>、<c>_</c>、<c>.</c> だけの 1〜64 文字で、英小文字か数字で始める。</remarks>
        public string Id => id;

        /// <summary>利用者に見せる名前。計画の画面の「ログ」に、行動を始めたことと終えたことの見出しとして出る。</summary>
        /// <remarks>
        /// 空にはできない。null、空、空白だけの行動は、登録で断られる。
        /// 表示名の項目がない版の SDK（0.5.0 まで）でビルドした行動は、null として読まれる。
        /// </remarks>
        public string DisplayName => displayName;

        /// <summary>キャラクターにできることとして、AI に見せる説明。1 つの文で書く。</summary>
        public string Description => description;

        /// <summary>行動をする。自分で終わるなら、そこで返る。</summary>
        /// <remarks>
        /// メインスレッドで呼ばれる。時間のかかることは、メインスレッドを止めずに、待つ形で書く。
        /// 取り消されたら、片付けて、<see cref="OperationCanceledException"/> で終わるか、そのまま返る。
        /// 持ち時間が来たときも、取り消しとして伝わる。
        /// </remarks>
        /// <param name="context">アプリが渡すもの。この実行の間だけ使う。</param>
        /// <param name="cancellationToken">取り消しの合図。持ち時間が来たときにも、取り消される。</param>
        public abstract UniTask RunAsync(IActionContext context, CancellationToken cancellationToken);
    }
}
