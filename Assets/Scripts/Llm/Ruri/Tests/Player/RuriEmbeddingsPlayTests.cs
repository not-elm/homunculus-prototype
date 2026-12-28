using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

namespace Hmcs.Llm.Ruri.Tests.Player
{
    /// <summary>アプリが動いている間に、画面を止めずに埋め込みを作れることを確かめる。モデルがなければ飛ばす。</summary>
    public sealed class RuriEmbeddingsPlayTests
    {
        const int FewestFrames = 10;

        /// <summary>読み込みから始まる初めての頼みの間も、画面の更新が続く。結果はメインスレッドで届く。</summary>
        [Test]
        public async Task EmbedAsync_FirstRequest_KeepsFramesRunning()
        {
            if (!File.Exists(Path.Combine(RuriFiles.FolderPath, RuriFiles.Model)))
            {
                Assert.Ignore("モデルのファイルがない。メニュー「Homunculus/埋め込みのモデルを用意」で用意する。");
            }

            using var embeddings = new RuriEmbeddings();
            var before = Time.frameCount;

            var result = await embeddings.Documents.EmbedAsync(new[] { "星座の本を開く。" }, CancellationToken.None);

            Assert.That(PlayerLoopHelper.IsMainThread, Is.True);
            Assert.That(Time.frameCount - before, Is.GreaterThan(FewestFrames));
            Assert.That(result.Vectors.Count, Is.EqualTo(1));
        }
    }
}
