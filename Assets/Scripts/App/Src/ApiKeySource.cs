using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Hmcs.App
{
    /// <summary>OpenAI の API キーを探す。設定の画面ができるまでの、仮の置き場所である。</summary>
    /// <remarks>キーは、ログにも、例外の文にも出さない。</remarks>
    internal static class ApiKeySource
    {
        /// <summary>キーを入れておく、環境変数の名前。</summary>
        internal const string VariableName = "OPENAI_API_KEY";

#if UNITY_EDITOR
        const string DotEnvPrefix = VariableName + "=";
#endif

        /// <summary>環境変数からキーを読む。エディターでは、なければ、プロジェクトのフォルダーの <c>.env</c> から読む。</summary>
        /// <returns>キー。見つからなければ null。</returns>
        internal static string Find()
        {
            var key = Clean(Environment.GetEnvironmentVariable(VariableName));
#if UNITY_EDITOR
            key ??= FindInDotEnv();
#endif
            return key;
        }

#if UNITY_EDITOR
        /// <summary>プロジェクトのフォルダーの <c>.env</c> から、<c>OPENAI_API_KEY=</c> で始まる行を読む。</summary>
        static string FindInDotEnv()
        {
            var path = Path.Combine(Path.GetDirectoryName(Application.dataPath), ".env");
            if (!File.Exists(path)) return null;

            var line = File.ReadLines(path)
                .Select(text => text.Trim())
                .FirstOrDefault(text => text.StartsWith(DotEnvPrefix, StringComparison.Ordinal));
            return Clean(line?.Substring(DotEnvPrefix.Length));
        }
#endif

        /// <summary>前後の空白と引用符を取る。何も残らなければ null。</summary>
        /// <param name="value">読んだままの値。見つからなかったなら null。</param>
        static string Clean(string value)
        {
            var cleaned = value?.Trim().Trim('"', '\'').Trim();
            return string.IsNullOrEmpty(cleaned) ? null : cleaned;
        }
    }
}
