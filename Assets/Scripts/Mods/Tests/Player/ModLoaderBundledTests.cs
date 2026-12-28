using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Hmcs.Actions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Assemblies;

namespace Hmcs.Mods.Tests.Player
{
    /// <summary>読み込みが、ビルドした MOD から、MOD で定義した型の行動を取り出すことを確かめる。</summary>
    /// <remarks>同梱する組み込みの MOD を、ビルドした MOD の見本として読む。</remarks>
    public sealed class ModLoaderBundledTests
    {
        const string EatTypeName = "Hmcs.Mods.BuiltIn.EatAction";
        const string ThinkTypeName = "Hmcs.Mods.BuiltIn.ThinkAction";

        /// <summary>ビルドした MOD を 1 つ置いたフォルダーを読むと、その MOD が読み込まれる。</summary>
        [Test]
        public async Task LoadAllAsync_FolderWithOneBuiltMod_LoadsIt()
        {
            using var loaded = await BundledMods.LoadAsync();

            Assert.That(loaded.Result.Failures.Select(failure => failure.Error), Is.Empty);
            Assert.That(loaded.Result.Mods.Select(mod => mod.Manifest.Id), Is.EqualTo(new[] { BundledMods.BuiltInId }));
        }

        /// <summary>読み込んだ MOD から、識別子と、中の行動を得られる。</summary>
        [Test]
        public async Task LoadAllAsync_ModWithTwoActions_GivesIdAndActions()
        {
            using var loaded = await BundledMods.LoadAsync();

            var mod = loaded.Result.Mods.Single();

            Assert.That(mod.Manifest.Id, Is.EqualTo(BundledMods.BuiltInId));
            Assert.That(mod.Actions.Select(action => action.Id), Is.EquivalentTo(new[] { "eat", "think" }));
        }

        /// <summary>行動は、MOD のアセンブリで定義した型のまま読み込まれ、識別子と、表示名と、1 つの文の説明を読める。</summary>
        [Test]
        public async Task LoadAllAsync_ActionDefinedInMod_KeepsTypeIdDisplayNameAndDescription()
        {
            using var loaded = await BundledMods.LoadAsync();

            AssertDefinedInMod(loaded.Eat, EatTypeName, "ご飯を食べる");
            AssertDefinedInMod(loaded.Think, ThinkTypeName, "考えごとをする");
        }

        static void AssertDefinedInMod(ActionDefinition action, string typeName, string displayName)
        {
            Assert.That(action.GetType().FullName, Is.EqualTo(typeName));
            Assert.That(action.GetType().Assembly.GetName().Name, Is.EqualTo(BundledMods.BuiltInAssemblyName));
            Assert.That(action.DisplayName, Is.EqualTo(displayName));
            Assert.That(action.Description, Does.EndWith("。").And.Not.Contain("\n"));
            Assert.That(action.Description.Count(letter => letter == '。'), Is.EqualTo(1));
        }

        /// <summary>片付けてから、同じフォルダーをもう一度読み込むと、2 回目も、同じ MOD と行動が読み込まれる。</summary>
        [Test]
        public async Task Dispose_ThenLoadAgain_LoadsSameModAndActions()
        {
            using (var first = await BundledMods.LoadAsync())
            {
                Assert.That(first.Eat.Id, Is.EqualTo("eat"));
            }

            using var second = await BundledMods.LoadAsync();

            Assert.That(second.Result.Failures.Select(failure => failure.Error), Is.Empty);
            Assert.That(second.Result.Mods.Select(mod => mod.Manifest.Id), Is.EqualTo(new[] { BundledMods.BuiltInId }));
            Assert.That(second.Eat.GetType().FullName, Is.EqualTo(EatTypeName));
        }

