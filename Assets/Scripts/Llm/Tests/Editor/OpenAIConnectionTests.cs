using System;
using Hmcs.Llm.OpenAI;
using Hmcs.Llm.Tests.Player;
using NUnit.Framework;

namespace Hmcs.Llm.Tests.Editor
{
    /// <summary>決まりに合わない値では、接続もモデルも作れないことを確かめる。</summary>
    public sealed class OpenAIConnectionTests
    {
        /// <summary>サインインの持ち主がなければ、接続を作れない。</summary>
        [Test]
        public void Constructor_NoSession_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => _ = new OpenAIConnection(null));
        }

        /// <summary>モデルの名前が空なら、モデルを作れない。</summary>
        /// <param name="modelName">空か空白だけの名前。</param>
        [TestCase(null)]
        [TestCase(" ")]
        public void CreateLanguageModel_BlankName_Throws(string modelName)
        {
            using var bench = new SessionBench();
            using var connection = new OpenAIConnection(bench.Session);

            var error = Assert.Throws<ArgumentException>(() => connection.CreateLanguageModel(modelName));

            Assert.That(error.ParamName, Is.EqualTo("modelName"));
        }
    }
}
