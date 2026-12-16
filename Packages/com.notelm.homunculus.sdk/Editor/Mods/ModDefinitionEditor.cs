using UnityEditor;
using UnityEngine;

namespace Hmcs.Mods.Editor
{
    /// <summary>MOD の宣言のインスペクター。宣言の欄の下に、宣言の状態と、ビルドの操作を出す。</summary>
    [CustomEditor(typeof(ModDefinition))]
    [CanEditMultipleObjects]
    internal sealed class ModDefinitionEditor : UnityEditor.Editor
    {
        /// <summary>宣言の欄、宣言の状態、出力先と対象の OS、ビルドのボタン、フォルダーを開くボタンを、上から順に出す。</summary>
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();
            if (serializedObject.isEditingMultipleObjects)
            {
                EditorGUILayout.HelpBox("ビルドは、MOD の宣言を 1 つだけ選んで行います。まとめてビルドするときは、メニュー「Homunculus/MOD のビルド」を使います。", MessageType.Info);
                return;
            }

            var mod = (ModDefinition)target;
            var state = ModBuildState.Of(mod);
            EditorGUILayout.HelpBox(state.Message, state.Level);
            ModBuildControls.DrawSettings();
            using (new EditorGUI.DisabledScope(!state.CanBuild || !ModBuildControls.CanBuildNow))
            {
                DrawBuildButtons(AssetDatabase.GetAssetPath(mod));
            }

            ModBuildControls.DrawFolderButtons();
        }

        /// <summary>ビルドのボタンを出す。押されたら、インスペクターの描画が終わってから、ビルドする。</summary>
        /// <param name="modPath">宣言のアセットのパス。</param>
        static void DrawBuildButtons(string modPath)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                // NOTE: 描画の途中でビルドすると、Unity の描画の状態が壊れる。次の更新に回す。
                if (GUILayout.Button("ビルド")) EditorApplication.delayCall += () => Build(modPath);
                if (GUILayout.Button("ビルドしてアプリに入れる")) EditorApplication.delayCall += () => Install(modPath);
            }
        }

        static void Build(string modPath)
        {
            ModBuildRunner.TryBuild(modPath, ModBuildSettings.instance.OutputRoot, ModBuildSettings.instance.Target);
        }

        static void Install(string modPath)
        {
            ModBuildRunner.TryInstallAll(new[] { modPath });
        }
    }
}
