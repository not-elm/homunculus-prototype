using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Mods.Host;
using NUnit.Framework;

namespace Hmcs.Mods.Tests.Editor
{
    /// <summary>読み込みが、MOD のフォルダーを探し、壊れた MOD を、理由つきで飛ばすことを確かめる。</summary>
    /// <remarks>手で作ったファイルだけを使う。ビルドした MOD を読むテストは、プレイモードのテストにある。</remarks>
    public sealed class ModLoaderTests
    {
        const string Broken = "{ this is not json";

        ModFolders folders;
        ModLoader loader;

        /// <summary>テストごとに、一時のフォルダーを用意する。</summary>
        [SetUp]
        public void SetUp()
        {
            folders = new ModFolders();
            loader = new ModLoader();
        }

        /// <summary>一時のフォルダーを消す。</summary>
        [TearDown]
        public void TearDown()
        {
            folders.Dispose();
        }

        /// <summary>存在しないフォルダーを渡すと、MOD は 0 個で、エラーにはならない。</summary>
        [Test]
        public async Task LoadAllAsync_FolderMissing_LoadsNothingWithoutError()
        {
            var result = await loader.LoadAllAsync(folders.PathOf("no-such-folder"), CancellationToken.None);

            Assert.That(result.Mods, Is.Empty);
            Assert.That(result.Failures, Is.Empty);
        }

        /// <summary>宣言のファイルを持たないフォルダーは飛ばし、失敗としても知らせない。</summary>
        [Test]
        public async Task LoadAllAsync_FolderWithoutManifest_IsSkippedSilently()
        {
            folders.AddPlainFolder("notes");
            folders.AddMod("alpha", Broken);

            var result = await loader.LoadAllAsync(folders.Root, CancellationToken.None);

            Assert.That(result.Mods, Is.Empty);
            Assert.That(result.Failures.Select(failure => failure.Folder), Is.EqualTo(new[] { folders.PathOf("alpha") }));
        }

        /// <summary>フォルダーの名前の順に読む。失敗も、その順に知らせる。</summary>
        [Test]
        public async Task LoadAllAsync_TwoBrokenMods_ReportsFailuresInFolderNameOrder()
        {
            folders.AddMod("beta", Broken);
            folders.AddMod("alpha", Broken);

            var result = await loader.LoadAllAsync(folders.Root, CancellationToken.None);

            Assert.That(
                result.Failures.Select(failure => failure.Folder),
                Is.EqualTo(new[] { folders.PathOf("alpha"), folders.PathOf("beta") }));
        }

        /// <summary>宣言のファイルの中身が読めない MOD は、フォルダーと理由つきで、失敗として知らせる。</summary>
        [Test]
        public async Task LoadAllAsync_BrokenManifest_ReportsFolderAndReason()
        {
            folders.AddMod("alpha", Broken);

            var result = await loader.LoadAllAsync(folders.Root, CancellationToken.None);

            Assert.That(result.Mods, Is.Empty);
            Assert.That(result.Failures, Has.Count.EqualTo(1));
            Assert.That(result.Failures[0].Folder, Is.EqualTo(folders.PathOf("alpha")));
            Assert.That(result.Failures[0].Error, Is.InstanceOf<FormatException>());
        }

        /// <summary>宣言にある DLL のファイルがない MOD は読み込まず、足りない DLL の名前が分かる理由を知らせる。</summary>
        [Test]
        public async Task LoadAllAsync_AssemblyFileMissing_ReportsMissingDllName()
        {
            folders.AddMod("alpha", @"{""id"":""alpha"",""assemblies"":[""Alpha.Missing.dll""]}");

            var result = await loader.LoadAllAsync(folders.Root, CancellationToken.None);

            Assert.That(result.Mods, Is.Empty);
            Assert.That(result.Failures, Has.Count.EqualTo(1));
            Assert.That(result.Failures[0].Error, Is.InstanceOf<FileNotFoundException>());
            Assert.That(result.Failures[0].Error.Message, Does.Contain("Alpha.Missing.dll"));
        }

        /// <summary>今の OS 用のアセットをまとめたファイルがない MOD は読み込まず、失敗として知らせる。</summary>
        [Test]
        public async Task LoadAllAsync_AssetsFileMissing_IsReportedAsFailure()
        {
            folders.AddMod("alpha", @"{""id"":""alpha"",""assemblies"":[]}");

            var result = await loader.LoadAllAsync(folders.Root, CancellationToken.None);

            Assert.That(result.Mods, Is.Empty);
            Assert.That(result.Failures, Has.Count.EqualTo(1));
            Assert.That(result.Failures[0].Error, Is.InstanceOf<FileNotFoundException>());
            Assert.That(result.Failures[0].Error.Message, Does.Contain(ModManifest.AssetsFileName));
        }

        /// <summary>宣言の識別子がフォルダーの名前と違う MOD は読み込まず、失敗として知らせる。</summary>
        [Test]
        public async Task LoadAllAsync_IdDiffersFromFolderName_IsReportedAsFailure()
        {
            folders.AddMod("alpha", @"{""id"":""beta"",""assemblies"":[]}");

            var result = await loader.LoadAllAsync(folders.Root, CancellationToken.None);

            Assert.That(result.Mods, Is.Empty);
            Assert.That(result.Failures, Has.Count.EqualTo(1));
            Assert.That(result.Failures[0].Error, Is.InstanceOf<InvalidDataException>());
            Assert.That(result.Failures[0].Error.Message, Does.Contain("alpha").And.Contain("beta"));
        }

        /// <summary>すでに止めるよう伝えられていれば、取り消しとして終わる。</summary>
        [Test]
        public async Task LoadAllAsync_AlreadyCanceled_EndsAsCanceled()
        {
            folders.AddMod("alpha", Broken);
            using var stop = new CancellationTokenSource();
            stop.Cancel();

            Assert.That(await CatchAsync(() => loader.LoadAllAsync(folders.Root, stop.Token).AsTask()), Is.InstanceOf<OperationCanceledException>());
        }

        /// <summary>フォルダーを渡さない読み込みは断る。</summary>
        [Test]
        public async Task LoadAllAsync_NoFolder_IsRefused()
        {
            Assert.That(await CatchAsync(() => loader.LoadAllAsync((string)null, CancellationToken.None).AsTask()), Is.InstanceOf<ArgumentNullException>());
        }

        static async Task<Exception> CatchAsync(Func<Task> action)
        {
            try
            {
                await action();
                return null;
            }
            catch (Exception error)
            {
                return error;
            }
        }
    }
}