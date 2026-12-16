using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Cysharp.Threading.Tasks;

namespace Hmcs.Actions.Host
{
    /// <summary>キャラクターにできる行動の登録簿。組み込みの行動も、拡張の行動も、ここに登録する。</summary>
    /// <remarks>
    /// どのメンバーもメインスレッドから呼ぶ。ほかのスレッドから呼ぶと <see cref="InvalidOperationException"/> になる。
    /// </remarks>
    public sealed class ActionRegistry
    {
        const string IdPattern = @"\A[a-z0-9][a-z0-9._-]{0,63}\z";

        readonly List<ActionDefinition> actions = new List<ActionDefinition>();
        readonly Dictionary<string, ActionDefinition> actionsById = new Dictionary<string, ActionDefinition>(StringComparer.Ordinal);
        readonly IReadOnlyList<ActionDefinition> all;

        /// <summary>空の登録簿を作る。</summary>
        public ActionRegistry()
        {
            all = actions.AsReadOnly();
        }

        /// <summary>登録した行動を、登録した順に並べたもの。あとから登録した行動も、ここに現れる。</summary>
        public IReadOnlyList<ActionDefinition> All
        {
            get
            {
                RequireMainThread();
                return all;
            }
        }

        /// <summary>行動を登録し、一覧の最後に足す。</summary>
        /// <remarks>同じ識別子は、先に登録したものが残る。組み込みの行動を先に登録すれば、あとの登録で置き換えられない。</remarks>
        /// <param name="action">登録する行動。</param>
        /// <exception cref="ArgumentNullException">行動がない。または、アセットが破棄されている。</exception>
        /// <exception cref="ArgumentException">識別子、表示名、説明のどれかが決まりに合わない。または、同じ識別子の行動が登録されている。</exception>
        public void Register(ActionDefinition action)
        {
            RequireMainThread();
            if (action == null) throw new ArgumentNullException(nameof(action));

            RequireId(action, nameof(action));
            RequireDisplayName(action, nameof(action));
            RequireDescription(action, nameof(action));
            RequireNewId(action, nameof(action));

            actionsById.Add(action.Id, action);
            actions.Add(action);
        }

        /// <summary>識別子で行動を探す。</summary>
        /// <param name="id">探す識別子。</param>
        /// <param name="action">見つかった行動。見つからなければ null。</param>
        /// <returns>見つかれば true。登録のない識別子と null は false で、エラーにしない。</returns>
        public bool TryFind(string id, out ActionDefinition action)
        {
            RequireMainThread();
            action = null;
            return id != null && actionsById.TryGetValue(id, out action);
        }

        static void RequireMainThread()
        {
            if (PlayerLoopHelper.IsMainThread) return;

            throw new InvalidOperationException("行動の登録簿は、メインスレッドから使ってください。");
        }

        static void RequireId(ActionDefinition action, string paramName)
        {
            if (action.Id != null && Regex.IsMatch(action.Id, IdPattern)) return;

            throw new ArgumentException(
                $"行動の識別子「{action.Id}」が決まりに合いません。英小文字、数字、-、_、. だけの 1〜64 文字で、英小文字か数字で始めてください。",
                paramName);
        }

        static void RequireDisplayName(ActionDefinition action, string paramName)
        {
            if (!string.IsNullOrWhiteSpace(action.DisplayName)) return;

            throw new ArgumentException($"行動「{action.Id}」の表示名が空です。", paramName);
        }

        static void RequireDescription(ActionDefinition action, string paramName)
        {
            if (!string.IsNullOrWhiteSpace(action.Description)) return;

            throw new ArgumentException($"行動「{action.Id}」の説明が空です。", paramName);
        }

        void RequireNewId(ActionDefinition action, string paramName)
        {
            if (!actionsById.ContainsKey(action.Id)) return;

            throw new ArgumentException($"識別子「{action.Id}」の行動は、すでに登録されています。", paramName);
        }
    }
}
