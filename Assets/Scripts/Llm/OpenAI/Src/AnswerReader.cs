using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace Hmcs.Llm.OpenAI
{
    /// <summary>少しずつ届く知らせを読み、1 つの答えに組み立てる。</summary>
    internal sealed class AnswerReader
    {
        const string DataPrefix = "data:";

        readonly OpenAIResponse response;
        readonly Action<string> onText;
        readonly StringBuilder text = new StringBuilder();
        readonly HashSet<int> commentaryIndexes = new HashSet<int>();
        bool isRefused;

        /// <summary>読む応答と、届いた部分を受け取る処理を決める。</summary>
        /// <param name="response">読む応答。</param>
        /// <param name="onText">答えの一部が届くたびに、読んでいるスレッドで呼ばれる。要らなければ null。</param>
        internal AnswerReader(OpenAIResponse response, Action<string> onText)
        {
            this.response = response;
            this.onText = onText;
        }

        /// <summary>終わりの知らせが届くまで読み、答えを返す。接続が閉じるのは待たない。</summary>
        /// <exception cref="LlmException">答えが最後まで届かなかった。または、使えない答えだった。</exception>
        internal async Task<LanguageModelAnswer> ReadAsync()
        {
            while (await ReadDataAsync().ConfigureAwait(false) is { } data)
            {
                if (Handle(OpenAIJson.ReadObject(data)) is { } answer) return answer;
            }

            throw new LlmException(LlmFailureKind.Temporary, "答えが終わる前に、接続が切れました。");
        }

        /// <summary>次の知らせの中身を読む。</summary>
        /// <returns>知らせの中身。本文が終わっていれば null。</returns>
        async Task<string> ReadDataAsync()
        {
            var data = new StringBuilder();
            while (await response.ReadLineAsync().ConfigureAwait(false) is { } line)
            {
                if (line.Length == 0 && data.Length > 0) return data.ToString();
                if (line.StartsWith(DataPrefix, StringComparison.Ordinal)) data.AppendLine(line.Substring(DataPrefix.Length));
            }

            return null;
        }

        /// <summary>知らせを 1 つ扱う。</summary>
        /// <param name="data">知らせの中身。JSON のオブジェクトとして読めなかったなら null。</param>
        /// <returns>答えが終わったら、その答え。まだ続くなら null。</returns>
        LanguageModelAnswer Handle(JObject data)
        {
            switch (OpenAIJson.Text(data?["type"]))
            {
                case null:
                    throw new LlmException(LlmFailureKind.UnusableAnswer, "届いた知らせを読めませんでした。");
                case "response.output_item.added":
                    RememberCommentary(data);
                    return null;
                case "response.output_text.delta":
                    AddText(data);
                    return null;
                case "response.refusal.delta":
                    isRefused = true;
                    return null;
                default:
                    return ReadEnd(data);
            }
        }

        void RememberCommentary(JObject data)
        {
            if (OpenAIJson.Text(data.SelectToken("item.phase")) == "commentary") commentaryIndexes.Add(OutputIndex(data));
        }

        void AddText(JObject data)
        {
            if (commentaryIndexes.Contains(OutputIndex(data))) return;

            var piece = OpenAIJson.Text(data["delta"]);
            if (string.IsNullOrEmpty(piece)) return;

            text.Append(piece);
            onText?.Invoke(piece);
        }

        static int OutputIndex(JObject data)
        {
            return OpenAIJson.Count(data["output_index"]) ?? 0;
        }

        /// <summary>終わりの知らせなら、答えにする。うまくいかなかった終わりなら、例外にする。</summary>
        /// <param name="data">知らせの中身。</param>
        /// <returns>答え。終わりの知らせでなければ null。</returns>
        LanguageModelAnswer ReadEnd(JObject data)
        {
            return OpenAIJson.Text(data["type"]) switch
            {
                "response.completed" => CreateAnswer(ReadUsage(data)),
                "response.incomplete" => throw CreateIncomplete(data),
                "response.failed" => throw OpenAIFailure.FromEvent(data.SelectToken("response.error") as JObject, ReadUsage(data)),
                "error" => throw OpenAIFailure.FromEvent(data["error"] as JObject ?? data, null),
                _ => null
            };
        }

        LanguageModelAnswer CreateAnswer(TokenUsage usage)
        {
            var answer = text.ToString();
            if (isRefused) throw new LlmException(LlmFailureKind.UnusableAnswer, "モデルが、答えることを断りました。", usage: usage);
            if (string.IsNullOrWhiteSpace(answer)) throw new LlmException(LlmFailureKind.UnusableAnswer, "答えが空でした。", usage: usage);

            return new LanguageModelAnswer(answer, usage);
        }

        static LlmException CreateIncomplete(JObject data)
        {
            var reason = OpenAIFailure.SafeName(data.SelectToken("response.incomplete_details.reason"));
            return new LlmException(
                LlmFailureKind.UnusableAnswer,
                $"答えが途中で終わりました（理由: {reason ?? "不明"}）。",
                usage: ReadUsage(data));
        }

        static TokenUsage ReadUsage(JObject data)
        {
            var input = OpenAIJson.Count(data.SelectToken("response.usage.input_tokens"));
            var output = OpenAIJson.Count(data.SelectToken("response.usage.output_tokens"));
            return input.HasValue && output.HasValue ? new TokenUsage(input.Value, output.Value) : null;
        }
    }
}
