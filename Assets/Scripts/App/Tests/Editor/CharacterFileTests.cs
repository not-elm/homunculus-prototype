using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace Hmcs.App.Tests.Editor
{
    /// <summary>読み込むキャラクターのファイルの決め方と、同梱のキャラクターがあることを確かめる。</summary>
    public sealed class CharacterFileTests
    {
        /// <summary>シーンでファイルを決めていなければ、同梱のキャラクターにする。</summary>
        /// <param name="path">シーンで決めたファイルのパス。</param>
        [TestCase(null)]
        [TestCase("")]
        [TestCase("  ")]
        public void Choose_NothingChosen_ReturnsBundled(string path)
        {
            var chosen = CharacterFile.Choose(path);

            Assert.That(File.Exists(chosen), Is.True);
            Assert.That(chosen, Does.StartWith(Application.streamingAssetsPath));
        }

        /// <summary>シーンでファイルを決めていれば、それをそのまま使う。</summary>
        [Test]
        public void Choose_OwnFile_ReturnsIt()
        {
            Assert.That(CharacterFile.Choose("C:/characters/mine.vrm"), Is.EqualTo("C:/characters/mine.vrm"));
        }

        /// <summary>同梱のキャラクターは、終わりまで入っている glTF のファイルである。</summary>
        [Test]
        public void Choose_NothingChosen_FileIsWhole()
        {
            using var reader = new BinaryReader(File.OpenRead(CharacterFile.Choose(null)));

            Assert.That(Encoding.ASCII.GetString(reader.ReadBytes(4)), Is.EqualTo("glTF"));
            Assert.That(reader.ReadUInt32(), Is.EqualTo(2));
            Assert.That(reader.ReadUInt32(), Is.EqualTo(reader.BaseStream.Length));
        }
    }
}
