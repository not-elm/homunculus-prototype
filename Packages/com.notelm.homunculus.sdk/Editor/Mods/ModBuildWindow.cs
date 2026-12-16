using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Hmcs.Mods.Editor
{
    /// <summary>プロジェクトにある MOD の一覧のウィンドウ。選んだ MOD を、まとめてビルドするか、アプリに入れる。</summary>
    internal sealed class ModBuildWindow : EditorWindow
    {
        const string MenuPath = "Homunculus/MOD のビルド";
        const string Title = "MOD のビルド";
        const string NoModsMessage = "このプロジェクトには、MOD の宣言のアセットがありません。"
            + "プロジェクトのウィンドウで、メニュー「Assets → Create → Homunculus → MOD」から作れます。";
        const float IdWidth = 140f;

        static readonly Vector2 SmallestSize = new Vector2(420f, 240f);

        [SerializeField] List<string> uncheckedGuids = new List<string>();

        IReadOnlyList<string> modPaths = Array.Empty<string>();
        Vector2 scroll;

        void OnEnable()
        {
            titleContent = new GUIContent(Title);
            minSize = SmallestSize;
            Refresh();
            EditorApplication.projectChanged += Refresh;
        }

        void OnDisable()
        {
            EditorApplication.projectChanged -= Refresh;
        }

        void OnGUI()
        {
            if (modPaths.Count == 0)
            {
                EditorGUILayout.HelpBox(NoModsMessage, MessageType.Info);
            }
            else
            {
                DrawMods();
            }

            EditorGUILayout.Space();
            ModBuildControls.DrawSettings();
            using (new EditorGUI.DisabledScope(CheckedPaths().Length == 0 || !ModBuildControls.CanBuildNow))
            {
                DrawBuildButtons();
            }

            ModBuildControls.DrawFolderButtons();
        }

        [MenuItem(MenuPath)]
        static void Open()
        {
            GetWindow<ModBuildWindow>();
        }

        void Refresh()
        {
            modPaths = ModBuildRunner.FindModPaths();
            Repaint();
        }

        void DrawMods()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (var path in modPaths) DrawMod(path);
            EditorGUILayout.EndScrollView();
        }

        /// <summary>MOD を 1 行で出す。チェック、識別子、アセットのパス、その下に、宣言の状態を出す。</summary>
        /// <param name="path">宣言のアセットのパス。</param>
        void DrawMod(string path)
        {
            var mod = AssetDatabase.LoadAssetAtPath<ModDefinition>(path);
            if (mod == null) return;

            var guid = AssetDatabase.AssetPathToGUID(path);
            using (new EditorGUILayout.HorizontalScope())
            {
                SetChecked(guid, EditorGUILayout.Toggle(!uncheckedGuids.Contains(guid), GUILayout.Width(EditorGUIUtility.singleLineHeight)));
                EditorGUILayout.LabelField(mod.Id, EditorStyles.boldLabel, GUILayout.Width(IdWidth));
                // NOTE: 幅の下限を 0 にしないと、長いパスが行を広げて、横のスクロールが出る。
                if (GUILayout.Button(new GUIContent(path, path), EditorStyles.linkLabel, GUILayout.MinWidth(0f))) EditorGUIUtility.PingObject(mod);
            }

            var state = ModBuildState.Of(mod);
            EditorGUILayout.HelpBox(state.Message, state.Level);
        }

        void SetChecked(string guid, bool isChecked)
        {
            if (isChecked)
            {
                uncheckedGuids.Remove(guid);
            }
            else if (!uncheckedGuids.Contains(guid))
            {
                uncheckedGuids.Add(guid);
            }
        }

        /// <summary>ビルドのボタンを出す。押されたら、ウィンドウの描画が終わってから、チェックのある MOD をビルドする。</summary>
        void DrawBuildButtons()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                // NOTE: 描画の途中でビルドすると、Unity の描画の状態が壊れる。次の更新に回す。
                if (GUILayout.Button("選んだものをビルド")) EditorApplication.delayCall += BuildChecked;
                if (GUILayout.Button("選んだものをアプリに入れる")) EditorApplication.delayCall += InstallChecked;
            }
        }

        void BuildChecked()
        {
            ModBuildRunner.TryBuildAll(CheckedPaths(), ModBuildSettings.instance.OutputRoot, ModBuildSettings.instance.Target);
        }

        void InstallChecked()
        {
            ModBuildRunner.TryInstallAll(CheckedPaths());
        }

        string[] CheckedPaths()
        {
            return modPaths.Where(path => !uncheckedGuids.Contains(AssetDatabase.AssetPathToGUID(path))).ToArray();
        }
    }
}
