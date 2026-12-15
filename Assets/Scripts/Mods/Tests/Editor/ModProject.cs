using System;
using System.IO;
using Hmcs.Mods.Editor;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Hmcs.Mods.Tests.Editor
{
    /// <summary>テスト 1 つぶんの、MOD のソースを置く一時のフォルダーと、成果物の出力先。</summary>
    /// <remarks>ソースは <c>Assets</c> の下に、出力先はプロジェクトの <c>Temp</c> の下に作る。片付けで、どちらも消す。</remarks>
    internal sealed class ModProject : IDisposable
    {
        const string ExistingAssemblyPath = "Packages/com.notelm.homunculus.sdk/Runtime/Actions/Hmcs.Actions.asmdef";

        /// <summary>一時のフォルダーを作る。</summary>
        internal ModProject()
        {
            var name = "ModsTests_" + Guid.NewGuid().ToString("N").Substring(0, 8);
            AssetDatabase.CreateFolder("Assets", name);
            Root = "Assets/" + name;
            OutputRoot = Path.Combine("Temp", name);
        }

        /// <summary>ソースを置くフォルダー。プロジェクトから見たパスである。</summary>
        internal string Root { get; }

        /// <summary>成果物の出力先。まだ作っていない。</summary>
        internal string OutputRoot { get; }

        /// <summary>プロジェクトにある、アプリ向けにコンパイルされるアセンブリを 1 つ返す。</summary>
        internal static AssemblyDefinitionAsset ExistingAssembly()
        {
            return AssetDatabase.LoadAssetAtPath<AssemblyDefinitionAsset>(ExistingAssemblyPath);
        }

        /// <summary>MOD の宣言のアセットを作る。インスペクターで入れるのと同じように、値を入れる。</summary>
        /// <param name="folder"><see cref="Root"/> から見た、置き場所のフォルダー。</param>
        /// <param name="id">MOD の識別子。</param>
        /// <param name="assemblies">アセンブリの欄に入れるもの。null は、何も選んでいない欄になる。</param>
        internal ModDefinition CreateMod(string folder, string id, params AssemblyDefinitionAsset[] assemblies)
        {
            var mod = ScriptableObject.CreateInstance<ModDefinition>();
            var serialized = new SerializedObject(mod);
            serialized.FindProperty("id").stringValue = id;
            var slots = serialized.FindProperty("assemblies");
            slots.arraySize = assemblies.Length;
            for (var i = 0; i < assemblies.Length; i++) slots.GetArrayElementAtIndex(i).objectReferenceValue = assemblies[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(mod, $"{EnsureFolder(folder)}/mod.asset");
            return mod;
        }

        /// <summary>行動のアセットを作る。</summary>
        /// <param name="path"><see cref="Root"/> から見た、アセットのパス。拡張子は付けない。</param>
        /// <returns>作ったアセットの、プロジェクトから見たパス。</returns>
        internal string CreateAction(string path)
        {
            var folder = EnsureFolder(Path.GetDirectoryName(path)?.Replace('\\', '/') ?? "");
            var assetPath = $"{folder}/{Path.GetFileName(path)}.asset";
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<SampleAction>(), assetPath);
            return assetPath;
        }

        /// <summary>前にビルドした成果物のつもりのファイルを、出力先に置く。</summary>
        /// <param name="id">MOD の識別子。</param>
        /// <returns>置いたファイルのパス。</returns>
        internal string PlaceEarlierOutput(string id)
        {
            var folder = Path.Combine(OutputRoot, id);
            Directory.CreateDirectory(folder);
            var file = Path.Combine(folder, ModManifest.FileName);
            File.WriteAllText(file, "earlier");
            return file;
        }

        /// <summary>一時のフォルダーと出力先を、中身ごと消す。</summary>
        public void Dispose()
        {
            AssetDatabase.DeleteAsset(Root);
            if (Directory.Exists(OutputRoot)) Directory.Delete(OutputRoot, true);
        }

        string EnsureFolder(string folder)
        {
            var current = Root;
            foreach (var part in folder.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var next = $"{current}/{part}";
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, part);
                current = next;
            }

            return current;
        }
    }
}