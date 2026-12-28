using System;
using Hmcs.Llm.OpenAI;
using Hmcs.Llm.Tests.Player;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Hmcs.Llm.Tests.Editor
{
    /// <summary>身元の証明を、正しいときだけ受け入れることを確かめる。</summary>
    public sealed class IdTokenReaderTests
    {
        static readonly DateTimeOffset Now = new DateTimeOffset(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);

        FakeAuth auth;

        /// <summary>署名する、偽の接続先を用意する。</summary>
        [SetUp]
        public void SetUp()
        {
            auth = new FakeAuth();
        }

        /// <summary>偽の接続先を片付ける。</summary>
        [TearDown]
        public void TearDown()
        {
            auth.Dispose();
        }

        /// <summary>正しい証明から、アカウントの識別子とメールアドレスを読む。</summary>
        [Test]
        public void Read_ValidToken_ReturnsIdentity()
        {
            var identity = Read(auth.Sign(Claims()));

            Assert.That(identity.Subject, Is.EqualTo("user-1"));
            Assert.That(identity.Email, Is.EqualTo(FakeAuth.Email));
        }

        /// <summary>宛先がいくつもあっても、このアプリが入っていれば受け入れる。</summary>
        [Test]
        public void Read_AudienceList_IsAccepted()
        {
            var claims = Claims();
            claims["aud"] = new JArray("other", "oaiapp_1");

            Assert.That(Read(auth.Sign(claims)).Subject, Is.EqualTo("user-1"));
        }

        /// <summary>中身が 1 つでも合わない証明は、断る。</summary>
        /// <param name="name">変える項目。</param>
        /// <param name="value">変えたあとの値。項目を消すなら null。</param>
        [TestCase("iss", "https://other.example")]
        [TestCase("aud", "oaiapp_2")]
        [TestCase("nonce", "nonce-2")]
        [TestCase("sub", "")]
        [TestCase("exp", "soon")]
        [TestCase("iss", null)]
        [TestCase("aud", null)]
        [TestCase("nonce", null)]
        [TestCase("sub", null)]
        [TestCase("exp", null)]
        public void Read_WrongClaim_Throws(string name, string value)
        {
            var claims = Claims();
            claims[name] = value;

            AssertRefused(auth.Sign(claims));
        }

        /// <summary>期限を 5 分より過ぎた証明は断り、時計のずれのうちなら受け入れる。</summary>
        [Test]
        public void Read_Expiry_AllowsClockSkew()
        {
            var expired = Claims();
            expired["exp"] = Now.AddMinutes(-6).ToUnixTimeSeconds();
            var skewed = Claims();
            skewed["exp"] = Now.AddMinutes(-4).ToUnixTimeSeconds();

            AssertRefused(auth.Sign(expired));
            Assert.That(Read(auth.Sign(skewed)).Subject, Is.EqualTo("user-1"));
        }

        /// <summary>方式か鍵の名前が違う証明は、断る。</summary>
        /// <param name="alg">署名の方式の名前。</param>
        /// <param name="kid">鍵の名前。</param>
        [TestCase("none", "key-1")]
        [TestCase("HS256", "key-1")]
        [TestCase("RS256", "key-2")]
        public void Read_WrongHeader_Throws(string alg, string kid)
        {
            AssertRefused(auth.Sign(Claims(), alg, kid));
        }

        /// <summary>別の鍵で署名した証明と、署名のあとで中身を変えた証明は、断る。</summary>
        [Test]
        public void Read_WrongSignature_Throws()
        {
            using var other = new FakeAuth();
            var parts = auth.Sign(Claims()).Split('.');
            var changed = Claims();
            changed["sub"] = "user-2";
            var changedParts = auth.Sign(changed).Split('.');

            AssertRefused(other.Sign(Claims()));
            AssertRefused($"{parts[0]}.{changedParts[1]}.{parts[2]}");
        }

        /// <summary>形の違うものは、断る。</summary>
        /// <param name="token">証明ではない文。</param>
        [TestCase(null)]
        [TestCase("")]
        [TestCase("a.b")]
        [TestCase("a.b.c")]
        [TestCase("!.!.!")]
        [TestCase("e30.e30.e30")]
        public void Read_Malformed_Throws(string token)
        {
            AssertRefused(token);
        }

        void AssertRefused(string token)
        {
            var error = Assert.Throws<SignInException>(() => Read(token));

            Assert.That(error.Notice, Is.EqualTo(ChatGptNotice.SignInFailed));
            Assert.That(error.ToString(), Does.Not.Contain(FakeAuth.Email));
        }

        Identity Read(string token)
        {
            return IdTokenReader.Read(token, auth.PublicKeys(), auth.Addresses.Issuer, "oaiapp_1", "nonce-1", Now);
        }

        JObject Claims()
        {
            return auth.Claims("oaiapp_1", "nonce-1", Now);
        }
    }
}
