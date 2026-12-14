using System;
using Hmcs.Llm.OpenAI;
using NUnit.Framework;

namespace Hmcs.Llm.Tests.Editor
{
    /// <summary>決まりに合わない値では、接続もモデルも作れないことを確かめる。</summary>
    public sealed class OpenAIConnectionTests
    {
        /// <summary>空、空白だけ、改行、日本語、空白を含む API キーでは作れず、エラーの文にキーは出ない。</summary>
        /// <param name="apiKey">使えない API キー。</param>
        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("sk-secret\nX-Other: 1")]
        [TestCase("sk-secret\r\n")]
        [TestCase("sk-秘密")]
        [TestCase("sk-secret sk-secret")]
        public void Constructor_InvalidApiKey_ThrowsWithoutKey(string apiKey)
        {
            var error = Assert.Throws<ArgumentException>(() => _ = new OpenAIConnection(apiKey));

            Assert.That(error.ParamName, Is.EqualTo("apiKey"));
            Assert.That(error.ToString(), Does.Not.Contain("secret").And.Not.Contains("秘密"));
        }

        /// <summary>モデルの名前が空なら、モデルを作れない。</summary>
        /// <param name="modelName">空か空白だけの名前。</param>
        [TestCase(null)]
        [TestCase(" ")]
        public void CreateLanguageModel_BlankName_Throws(string modelName)
        {
            using var connection = new OpenAIConnection("sk-test");

            var error = Assert.Throws<ArgumentException>(() => connection.CreateLanguageModel(modelName));

            Assert.That(error.ParamName, Is.EqualTo("modelName"));
        }
    }
}
