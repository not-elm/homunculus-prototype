using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Hmcs.Llm.Ruri.Editor;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hmcs.Llm.Ruri.Tests.Editor
{
    /// <summary>モデルのファイルの用意を、偽のファイルと、偽の取り方と変え方で確かめる。通信はしない。</summary>
    public sealed class RuriModelFilesTests
    {
        const string OnnxAddress = "https://example.invalid/model.onnx";
        const string TokenizerAddress = "https://example.invalid/tokenizer.json";

        readonly List<string> downloads = new List<string>();
        readonly Dictionary<string, string> served = new Dictionary<string, string>();
        string root;
        string converted;

        string WorkFolder => Path.Combine(root, "work");

        string OutputFolder => Path.Combine(root, "output");

        string LicensePath => Path.Combine(root, "license.txt");

        /// <summary>正しいファイルを返す、偽の取り方と変え方を用意する。</summary>
        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "hmcs-ruri-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            File.WriteAllText(LicensePath, "license");
            downloads.Clear();
            served[OnnxAddress] = "onnx";
            served[TokenizerAddress] = "tokenizer";
            converted = "sentis";
        }

        /// <summary>フォルダーを消す。</summary>
        [TearDown]
        public void TearDown()
        {
            Directory.Delete(root, true);
        }

        /// <summary>何もないところから、3 つのファイルが置かれる。</summary>
        [Test]
        public void TryPrepare_NothingYet_PutsThreeFiles()
        {
            Assert.That(RuriModelSetup.TryPrepare(CreateFiles()), Is.True);

            Assert.That(ReadOutput(RuriFiles.Model), Is.EqualTo("sentis"));
            Assert.That(ReadOutput(RuriFiles.Tokenizer), Is.EqualTo("tokenizer"));
            Assert.That(ReadOutput(RuriFiles.License), Is.EqualTo("license"));
        }

        /// <summary>もう用意してあれば、取らずに終わり、置いてあるファイルは変わらない。</summary>
        [Test]
        public void TryPrepare_AlreadyReady_DownloadsNothing()
        {
            RuriModelSetup.TryPrepare(CreateFiles());
            var written = File.GetLastWriteTimeUtc(OutputPath(RuriFiles.Model));
            downloads.Clear();
            Directory.Delete(WorkFolder, true);

            Assert.That(RuriModelSetup.TryPrepare(CreateFiles()), Is.True);

            Assert.That(downloads, Is.Empty);
            Assert.That(File.GetLastWriteTimeUtc(OutputPath(RuriFiles.Model)), Is.EqualTo(written));
        }

        /// <summary>前に取った正しいファイルが残っていれば、取り直さない。</summary>
        [Test]
        public void TryPrepare_OutputLost_ReusesDownloads()
        {
            RuriModelSetup.TryPrepare(CreateFiles());
            downloads.Clear();
            Directory.Delete(OutputFolder, true);

            Assert.That(RuriModelSetup.TryPrepare(CreateFiles()), Is.True);

            Assert.That(downloads, Is.Empty);
            Assert.That(ReadOutput(RuriFiles.Model), Is.EqualTo("sentis"));
        }

        /// <summary>取ったファイルの中身が控えと違えば、失敗し、違ったファイルはどこにも残らない。</summary>
        /// <param name="address">違う中身を返す場所。</param>
        /// <param name="fileName">違う中身のファイルの名前。</param>
        [TestCase(OnnxAddress, "model.onnx")]
        [TestCase(TokenizerAddress, "tokenizer.json")]
        public void TryPrepare_WrongDownload_FailsAndLeavesNothing(string address, string fileName)
        {
            served[address] = "something else";
            LogAssert.Expect(LogType.Error, new Regex(@"^\[Embedding\] .*" + Regex.Escape(fileName)));

            Assert.That(RuriModelSetup.TryPrepare(CreateFiles()), Is.False);

            Assert.That(File.Exists(Path.Combine(WorkFolder, fileName)), Is.False);
            Assert.That(Directory.Exists(OutputFolder), Is.False);
        }

        /// <summary>変えたファイルの中身が控えと違えば、失敗し、アプリが読む場所には何も置かれない。</summary>
        [Test]
        public void TryPrepare_WrongConversion_FailsAndPutsNothing()
        {
            converted = "something else";
            LogAssert.Expect(LogType.Error, new Regex(@"^\[Embedding\] .*" + Regex.Escape(RuriFiles.Model)));

            Assert.That(RuriModelSetup.TryPrepare(CreateFiles()), Is.False);

            Assert.That(Directory.Exists(OutputFolder), Is.False);
        }

        /// <summary>取れなければ、失敗し、理由がログに出る。</summary>
        [Test]
        public void TryPrepare_CannotDownload_FailsAndLogsReason()
        {
            served.Clear();
            LogAssert.Expect(LogType.Error, new Regex(@"^\[Embedding\] .*IOException"));

            Assert.That(RuriModelSetup.TryPrepare(CreateFiles()), Is.False);

            Assert.That(Directory.Exists(OutputFolder), Is.False);
        }

        RuriModelFiles CreateFiles()
        {
            var manifest = new RuriManifest(
                new RuriDownload(OnnxAddress, "model.onnx", HashOf("onnx")),
                new RuriDownload(TokenizerAddress, "tokenizer.json", HashOf("tokenizer")),
                HashOf("sentis"),
                LicensePath);
            return new RuriModelFiles(manifest, WorkFolder, OutputFolder, Serve, (_, path) => File.WriteAllText(path, converted));
        }

        void Serve(string address, string path)
        {
            downloads.Add(address);
            if (!served.TryGetValue(address, out var content)) throw new IOException("つながりません。");

            File.WriteAllText(path, content);
        }

        string OutputPath(string fileName)
        {
            return Path.Combine(OutputFolder, fileName);
        }

        string ReadOutput(string fileName)
        {
            return File.ReadAllText(OutputPath(fileName));
        }

        static string HashOf(string content)
        {
            using var algorithm = SHA256.Create();
            return string.Concat(algorithm.ComputeHash(Encoding.UTF8.GetBytes(content)).Select(value => value.ToString("x2")));
        }
    }
}
