using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;

namespace Hmcs.Llm.Ruri.Tests.Editor
{
    /// <summary>用意してある本物の表で、文章を区切りの番号に変えることを確かめる。表がなければ飛ばす。</summary>
    public sealed class RuriModelTests
    {
        const int EndToken = 2;

        RuriModel model;

        /// <summary>モデルを読む。</summary>
        [OneTimeSetUp]
        public void ReadModel()
        {
            if (!File.Exists(Path.Combine(RuriFiles.FolderPath, RuriFiles.Model)))
            {
                Assert.Ignore("モデルのファイルがない。メニュー「Homunculus/埋め込みのモデルを用意」で用意する。");
            }

            var (tokenizer, weights) = RuriModel.ReadFiles(RuriFiles.FolderPath);
            model = new RuriModel(tokenizer, weights);
        }

        /// <summary>モデルを捨てる。</summary>
        [OneTimeTearDown]
        public void DisposeModel()
        {
            model?.Dispose();
        }

        /// <summary>頭書きを付けた文の区切りが、元の実装と同じになる。</summary>
        [Test]
        public async Task TokenizeAsync_ReferenceTexts_MatchOriginalTokenizer()
        {
            var references = RuriReference.ReadAll();
            var texts = references.Select(reference => (reference.IsQuery ? "検索クエリ: " : "検索文書: ") + reference.Text).ToArray();

            var tokenized = await model.TokenizeAsync(texts);

            Assert.That(tokenized, Is.EqualTo(references.Select(reference => reference.Tokens)));
        }

        /// <summary>上限を超える文は、初めのほうの区切りと、終わりの印だけになる。</summary>
        [Test]
        public async Task TokenizeAsync_TooLongText_KeepsBeginningAndEndToken()
        {
            const string Sentence = "星を見て、本を読んだ。";
            var tokenized = await model.TokenizeAsync(new[] { Sentence, string.Concat(Enumerable.Repeat(Sentence, RuriModel.MaxTokens)) });

            var shortTokens = tokenized[0];
            Assert.That(tokenized[1].Length, Is.EqualTo(RuriModel.MaxTokens));
            Assert.That(tokenized[1].Take(shortTokens.Length - 1), Is.EqualTo(shortTokens.Take(shortTokens.Length - 1)));
            Assert.That(tokenized[1].Last(), Is.EqualTo(EndToken));
            Assert.That(tokenized[1].Count(token => token == EndToken), Is.EqualTo(1));
        }
    }
}
