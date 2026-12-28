using System;
using System.Collections.Generic;
using Hmcs.Llm.OpenAI;
using Hmcs.Llm.Tests.Player;
using NUnit.Framework;

namespace Hmcs.Llm.Tests.Editor
{
    /// <summary>サインインのページの URL に、決まりの項目が入ることを確かめる。</summary>
    public sealed class AuthorizationRequestTests
    {
        static readonly Uri RedirectUri = new Uri("http://127.0.0.1:1455/auth/callback");

        /// <summary>初めてのサインインでは、登録を始める名前と、アプリの名前が入る。</summary>
        [Test]
        public void ToUri_FirstSignIn_RegistersApp()
        {
            var request = new AuthorizationRequest("urn:uuid:host", null, RedirectUri, false);

            var address = request.ToUri(AuthAddresses.Official);

            Assert.That(address.GetLeftPart(UriPartial.Path), Is.EqualTo("https://auth.openai.com/api/accounts/authorize"));
            Assert.That(Query(address), Is.EquivalentTo(new Dictionary<string, string>
            {
                ["client_id"] = "dynamic_agent_client",
                ["agent_name_hint"] = "Homunculus",
                ["ext_agent_host_id"] = "urn:uuid:host",
                ["response_type"] = "code",
                ["redirect_uri"] = "http://127.0.0.1:1455/auth/callback",
                ["scope"] = "openid profile email offline_access resource.invoke chatgpt.tokens.use.direct",
                ["resource"] = "https://api.openai.com/v1",
                ["state"] = request.State,
                ["nonce"] = request.Nonce,
                ["code_challenge_method"] = "S256",
                ["code_challenge"] = AuthorizationRequest.Challenge(request.Verifier)
            }));
        }

        /// <summary>2 回目からは、渡された番号を使い、アプリの名前は入れない。</summary>
        [Test]
        public void ToUri_ReturningSignIn_UsesIssuedClient()
        {
            var query = Query(new AuthorizationRequest("urn:uuid:host", "oaiapp_1", RedirectUri, false).ToUri(AuthAddresses.Official));

            Assert.That(query["client_id"], Is.EqualTo("oaiapp_1"));
            Assert.That(query.Keys, Has.No.Member("agent_name_hint").And.No.Member("prompt"));
        }

        /// <summary>許可がなかったあとは、許可を尋ねるページを出すよう頼む。</summary>
        [Test]
        public void ToUri_AsksConsent_AddsPrompt()
        {
            var query = Query(new AuthorizationRequest("urn:uuid:host", "oaiapp_1", RedirectUri, true).ToUri(AuthAddresses.Official));

            Assert.That(query["prompt"], Is.EqualTo("consent"));
        }

        /// <summary>合言葉は、毎回変わり、どれも 43 文字の、URL に使える文字である。</summary>
        [Test]
        public void Constructor_Twice_MakesDifferentSecrets()
        {
            var first = new AuthorizationRequest("urn:uuid:host", null, RedirectUri, false);
            var second = new AuthorizationRequest("urn:uuid:host", null, RedirectUri, false);
            var secrets = new[] { first.State, first.Nonce, first.Verifier, second.State, second.Nonce, second.Verifier };

            Assert.That(secrets, Is.Unique);
            Assert.That(secrets, Has.All.Match(@"\A[A-Za-z0-9_-]{43}\z"));
        }

        /// <summary>PKCE の計算が、RFC 7636 の例と合う。</summary>
        [Test]
        public void Challenge_RfcExample_Matches()
        {
            Assert.That(
                AuthorizationRequest.Challenge("dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk"),
                Is.EqualTo("E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM"));
        }

        static Dictionary<string, string> Query(Uri address)
        {
            return FakeAuth.ReadPairs(address.Query.TrimStart('?'));
        }
    }
}
