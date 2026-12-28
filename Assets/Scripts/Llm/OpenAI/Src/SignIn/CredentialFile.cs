using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Hmcs.Llm.OpenAI
{
    /// <summary>サインインの記録を、ほかの利用者が読めない形で、フォルダーに置く。</summary>
    internal sealed class CredentialFile
    {
        const string LogPrefix = "[SignIn]";
        const string FileName = "chatgpt.bin";
        const string LockName = "chatgpt.lock";
        const string UnfinishedSuffix = ".new";

        static readonly TimeSpan LockLimit = TimeSpan.FromSeconds(60);
        static readonly TimeSpan LockInterval = TimeSpan.FromMilliseconds(50);

        readonly string directory;
        readonly ICredentialSeal seal;

        /// <summary>置くフォルダーを決める。</summary>
        /// <param name="directory">すでにあるフォルダー。</param>
        internal CredentialFile(string directory)
        {
            this.directory = directory;
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            seal = new WindowsCredentialSeal();
#else
            seal = new OwnerOnlyCredentialSeal();
#endif
        }

        string FilePath => Path.Combine(directory, FileName);

        /// <summary>同じ PC で動くほかのアプリも含めて、記録を変えるのを 1 つずつにする。</summary>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>閉じると、次のものに譲る。</returns>
        /// <exception cref="LlmException">ほかのものが放さない。待てば直る失敗になる。</exception>
        internal async Task<IDisposable> LockAsync(CancellationToken cancellationToken)
        {
            var startedAt = Environment.TickCount;
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (TryLock() is { } held) return held;
                if (Environment.TickCount - startedAt > LockLimit.TotalMilliseconds)
                {
                    throw new LlmException(LlmFailureKind.Temporary, "サインインの記録を、ほかのアプリが使っています。");
                }

                await Task.Delay(LockInterval, cancellationToken).ConfigureAwait(false);
            }
        }

        /// <summary>置いた記録を読む。</summary>
        /// <returns>記録。置いていないか、元に戻せなければ null。</returns>
        /// <exception cref="IOException">ファイルを開けない。</exception>
        /// <exception cref="UnauthorizedAccessException">ファイルを読む許可がない。</exception>
        internal Credential Read()
        {
            if (!File.Exists(FilePath)) return null;

            var credential = TryOpen(File.ReadAllBytes(FilePath));
            if (credential == null) Debug.LogWarning($"{LogPrefix} サインインの記録を読めない。壊れているか、別の PC のものである。");
            return credential;
        }

        /// <summary>記録を置く。途中で止まっても、前の記録か新しい記録の、どちらかが残る。</summary>
        /// <param name="credential">置く記録。</param>
        /// <exception cref="IOException">書けない。</exception>
        /// <exception cref="UnauthorizedAccessException">書く許可がない。</exception>
        internal void Write(Credential credential)
        {
            var unfinished = FilePath + UnfinishedSuffix;
            File.WriteAllBytes(unfinished, Array.Empty<byte>());
            seal.Restrict(unfinished);
            File.WriteAllBytes(unfinished, seal.Seal(Encoding.UTF8.GetBytes(credential.ToJson().ToString())));
            if (File.Exists(FilePath)) File.Replace(unfinished, FilePath, null);
            else File.Move(unfinished, FilePath);
        }

        /// <summary>記録を元に戻す。</summary>
        /// <param name="content">置いた形の中身。</param>
        /// <returns>記録。元に戻せなければ null。</returns>
        Credential TryOpen(byte[] content)
        {
            try
            {
                var json = OpenAIJson.ReadObject(Encoding.UTF8.GetString(seal.Open(content)));
                return json != null ? Credential.FromJson(json) : null;
            }
            catch (CryptographicException)
            {
                return null;
            }
        }

        IDisposable TryLock()
        {
            try
            {
                return new FileStream(
                    Path.Combine(directory, LockName),
                    FileMode.OpenOrCreate,
                    FileAccess.ReadWrite,
                    FileShare.None,
                    1,
                    FileOptions.DeleteOnClose);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }
    }
}
