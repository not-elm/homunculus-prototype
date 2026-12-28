using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json.Linq;

namespace Hmcs.Llm.OpenAI
{
    /// <summary>身元の証明（ID トークン）を確かめて、アカウントを読む。</summary>
    internal static class IdTokenReader
    {
        const string Algorithm = "RS256";

        static readonly TimeSpan ClockSkew = TimeSpan.FromMinutes(5);

        /// <summary>署名、発行元、宛先、期限、合言葉を確かめて、アカウントを読む。</summary>
        /// <param name="token">身元の証明。</param>
        /// <param name="keys">発行元の公開鍵の一覧。</param>
        /// <param name="issuer">あるべき発行元。</param>
        /// <param name="clientId">あるべき宛先。</param>
        /// <param name="nonce">始めたときの合言葉。</param>
        /// <param name="now">今の時刻。</param>
        /// <exception cref="SignInException">どれかが合わないか、形が違う。</exception>
        internal static Identity Read(
            string token, JObject keys, string issuer, string clientId, string nonce, DateTimeOffset now)
        {
            var parts = token?.Split('.') ?? Array.Empty<string>();
            Require(parts.Length == 3, "形");
            Require(IsSigned(parts, ReadPart(parts[0]), keys), "署名");

            var claims = ReadPart(parts[1]);
            Require(OpenAIJson.Text(claims["iss"]) == issuer, "発行元");
            Require(IsFor(claims["aud"], clientId), "宛先");
            Require(claims["exp"]?.Type == JTokenType.Integer, "期限の形");
            Require(DateTimeOffset.FromUnixTimeSeconds((long)claims["exp"]) + ClockSkew > now, "期限");
            Require(OpenAIJson.Text(claims["nonce"]) == nonce, "合言葉");

            var subject = OpenAIJson.Text(claims["sub"]);
            Require(!string.IsNullOrEmpty(subject), "アカウントの識別子");
            return new Identity(subject, OpenAIJson.Text(claims["email"]));
        }

        static bool IsSigned(string[] parts, JObject header, JObject keys)
        {
            if (OpenAIJson.Text(header["alg"]) != Algorithm) return false;

            var name = OpenAIJson.Text(header["kid"]);
            var key = (keys["keys"] as JArray)?.OfType<JObject>().FirstOrDefault(
                found => name != null && OpenAIJson.Text(found["kid"]) == name && OpenAIJson.Text(found["kty"]) == "RSA");
            if (key == null) return false;

            using var rsa = RSA.Create();
            rsa.ImportParameters(new RSAParameters { Modulus = DecodeKey(key["n"]), Exponent = DecodeKey(key["e"]) });
            return rsa.VerifyData(
                Encoding.ASCII.GetBytes($"{parts[0]}.{parts[1]}"),
                Decode(parts[2]),
                HashAlgorithmName.SHA256,
                RSASignaturePadding.Pkcs1);
        }

        static bool IsFor(JToken audience, string clientId)
        {
            return audience is JArray list
                ? list.Any(name => OpenAIJson.Text(name) == clientId)
                : OpenAIJson.Text(audience) == clientId;
        }

        static JObject ReadPart(string part)
        {
            var json = OpenAIJson.ReadObject(Encoding.UTF8.GetString(Decode(part)));
            Require(json != null, "中身の形");
            return json;
        }

        static byte[] DecodeKey(JToken value)
        {
            var text = OpenAIJson.Text(value);
            Require(text != null, "公開鍵の形");
            return Decode(text);
        }

        static byte[] Decode(string text)
        {
            try
            {
                return Base64Url.Decode(text);
            }
            catch (FormatException)
            {
                throw Refuse("文字");
            }
        }

        static void Require(bool isMet, string subject)
        {
            if (!isMet) throw Refuse(subject);
        }

        static SignInException Refuse(string subject)
        {
            return new SignInException(ChatGptNotice.SignInFailed, $"身元の証明を確かめられません（{subject}が合わない）。");
        }
    }
}
