using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Mods.Host;
using NUnit.Framework;

namespace Hmcs.Mods.Tests.Editor
{
    /// <summary>読み込みが、複数のフォルダーを渡した順に読み、識別子が重なる MOD を、先のものだけにすることを確かめる。</summary>
    /// <remarks>手で作ったファイルだけを使う。どの MOD も、宣言のファイルが壊れているので、読み込みは失敗として返る。</remarks>
    public sealed class ModLoaderFoldersTests
    {
        const string Broken = "{ this is not json";

        ModFolders bundled;
        ModFolders user;
        ModLoader loader;

        /// <summary>テストごとに、先に読むフォルダーと、あとに読むフォルダーを用意する。</summary>
        [SetUp]
        public void SetUp()
        {
            bundled = new ModFolders();
            user = new ModFolders();
            loader = new ModLoader();
        }

        /// <summary>一時のフォルダーを消す。</summary>
        [TearDown]
        public void TearDown()
        {
            bundled.Dispose();
            user.Dispose();
        }

        /// <summary>フォルダーを渡した順に読む。フォルダーをまたいで、名前の順に並べ直さない。</summary>
        [Test]
        public async Task LoadAllAsync_TwoFolders_ReadsInGivenOrder()
        {
            bundled.AddMod("beta", Broken);
            user.AddMod("alpha", Broken);

            var result = await loader.LoadAllAsync(new[] { bundled.Root, user.Root }, CancellationToken.None);

            Assert.That(
                result.Failures.Select(failure => failure.Folder),
                Is.EqualTo(new[] { bundled.PathOf("beta"), user.PathOf("alpha") }));
        }

        /// <summary>先のフォルダーと識別子が重なる MOD は、宣言のファイルも読まずに、重なりを理由に、失敗として返す。</summary>
        /// <remarks>先のものが壊れていても、あとのものは、代わりにならない。</remarks>
        [Test]
        public async Task LoadAllAsync_SameIdInLaterFolder_IsNotReadAndReportsOverlap()
        {
            bundled.AddMod("sample", Broken);
            user.AddMod("sample", Broken);

            var result = await loader.LoadAllAsync(new[] { bundled.Root, user.Root }, CancellationToken.None);

            Assert.That(result.Mods, Is.Empty);
            Assert.That(
                result.Failures.Select(failure => failure.Folder),
                Is.EqualTo(new[] { bundled.PathOf("sample"), user.PathOf("sample") }));
            Assert.That(result.Failures[0].Error, Is.InstanceOf<FormatException>());
            Assert.That(result.Failures[1].Error, Is.InstanceOf<InvalidDataException>());
            Assert.That(result.Failures[1].Error.Message, Does.Contain("sample").And.Contain(bundled.PathOf("sample")));
        }

        /// <summary>識別子の重なりは、大文字と小文字を区別せずに見る。</summary>
        [Test]
        public async Task LoadAllAsync_SameIdInDifferentCase_IsTreatedAsOverlap()
        {
            bundled.AddMod("sample", Broken);
            user.AddMod("Sample", Broken);

            var result = await loader.LoadAllAsync(new[] { bundled.Root, user.Root }, CancellationToken.None);

            Assert.That(result.Failures[1].Error, Is.InstanceOf<InvalidDataException>());
        }

        /// <summary>1 つ目のフォルダーがなくても、2 つ目のフォルダーを読む。</summary>
        [Test]
        public async Task LoadAllAsync_FirstFolderMissing_StillReadsSecond()
        {
            user.AddMod("alpha", Broken);

            var result = await loader.LoadAllAsync(new[] { bundled.PathOf("no-such-folder"), user.Root }, CancellationToken.None);

            Assert.That(result.Failures.Select(failure => failure.Folder), Is.EqualTo(new[] { user.PathOf("alpha") }));
        }

        /// <summary>フォルダーを 1 つも渡さなければ、何も読まず、エラーにもならない。</summary>
        [Test]
        public async Task LoadAllAsync_NoFolders_LoadsNothing()
        {
            var result = await loader.LoadAllAsync(Array.Empty<string>(), CancellationToken.None);

            Assert.That(result.Mods, Is.Empty);
            Assert.That(result.Failures, Is.Empty);
        }

        /// <summary>フォルダーの並びを渡さない読み込みと、並びに null がある読み込みは断る。</summary>
        [Test]
        public async Task LoadAllAsync_NoListOrNullFolder_IsRefused()
        {
            Assert.That(
                await CatchAsync(() => loader.LoadAllAsync((IReadOnlyList<string>)null, CancellationToken.None).AsTask()),
                Is.InstanceOf<ArgumentNullException>());
            Assert.That(
                await CatchAsync(() => loader.LoadAllAsync(new[] { bundled.Root, null }, CancellationToken.None).AsTask()),
                Is.InstanceOf<ArgumentException>());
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
