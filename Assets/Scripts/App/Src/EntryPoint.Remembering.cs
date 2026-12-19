using System;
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

        /// <summary>
        /// 記憶を足す部品と、返事のために記憶を選ぶ部品を作り、関係のまとめと、起動のときの埋め残しの片付けを始める。
        /// </summary>
        /// <param name="database">記憶の保存先を持つデータベース。</param>
        /// <param name="connection">埋め込みのモデルを作る、AI の接続。</param>
        /// <param name="model">重要度と関係のまとめを頼む AI。</param>
        /// <param name="persona">記憶を持つペルソナ。</param>
        /// <param name="cancellationToken">取り消されたら、記憶を足すのと、関係をまとめるのをやめる合図。</param>
        /// <returns>行動の観察を頼むのに使う、記憶を足す部品と、会話の部品に渡す、返事のために記憶を選ぶ部品。</returns>
        static (MemoryKeeper Keeper, IReplyRecall Recall) StartRemembering(
            MemoryDatabase database, OpenAIConnection connection, ILanguageModel model, Persona persona,
            CancellationToken cancellationToken)
        {
            var embedder = connection.CreateEmbeddingModel(EmbeddingModelName, EmbeddingDimensions);
            var keeper = new MemoryKeeper(persona, database.Memories, model, embedder, EmbeddingModelName, cancellationToken);
            keeper.Saved += () => Debug.Log($"{LogPrefix} 記憶を保存した。");
            var recall = StartRecalling(keeper, database, model, embedder, cancellationToken);
            keeper.FillPending();
            return (keeper, recall);
        }

        /// <summary>利用者との関係をまとめる部品を始め、返事のために記憶を選ぶ部品を作る。</summary>
        /// <remarks>関係をまとめる部品が、埋め残しの片付けで付いた会話の記憶も受け取れるように、片付けを始める前に呼ぶ。</remarks>
        /// <param name="keeper">記憶を足す部品。</param>
        /// <param name="database">記憶と関係のまとめの保存先を持つデータベース。</param>
        /// <param name="model">関係のまとめを頼む AI。</param>
        /// <param name="embedder">問いの埋め込みを頼むモデル。記憶の埋め込みと同じモデルにする。</param>
        /// <param name="cancellationToken">取り消されたら、関係をまとめるのをやめる合図。</param>
        static IReplyRecall StartRecalling(
            MemoryKeeper keeper, MemoryDatabase database, ILanguageModel model, IEmbeddingModel embedder,
            CancellationToken cancellationToken)
        {
            var retriever = new MemoryRetriever(database.Memories, EmbeddingModelName, () => DateTime.Now);
            var relationship = new RelationshipKeeper(
                keeper, database.Memories, model, embedder, retriever, () => DateTime.Now, cancellationToken);
            relationship.Start();
            return new ReplyRecall(embedder, retriever, relationship);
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
