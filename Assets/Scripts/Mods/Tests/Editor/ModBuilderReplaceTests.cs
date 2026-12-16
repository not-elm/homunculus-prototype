using System;
using System.IO;
using System.Linq;
using Hmcs.Mods.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Hmcs.Mods.Tests.Editor
{
    /// <summary>ビルドが、出力先の前の成果物を、欠けさせずに入れ替えることを確かめる。</summary>
    public sealed class ModBuilderReplaceTests
    {
        const string EarlierFileName = "earlier.txt";
        const string NewFileName = "new.txt";

        ModFolders folders;

        /// <summary>テストごとに、一時のフォルダーを用意する。</summary>
        [SetUp]
        public void SetUp()
        {
            folders = new ModFolders();
        }

        /// <summary>一時のフォルダーを消す。</summary>
        [TearDown]
        public void TearDown()
        {
            folders.Dispose();
        }

        /// <summary>前の成果物がなければ、新しい成果物を置く。出力先のフォルダーは、なければ作る。</summary>
        [Test]
        public void ReplaceOutput_NoEarlierOutput_PlacesNew()
        {
            var destination = Path.Combine(folders.PathOf("out"), "sample");

            ModBuilder.ReplaceOutput(StageNewOutput(), destination);

            Assert.That(FileNamesUnder(destination), Is.EqualTo(new[] { NewFileName }));
        }

        /// <summary>前の成果物は、中身ごと新しいものに替わり、出力先に、ほかのフォルダーは残らない。</summary>
        [Test]
        public void ReplaceOutput_EarlierOutput_IsReplacedAndLeavesNothingElse()
        {
            var destination = PlaceEarlierOutput();

            ModBuilder.ReplaceOutput(StageNewOutput(), destination);

            Assert.That(FileNamesUnder(destination), Is.EqualTo(new[] { NewFileName }));
            Assert.That(Directory.GetDirectories(folders.PathOf("out")).Select(Path.GetFileName), Is.EqualTo(new[] { "sample" }));
        }

        /// <summary>ほかのプログラムが、前の成果物のファイルを開いている間は断り、前の成果物を、欠けさせずに残す。</summary>
        [Test]
        public void ReplaceOutput_EarlierFileHeldOpen_IsRefusedAndKeepsEverything()
        {
            Assume.That(Application.platform, Is.EqualTo(RuntimePlatform.WindowsEditor), "ファイルを開いたままだと入れ替えられないのは、Windows である。");
            var destination = PlaceEarlierOutput();
            var staged = StageNewOutput();

            using (new FileStream(Path.Combine(destination, EarlierFileName), FileMode.Open, FileAccess.Read, FileShare.None))
            {
                var error = Assert.Throws<InvalidOperationException>(() => ModBuilder.ReplaceOutput(staged, destination));
                Assert.That(error.Message, Does.Contain("開いています"));
            }

            Assert.That(FileNamesUnder(destination), Is.EqualTo(new[] { EarlierFileName, "nested.txt" }));
            Assert.That(Directory.GetDirectories(folders.PathOf("out")).Select(Path.GetFileName), Is.EqualTo(new[] { "sample" }));
        }

        /// <summary>断られたあと、開いていたファイルを閉じてやり直すと、入れ替わる。</summary>
        [Test]
        public void ReplaceOutput_HeldThenReleased_Replaces()
        {
            Assume.That(Application.platform, Is.EqualTo(RuntimePlatform.WindowsEditor), "ファイルを開いたままだと入れ替えられないのは、Windows である。");
            var destination = PlaceEarlierOutput();
            var staged = StageNewOutput();
            using (new FileStream(Path.Combine(destination, EarlierFileName), FileMode.Open, FileAccess.Read, FileShare.None))
            {
                Assert.Throws<InvalidOperationException>(() => ModBuilder.ReplaceOutput(staged, destination));
            }

            ModBuilder.ReplaceOutput(staged, destination);

            Assert.That(FileNamesUnder(destination), Is.EqualTo(new[] { NewFileName }));
        }

        string StageNewOutput()
        {
            var staged = folders.PathOf("staged");
            Directory.CreateDirectory(staged);
            File.WriteAllText(Path.Combine(staged, NewFileName), "new");
            return staged;
        }

        string PlaceEarlierOutput()
        {
            var destination = Path.Combine(folders.PathOf("out"), "sample");
            Directory.CreateDirectory(Path.Combine(destination, "windows"));
            File.WriteAllText(Path.Combine(destination, EarlierFileName), "earlier");
            File.WriteAllText(Path.Combine(destination, "windows", "nested.txt"), "earlier");
            return destination;
        }

        static string[] FileNamesUnder(string folder)
        {
            return Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
                .Select(Path.GetFileName)
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray();
        }
    }
}
