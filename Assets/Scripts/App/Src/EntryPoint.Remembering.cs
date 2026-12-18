using System.Threading;
using Hmcs.Llm;
using Hmcs.Llm.OpenAI;
using Hmcs.Memory;
using Hmcs.Memory.Sqlite;
using Hmcs.Remembering;
using UnityEngine;

namespace Hmcs.App
{
    public partial class EntryPoint
    {
        const string EmbeddingModelName = "text-embedding-3-small";
        const int EmbeddingDimensions = 1536;

        /// <summary>記憶を足す部品を作り、起動のときの埋め残しの片付けを始める。</summary>
        /// <param name="database">記憶の保存先を持つデータベース。</param>
        /// <param name="connection">埋め込みのモデルを作る、AI の接続。</param>
        /// <param name="model">重要度を頼む AI。</param>
        /// <param name="persona">記憶を持つペルソナ。</param>
        /// <param name="cancellationToken">取り消されたら、記憶を足すのをやめる合図。</param>
        /// <returns>記憶を足す部品。行動の観察を頼むのに使う。</returns>
        static MemoryKeeper StartRemembering(
            MemoryDatabase database, OpenAIConnection connection, ILanguageModel model, Persona persona,
            CancellationToken cancellationToken)
        {
            var embedder = connection.CreateEmbeddingModel(EmbeddingModelName, EmbeddingDimensions);
            var keeper = new MemoryKeeper(persona, database.Memories, model, embedder, EmbeddingModelName, cancellationToken);
            keeper.Saved += () => Debug.Log($"{LogPrefix} 記憶を保存した。");
            keeper.FillPending();
            return keeper;
        }

        /// <summary>会話をまとめる部品を作り、区切られないまま残った会話を閉じて、まとめ始める。</summary>
        /// <remarks>1 日を回していなくても、会話は記憶になる。会話の相手を用意する前に呼ぶ。</remarks>
        /// <param name="keeper">記憶を足す部品。</param>
        /// <param name="database">記憶と発言と区切りの保存先を持つデータベース。</param>
        /// <param name="model">会話のまとめを頼む AI。</param>
        /// <param name="cancellationToken">取り消されたら、まとめるのをやめる合図。</param>
        /// <returns>会話をまとめる部品。返事のあとの判断の答えを渡すのに使う。</returns>
        static ConversationMemorizer StartMemorizingConversations(
            MemoryKeeper keeper, MemoryDatabase database, ILanguageModel model, CancellationToken cancellationToken)
        {
            var memorizer = new ConversationMemorizer(keeper, database.Memories, model, cancellationToken);
            memorizer.Start();
            return memorizer;
        }
    }
}
