using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Hmcs.Llm.OpenAI;
using Hmcs.Llm.Tests.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hmcs.Llm.Tests.Editor
{
    /// <summary>鍵を、読み取れない形で置き、元に戻せることを確かめる。</summary>
    public sealed class CredentialFileTests
    {
        static readonly DateTimeOffset ExpiresAt = new DateTimeOffset(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);

        TemporaryFolder folder;
        CredentialFile file;

        /// <summary>空のフォルダーに置くようにする。</summary>
        [SetUp]
        public void SetUp()
        {
            folder = new TemporaryFolder();
            file = new CredentialFile(folder.Path);
        }

        /// <summary>フォルダーを消す。</summary>
        [TearDown]
        public void TearDown()
        {
            folder.Dispose();
        }

        /// <summary>まだ何も置いていなければ null になる。</summary>
        [Test]
        public void Read_NoFile_ReturnsNull()
        {
            Assert.That(file.Read(), Is.Null);
        }

        /// <summary>置いたものが、すべて元に戻る。2 度目は、1 度目を置き換える。</summary>
        [Test]
        public void Write_Twice_ReadsLatest()
        {
            file.Write(Credential.ForNewHost());
            var written = Sample();

            file.Write(written);

            var read = file.Read();
            Assert.That(read.HostId, Is.EqualTo(written.HostId).And.StartsWith("urn:uuid:"));
            Assert.That(read.ClientId, Is.EqualTo("oaiapp_1"));
            Assert.That(read.Subject, Is.EqualTo("user-1"));
            Assert.That(read.Email, Is.EqualTo(FakeAuth.Email));
            Assert.That(read.AccessToken, Is.EqualTo("access-secret"));
            Assert.That(read.RefreshToken, Is.EqualTo("refresh-secret"));
            Assert.That(read.ExpiresAt, Is.EqualTo(ExpiresAt));
            Assert.That(read.NeedsConsent, Is.False);
            Assert.That(read.HasSeenIntroduction, Is.True);
            Assert.That(Directory.GetFiles(folder.Path), Has.Length.EqualTo(1));
        }

        /// <summary>鍵を取り除いたものは、アカウントだけが残る。</summary>
        [Test]
        public void Write_WithoutTokens_KeepsAccount()
        {
            file.Write(Sample().WithoutTokens());

            var read = file.Read();
            Assert.That(read.RefreshToken, Is.Null);
            Assert.That(read.AccessToken, Is.Null);
            Assert.That(read.ClientId, Is.EqualTo("oaiapp_1"));
        }

        /// <summary>置いたファイルからは、鍵もメールアドレスも、アプリの番号も読み取れない。</summary>
        [Test]
        public void Write_FileContent_HidesSecrets()
        {
            file.Write(Sample());

            var content = File.ReadAllBytes(Directory.GetFiles(folder.Path)[0]);
            foreach (var encoding in new[] { Encoding.UTF8, Encoding.Unicode })
            {
                var text = encoding.GetString(content);
                Assert.That(text, Does.Not.Contain("secret").And.Not.Contains(FakeAuth.Email).And.Not.Contains("oaiapp_1"));
            }
        }

        /// <summary>元に戻せないファイルは、ないものとして扱い、ログで知らせ、次に置くと上書きされる。</summary>
        /// <param name="length">残す長さ。負なら、長さを変えずに 1 バイト変える。</param>
        [TestCase(0)]
        [TestCase(40)]
        [TestCase(-1)]
        public void Read_BrokenFile_ReturnsNull(int length)
        {
            file.Write(Sample());
            var path = Directory.GetFiles(folder.Path)[0];
            var content = File.ReadAllBytes(path);
            if (length < 0) content[content.Length / 2] ^= 1;
            else Array.Resize(ref content, length);
            File.WriteAllBytes(path, content);
            LogAssert.Expect(LogType.Warning, new Regex("サインインの記録を読めない"));

            Assert.That(file.Read(), Is.Null);

            file.Write(Sample());
            Assert.That(file.Read().Subject, Is.EqualTo("user-1"));
        }

        /// <summary>書いている途中で止まっても、前に置いたものが残る。</summary>
        [Test]
        public void Read_LeftoverOfInterruptedWrite_KeepsPrevious()
        {
            file.Write(Sample());
            File.WriteAllText(Directory.GetFiles(folder.Path)[0] + ".new", "途中");

            Assert.That(file.Read().Subject, Is.EqualTo("user-1"));

            file.Write(Sample().WithoutTokens());
            Assert.That(file.Read().RefreshToken, Is.Null);
        }

        /// <summary>1 つが締め出している間、ほかは待ち、放すと進む。</summary>
        [Test]
        public async Task LockAsync_HeldByOther_WaitsForRelease()
        {
            var held = await file.LockAsync(CancellationToken.None);
            var waiting = new CredentialFile(folder.Path).LockAsync(CancellationToken.None);
            await Task.Delay(200);
            Assert.That(waiting.IsCompleted, Is.False);

            held.Dispose();

            await AsyncAssert.CompletesWithinAsync(waiting, TimeSpan.FromSeconds(5));
            (await waiting).Dispose();
        }

        /// <summary>待っている間に取り消せる。</summary>
        [Test]
        public async Task LockAsync_Canceled_Stops()
        {
            using var held = await file.LockAsync(CancellationToken.None);
            using var stopping = new CancellationTokenSource(100);

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await file.LockAsync(stopping.Token));
        }

        static Credential Sample()
        {
            return Credential.ForNewHost()
                .WithAccount("oaiapp_1", new Identity("user-1", FakeAuth.Email))
                .WithTokens(new TokenSet("access-secret", "refresh-secret", null, ExpiresAt, true))
                .WithIntroductionSeen();
        }
    }
}
