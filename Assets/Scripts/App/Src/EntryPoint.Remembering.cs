using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;
using Hmcs.Llm.Ruri;
using Hmcs.Memory;
using Hmcs.Memory.Sqlite;
using Hmcs.Remembering;
using UnityEngine;

namespace Hmcs.App
{
    public partial class EntryPoint
    {
        /// <summary>
        /// 今ある記憶の埋め込みを今のモデルのものにそろえてから、記憶を足す部品、返事と反応のために記憶を選ぶ部品、目標を書き換える部品、
        /// 行動の間に考える部品を作り、関係のまとめと、内省と、起動のときの埋め残しの片付けを始める。
        /// </summary>
        /// <param name="database">記憶の保存先を持つデータベース。</param>
        /// <param name="embeddings">記憶の文と問いを、埋め込みに変えるモデル。</param>
        /// <param name="model">重要度、関係のまとめ、内省、目標の書き換え、行動の間の考えを頼む AI。</param>
        /// <param name="persona">記憶を持つペルソナ。</param>
        /// <param name="cancellationToken">取り消されたら、記憶を足すのと、関係をまとめるのと、内省するのをやめる合図。</param>
        /// <returns>会話、反応、1 日を回す部品に渡すもの。</returns>
        static async UniTask<RememberingParts> StartRememberingAsync(
            MemoryDatabase database, RuriEmbeddings embeddings, ILanguageModel model, Persona persona,
            CancellationToken cancellationToken)
        {
            // NOTE: そろえる前に始めると、選べる記憶がないまま、関係のまとめや目標の書き換えを AI に頼んでしまう。
            await new EmbeddingRefresher(database.Memories, embeddings.Documents, RuriEmbeddings.ModelName)
                .RefreshAsync(persona.Id, cancellationToken);
            var keeper = new MemoryKeeper(
                persona, database.Memories, model, embeddings.Documents, RuriEmbeddings.ModelName, cancellationToken);
            keeper.Saved += () => Debug.Log($"{LogPrefix} 記憶を保存した。");
            var retriever = new MemoryRetriever(database.Memories, RuriEmbeddings.ModelName, () => DateTime.Now);
            var relationship = StartRelating(keeper, database, model, embeddings.Queries, retriever, cancellationToken);
            StartReflecting(keeper, database, model, embeddings.Queries, retriever, cancellationToken);
            keeper.FillPending();
            var reviser = new GoalReviser(
                keeper, database.Memories, database.GoalRevisions, model, embeddings.Queries, retriever, () => DateTime.Now);
            return new RememberingParts(
                keeper,
                new ReplyRecall(embeddings.Queries, retriever, relationship),
                new ObservationRecall(embeddings.Queries, retriever, relationship),
                reviser,
                new Thinker(keeper, model, embeddings.Queries, retriever, () => DateTime.Now));
        }

        /// <summary>利用者との関係をまとめる部品を作って始める。</summary>
        /// <remarks>関係をまとめる部品が、埋め残しの片付けで付いた会話の記憶も受け取れるように、片付けを始める前に呼ぶ。</remarks>
        /// <param name="keeper">記憶を足す部品。</param>
        /// <param name="database">記憶と関係のまとめの保存先を持つデータベース。</param>
        /// <param name="model">関係のまとめを頼む AI。</param>
        /// <param name="embedder">問いの埋め込みを頼むモデル。記憶の埋め込みと同じモデルにする。</param>
        /// <param name="retriever">記憶を選ぶ部品。内省する部品と分け合う。</param>
        /// <param name="cancellationToken">取り消されたら、関係をまとめるのをやめる合図。</param>
        /// <returns>関係をまとめる部品。記憶を選ぶ部品が、まとめを読むのに使う。</returns>
        static RelationshipKeeper StartRelating(
            MemoryKeeper keeper, MemoryDatabase database, ILanguageModel model, IEmbeddingModel embedder, MemoryRetriever retriever,
            CancellationToken cancellationToken)
        {
            var relationship = new RelationshipKeeper(
                keeper, database.Memories, model, embedder, retriever, () => DateTime.Now, cancellationToken);
            relationship.Start();
            return relationship;
        }

        /// <summary>内省する部品を作って始める。</summary>
        /// <remarks>内省する部品が、埋め残しの片付けで付いた観察も数えられるように、片付けを始める前に呼ぶ。</remarks>
        /// <param name="keeper">記憶を足す部品。</param>
        /// <param name="database">記憶の保存先を持つデータベース。</param>
        /// <param name="model">問いと考えを頼む AI。</param>
        /// <param name="embedder">問いの埋め込みを頼むモデル。記憶の埋め込みと同じモデルにする。</param>
        /// <param name="retriever">記憶を選ぶ部品。関係をまとめる部品と分け合う。</param>
        /// <param name="cancellationToken">取り消されたら、内省するのをやめる合図。</param>
        static void StartReflecting(
            MemoryKeeper keeper, MemoryDatabase database, ILanguageModel model, IEmbeddingModel embedder, MemoryRetriever retriever,
            CancellationToken cancellationToken)
        {
            var reflector = new Reflector(keeper, database.Memories, model, embedder, retriever, () => DateTime.Now, cancellationToken);
            reflector.Start();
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
