using System;
using UnityEditor;

namespace Hmcs.Mods.Editor
{
    /// <summary>MOD の宣言が、ビルドできる状態かどうかと、画面に出す知らせ。</summary>
    internal sealed class ModBuildState
    {
        const string NoActionsMessage = "行動のアセットが 1 つもありません。ビルドはできますが、アプリに足される行動はありません。"
            + "行動のアセットは、この宣言のアセットと同じフォルダーか、その下に置きます。";

        ModBuildState(MessageType level, string message, bool canBuild)
        {
            Level = level;
            Message = message;
            CanBuild = canBuild;
        }

        /// <summary>知らせの重さ。間違いはエラー、行動がないことは注意、ほかは情報である。</summary>
        internal MessageType Level { get; }

        /// <summary>画面に出す文。</summary>
        internal string Message { get; }

        /// <summary>ビルドの操作を選べるかどうか。</summary>
        internal bool CanBuild { get; }

        /// <summary>宣言を確かめて、状態を作る。</summary>
        /// <param name="mod">確かめる宣言。</param>
        internal static ModBuildState Of(ModDefinition mod)
        {
            if (mod == null) throw new ArgumentNullException(nameof(mod));

            var problems = ModBuilder.FindProblems(mod);
            if (problems.Count > 0) return new ModBuildState(MessageType.Error, string.Join("\n", problems), false);

            var actions = ModBuilder.FindActionAssets(mod).Count;
            return actions == 0
                ? new ModBuildState(MessageType.Warning, NoActionsMessage, true)
                : new ModBuildState(MessageType.Info, $"行動のアセットが {actions} 個入ります。", true);
        }
    }
}
