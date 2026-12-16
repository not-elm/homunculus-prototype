using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Hmcs.Mods.Editor
{
    /// <summary>MOD の宣言のインスペクターと、MOD の一覧のウィンドウが、共に使う欄とボタン。</summary>
    internal static class ModBuildControls
    {
        const string DialogTitle = "MOD のビルド";
        const string WindowsLabel = "Windows";
        const string MacLabel = "macOS";

        /// <summary>今、ビルドを始められるかどうか。再生中と、スクリプトのコンパイル中は、始められない。</summary>
        internal static bool CanBuildNow => !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling;

        /// <summary>出力先と、対象の OS の欄を出す。変えたら、作者ごとの設定に保存する。</summary>
        internal static void DrawSettings()
        {
            DrawOutputRoot();
            DrawTarget();
        }

        /// <summary>出力先と、アプリの MOD のフォルダーを開くボタンを、横に並べて出す。</summary>
        internal static void DrawFolderButtons()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("出力先を開く")) OpenFolder(ModBuildSettings.instance.OutputRoot);
                if (GUILayout.Button("アプリの MOD のフォルダーを開く")) OpenFolder(AppUserMods.Folder);
            }
        }

        /// <summary>フォルダーを、OS のファイルの画面で開く。なければ、先に作る。</summary>
        /// <param name="folder">開くフォルダー。</param>
        internal static void OpenFolder(string folder)
        {
            Directory.CreateDirectory(folder);
            // NOTE: RevealInFinder は、親のフォルダーを開いて、このフォルダーを選ぶだけである。中を見せたいので、フォルダーそのものを開く。
            EditorUtility.OpenWithDefaultApp(Path.GetFullPath(folder));
        }

        static void DrawOutputRoot()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel("出力先");
                EditorGUILayout.SelectableLabel(ModBuildSettings.instance.OutputRoot, GUILayout.Height(EditorGUIUtility.singleLineHeight));
                if (GUILayout.Button("選ぶ…", GUILayout.ExpandWidth(false))) ChooseOutputRoot();
            }
        }

        static void ChooseOutputRoot()
        {
            var folder = EditorUtility.OpenFolderPanel("MOD の出力先のフォルダー", ModBuildSettings.instance.OutputRoot, "");
            if (string.IsNullOrEmpty(folder)) return;

            if (!ModBuildSettings.instance.TrySetOutputRoot(folder, out var problem))
            {
                EditorUtility.DisplayDialog(DialogTitle, problem, "OK");
            }

            GUIUtility.ExitGUI();
        }

        static void DrawTarget()
        {
            var selectable = ModBuildSettings.SelectableTargets();
            if (selectable.Count == 0)
            {
                EditorGUILayout.HelpBox("このエディターには、Windows と macOS のどちらのビルドの部品も入っていません。", MessageType.Error);
                return;
            }

            var labels = selectable.Select(LabelOf).ToArray();
            var current = Mathf.Max(0, selectable.ToList().IndexOf(ModBuildSettings.instance.Target));
            var chosen = EditorGUILayout.Popup("対象の OS", current, labels);
            if (chosen != current) ModBuildSettings.instance.SetTarget(selectable[chosen]);
        }

        static string LabelOf(BuildTarget target)
        {
            return target == BuildTarget.StandaloneOSX ? MacLabel : WindowsLabel;
        }
    }
}
