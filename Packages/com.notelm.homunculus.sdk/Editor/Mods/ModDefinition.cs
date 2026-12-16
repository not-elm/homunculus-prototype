using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditorInternal;
using UnityEngine;

namespace Hmcs.Mods.Editor
{
    /// <summary>MOD の宣言。識別子と、MOD に含めるコードのアセンブリを持つアセットである。</summary>
    /// <remarks>
    /// MOD の中身は、このアセットを置いたフォルダーと、その下のフォルダーにあるものである。
    /// ビルドは、インスペクターのボタンか、メニュー「Homunculus/MOD のビルド」の一覧から行う。
    /// スクリプトからは、<see cref="ModBuildRunner"/> を呼ぶ。
    /// </remarks>
    [CreateAssetMenu(fileName = "mod", menuName = "Homunculus/MOD")]
    public sealed class ModDefinition : ScriptableObject
    {
        const string AssemblyExtension = ".dll";

        [SerializeField] string id;
        [SerializeField] AssemblyDefinitionAsset[] assemblies;

        /// <summary>MOD の識別子。成果物のフォルダーの名前になる。</summary>
        /// <remarks>英小文字、数字、<c>-</c>、<c>_</c>、<c>.</c> だけの 1〜64 文字で、英小文字か数字で始める。</remarks>
        public string Id => id;

        /// <summary>MOD に含めるコードのアセンブリ。成果物に、この順で DLL を入れる。</summary>
        public IReadOnlyList<AssemblyDefinitionAsset> Assemblies => assemblies ?? Array.Empty<AssemblyDefinitionAsset>();

        /// <summary>成果物に入れる DLL のファイルの名前。<see cref="Assemblies"/> の順に並ぶ。</summary>
        /// <remarks>何も選んでいない欄は飛ばす。</remarks>
        public IReadOnlyList<string> AssemblyFileNames =>
            Assemblies.Where(assembly => assembly != null).Select(AssemblyFileName).ToArray();


        static string AssemblyFileName(AssemblyDefinitionAsset assembly)
        {
            return JsonUtility.FromJson<AssemblyDefinitionName>(assembly.text).Name + AssemblyExtension;
        }

        /// <summary>アセンブリの定義のファイルから、アセンブリの名前だけを読むための型。</summary>
        [Serializable]
        sealed class AssemblyDefinitionName
        {
            [SerializeField] string name;

            /// <summary>アセンブリの名前。</summary>
            internal string Name => name;
        }
    }
}