        /// <summary>宣言のファイルが壊れた MOD と、正しい MOD が並んでいると、正しい MOD は読み込まれ、壊れた MOD は失敗として知らされる。</summary>
        [Test]
        public async Task LoadAllAsync_BrokenModBesideGoodMod_LoadsGoodAndReportsBroken()
        {
            using (await BundledMods.LoadAsync())
            {
                // NOTE: プレイヤーでは、MOD の DLL を、同梱の場所から先に読んでおく。写しの場所から読むと、ほかのテストが見る DLL の場所が変わる。
            }

            var root = Path.Combine(Application.temporaryCachePath, "ModLoaderBundledTests");
            try
            {
                CopyFolder(BundledMods.BuiltInFolder, Path.Combine(root, BundledMods.BuiltInId));
                Directory.CreateDirectory(Path.Combine(root, "broken"));
                File.WriteAllText(Path.Combine(root, "broken", ModManifest.FileName), "{ this is not json");

                using var loaded = await BundledMods.LoadAsync(root);

                Assert.That(loaded.Result.Mods.Select(mod => mod.Manifest.Id), Is.EqualTo(new[] { BundledMods.BuiltInId }));
                Assert.That(loaded.Result.Failures.Select(failure => failure.Folder), Is.EqualTo(new[] { Path.Combine(root, "broken") }));
                Assert.That(loaded.Eat.Id, Is.EqualTo("eat"));
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        /// <summary>同梱のフォルダーと、同じ識別子の MOD を置いたフォルダーを、続けて渡すと、同梱の MOD だけが読み込まれ、あとのものは、識別子の重なりとして知らされる。</summary>
        [Test]
        public async Task LoadAllAsync_SameIdInLaterFolder_LoadsBundledOnlyAndReportsOverlap()
        {
            var root = Path.Combine(Application.temporaryCachePath, "ModLoaderBundledTests.Later");
            try
            {
                CopyFolder(BundledMods.BuiltInFolder, Path.Combine(root, BundledMods.BuiltInId));

                using var loaded = await BundledMods.LoadAsync(new[] { BundledMods.Root, root });

                var mod = loaded.Result.Mods.Single();
                var failure = loaded.Result.Failures.Single();
                Assert.That(mod.Manifest.Id, Is.EqualTo(BundledMods.BuiltInId));
                Assert.That(Path.GetFullPath(mod.Folder), Is.EqualTo(Path.GetFullPath(BundledMods.BuiltInFolder)));
                Assert.That(failure.Folder, Is.EqualTo(Path.Combine(root, BundledMods.BuiltInId)));
                Assert.That(failure.Error, Is.InstanceOf<InvalidDataException>());
                Assert.That(loaded.Eat.Id, Is.EqualTo("eat"));
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

#if UNITY_EDITOR
        /// <summary>MOD の DLL と同じ名前のアセンブリが、すでに読まれていれば、DLL は読み直されず、すでにあるアセンブリの型で行動が読み込まれる。</summary>
        /// <remarks>エディターでは、MOD のアセンブリがいつも読まれている。</remarks>
        [Test]
        public async Task LoadAllAsync_AssemblyAlreadyLoaded_UsesLoadedAssembly()
        {
            var before = CurrentAssemblies.GetLoadedAssemblies()
                .Where(assembly => assembly.GetName().Name == BundledMods.BuiltInAssemblyName)
                .ToArray();
            Assert.That(before, Has.Length.EqualTo(1), "エディターに、MOD のアセンブリが読まれていません。");

            using var loaded = await BundledMods.LoadAsync();

            var after = CurrentAssemblies.GetLoadedAssemblies()
                .Where(assembly => assembly.GetName().Name == BundledMods.BuiltInAssemblyName)
                .ToArray();
            Assert.That(after, Is.EqualTo(before));
            Assert.That(loaded.Eat.GetType().Assembly, Is.SameAs(before[0]));
        }
#else
        /// <summary>アセンブリがまだ読まれていないアプリでは、行動のコードは、同梱した成果物の DLL から読まれる。</summary>
        [Test]
        public async Task LoadAllAsync_AssemblyNotInApp_LoadsCodeFromBundledDll()
        {
            using var loaded = await BundledMods.LoadAsync();

            var codePath = loaded.Eat.GetType().Assembly.GetLoadedAssemblyPath();

            var bundled = Path.Combine(BundledMods.BuiltInFolder, BundledMods.BuiltInAssemblyName + ".dll");
            Assert.That(Path.GetFullPath(codePath), Is.EqualTo(Path.GetFullPath(bundled)).IgnoreCase);
        }
#endif

        static void CopyFolder(string source, string destination)
        {
            Directory.CreateDirectory(destination);
            foreach (var file in Directory.GetFiles(source)) File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), true);
            foreach (var folder in Directory.GetDirectories(source)) CopyFolder(folder, Path.Combine(destination, Path.GetFileName(folder)));
        }
    }
}