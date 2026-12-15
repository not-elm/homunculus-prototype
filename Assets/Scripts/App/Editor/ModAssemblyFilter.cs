using System;
using System.IO;
using System.Linq;
using Hmcs.Mods.Editor;
using UnityEditor;
using UnityEditor.Build;

namespace Hmcs.App.Editor
{
    /// <summary>MOD のアセンブリを、アプリ本体のビルドから外す。</summary>
    /// <remarks>
    /// MOD のソースは、このプロジェクトの中にあるので、何もしなければ、アプリ本体にもコンパイルされる。
    /// 外しておくと、アプリは、利用者の MOD と同じく、同梱した成果物の DLL から型を読む。
    /// </remarks>
    internal sealed class ModAssemblyFilter : IFilterBuildAssemblies
    {
        /// <inheritdoc />
        public int callbackOrder => 0;

        /// <inheritdoc />
        public string[] OnFilterAssemblies(BuildOptions buildOptions, string[] assemblies)
        {
            var modAssemblies = FindModAssemblyFileNames();
            return assemblies
                .Where(assembly => !modAssemblies.Contains(Path.GetFileName(assembly), StringComparer.OrdinalIgnoreCase))
                .ToArray();
        }

        static string[] FindModAssemblyFileNames()
        {
            return AssetDatabase.FindAssets("t:" + nameof(ModDefinition))
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<ModDefinition>)
                .SelectMany(mod => mod.AssemblyFileNames)
                .ToArray();
        }
    }
}