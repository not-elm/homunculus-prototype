using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Memory;

namespace Hmcs.Remembering
{
    /// <summary>記憶と、まだ記憶にしていない発言と、利用者との関係のまとめを、キャラクターごとに保存し、読み戻す。</summary>
    /// <remarks>
    /// どのメンバーもメインスレッドから呼ぶ。ほかのスレッドから呼ぶと <see cref="InvalidOperationException"/> になり、何もしない。
    /// 保存先を使えないときと、保存されている値を読めないときは、<see cref="IOException"/> になる。
    /// </remarks>
    public interface IMemoryStore
    {
        /// <summary>記憶を足し、保存先が付けた番号を入れて返す。重要度と埋め込みが付いていれば、それも残す。</summary>
        /// <param name="memory">足す記憶。番号は見ない。発言の範囲は持てない。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <exception cref="ArgumentException">記憶がないか、発言の範囲を持っている。会話の記憶は <see cref="AddConversationAsync"/> で足す。</exception>
        UniTask<MemoryRecord> AddAsync(MemoryRecord memory, CancellationToken cancellationToken);

        /// <summary>会話の記憶を足し、その記憶がまとめた発言までを、まとめ終えたものとする。2 つを、片方だけが残らないように書く。</summary>
        /// <param name="memory">足す会話の記憶。番号は見ない。発言の範囲を持つ。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>保存先が付けた番号を入れた記憶。</returns>
        /// <exception cref="ArgumentException">記憶がないか、発言の範囲を持っていない。</exception>
        UniTask<MemoryRecord> AddConversationAsync(MemoryRecord memory, CancellationToken cancellationToken);

        /// <summary>キャラクターの記憶を、作った時刻の早い順に、同じ時刻なら足した順に読む。</summary>
        /// <param name="personaId">記憶を読むキャラクターの ID。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        UniTask<IReadOnlyList<MemoryRecord>> ReadAsync(Guid personaId, CancellationToken cancellationToken);

        /// <summary>キャラクターの記憶のうち、重要度か埋め込みが付いていないものを、<see cref="ReadAsync"/> と同じ順に読む。</summary>
        /// <param name="personaId">記憶を読むキャラクターの ID。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        UniTask<IReadOnlyList<MemoryRecord>> ReadUnfilledAsync(Guid personaId, CancellationToken cancellationToken);

        /// <summary>保存してある記憶に、渡した記憶に付いている重要度と埋め込みを書く。付いていないものは、書き換えない。</summary>
        /// <remarks>保存先にない番号の記憶なら、何もしない。</remarks>
        /// <param name="memory">重要度か埋め込みを付けた記憶。保存先から読んだ記憶から作る。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <exception cref="ArgumentException">記憶がないか、まだ保存していない記憶（番号が 0）である。</exception>
        UniTask UpdateImportanceAndEmbeddingAsync(MemoryRecord memory, CancellationToken cancellationToken);

        /// <summary>キャラクターの発言のうち、まだ記憶にしていないものを、番号と区切りを付けて、話した順に読む。</summary>
        /// <param name="personaId">発言を読むキャラクターの ID。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        UniTask<IReadOnlyList<NumberedUtterance>> ReadUnsummarizedUtterancesAsync(
            Guid personaId, CancellationToken cancellationToken);

        /// <summary>返事のあとの判断で分かった、会話の区切りを足す。同じ区切りは、2 度足しても 1 つである。</summary>
        /// <remarks>
        /// 返事は、保存されている、同じ時刻のキャラクターの発言のうち、いちばん新しいものとして見つける。
        /// 見つからない発言には、区切りを足さない。
        /// </remarks>
        /// <param name="reply">判断した返事。保存したあとのキャラクターの発言を渡す。</param>
        /// <param name="newConversationStarted">
        /// 返事より前のいちばん新しい利用者の発言から、新しい会話が始まったか。true なら、その利用者の発言の 1 つ前の発言で区切る。
        /// </param>
        /// <param name="conversationEnded">返事で会話が終わったか。true なら、返事で区切る。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <exception cref="ArgumentException">返事がないか、キャラクターの発言ではない。</exception>
        UniTask AddConversationEndsAsync(
            ChatUtterance reply, bool newConversationStarted, bool conversationEnded, CancellationToken cancellationToken);

        /// <summary>
        /// まだ記憶にしていない発言があれば、いちばん新しい発言で、会話を区切る。起動のときに、区切られないまま残った会話を閉じるのに使う。
        /// </summary>
        /// <param name="personaId">会話を区切るキャラクターの ID。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        UniTask EndOpenConversationAsync(Guid personaId, CancellationToken cancellationToken);

        /// <summary>会話の記憶がまとめた発言を、話した順に読む。</summary>
        /// <param name="memory">会話の記憶。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <exception cref="ArgumentException">記憶がないか、発言の範囲を持っていない。</exception>
        UniTask<IReadOnlyList<ChatUtterance>> ReadSummarizedUtterancesAsync(
            MemoryRecord memory, CancellationToken cancellationToken);

        /// <summary>
        /// キャラクターの記憶のうち、重要度が付き、渡したモデルで作った埋め込みが付いたものを、<see cref="ReadAsync"/> と同じ順に読む。
        /// </summary>
        /// <param name="personaId">記憶を読むキャラクターの ID。</param>
        /// <param name="embeddingModelName">埋め込みを作ったモデルの名前。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        UniTask<IReadOnlyList<MemoryRecord>> ReadRetrievableAsync(
            Guid personaId, string embeddingModelName, CancellationToken cancellationToken);

        /// <summary>キャラクターの記憶のうち、渡したモデルと違うモデルで作った埋め込みが付いたものを、<see cref="ReadAsync"/> と同じ順に読む。</summary>
        /// <remarks>重要度の有無は問わない。埋め込みがまだない記憶は読まない。</remarks>
        /// <param name="personaId">記憶を読むキャラクターの ID。</param>
        /// <param name="embeddingModelName">今のモデルの名前。この名前でない埋め込みが付いたものを読む。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        UniTask<IReadOnlyList<MemoryRecord>> ReadEmbeddedByOtherModelsAsync(
            Guid personaId, string embeddingModelName, CancellationToken cancellationToken);

        /// <summary>渡した記憶のすべての、最後に使った時刻を書く。片方だけが残らないように、1 回で書く。</summary>
        /// <remarks>保存先にない番号の記憶は、何もしない。</remarks>
        /// <param name="memories">最後に使った時刻を書く記憶。保存先から読んだ記憶を渡す。</param>
        /// <param name="lastUsed">書く時刻。PC の現地の時刻で渡す。秒より細かい部分は切り捨てる。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <exception cref="ArgumentException">記憶の一覧がないか、まだ保存していない記憶を含むか、時刻が UTC である。</exception>
        UniTask UpdateLastUsedAsync(
            IReadOnlyList<MemoryRecord> memories, DateTime lastUsed, CancellationToken cancellationToken);

        /// <summary>
        /// キャラクターの記憶のうち、作った時刻の新しいほうから件数までを、<see cref="ReadAsync"/> と同じ順に読む。
        /// 重要度と埋め込みの有無は問わない。最後に使った時刻は書かない。
        /// </summary>
        /// <param name="personaId">記憶を読むキャラクターの ID。</param>
        /// <param name="count">読む件数の上限。1 以上。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <exception cref="ArgumentOutOfRangeException">件数が 1 より小さい。</exception>
        UniTask<IReadOnlyList<MemoryRecord>> ReadLatestAsync(Guid personaId, int count, CancellationToken cancellationToken);

        /// <summary>キャラクターの記憶の、いちばん大きい番号を読む。種類と、重要度と埋め込みの有無は問わない。</summary>
        /// <param name="personaId">記憶を読むキャラクターの ID。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>いちばん大きい番号。記憶がなければ 0。</returns>
        UniTask<long> ReadLastSeqAsync(Guid personaId, CancellationToken cancellationToken);

        /// <summary>
        /// キャラクターの内省の記憶のうち、番号が範囲の中にあるものを、番号の大きいほうから件数まで選び、<see cref="ReadAsync"/> と同じ順に読む。
        /// 重要度と埋め込みの有無は問わない。最後に使った時刻は書かない。
        /// </summary>
        /// <param name="personaId">記憶を読むキャラクターの ID。</param>
        /// <param name="afterSeq">範囲の下の端。この番号より大きいものを読む。0 以上。</param>
        /// <param name="upToSeq">範囲の上の端。この番号までを読む。<paramref name="afterSeq"/> 以上。</param>
        /// <param name="count">読む件数の上限。1 以上。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <exception cref="ArgumentOutOfRangeException">番号か件数が、決まりに合わない。</exception>
        UniTask<IReadOnlyList<MemoryRecord>> ReadReflectionsAsync(
            Guid personaId, long afterSeq, long upToSeq, int count, CancellationToken cancellationToken);

        /// <summary>キャラクターの観察のうち、まだ内省に数えていないものの、重要度の合計と、いちばん大きい番号を読む。</summary>
        /// <remarks>
        /// 数えるのは、重要度の付いた観察で、番号が、最後の内省で数えた所より大きいものだけである。内省をしたことがなければ、すべての観察を数える。
        /// </remarks>
        /// <param name="personaId">数えるキャラクターの ID。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        UniTask<UnreflectedImportance> ReadUnreflectedAsync(Guid personaId, CancellationToken cancellationToken);

        /// <summary>
        /// 内省の記憶を足し、根拠の記憶へのつながりを残し、内省に数えた所を進める。3 つを、どれかだけが残らないように書く。
        /// </summary>
        /// <param name="reflection">足す内省の記憶。番号は見ない。</param>
        /// <param name="evidence">根拠にした記憶の番号。そのキャラクターの記憶の番号を 1 つ以上渡す。重なりは 1 つにする。</param>
        /// <param name="countedUpTo">この内省で数えた観察の、いちばん大きい番号。今の値より小さければ、今の値のままにする。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>保存先が付けた番号を入れた内省の記憶。</returns>
        /// <exception cref="ArgumentException">
        /// 記憶が内省でないか、根拠の番号が空か、そのキャラクターの記憶にない番号を含むか、数えた所が 0 より小さい。何も書かない。
        /// </exception>
        UniTask<MemoryRecord> AddReflectionAsync(
            MemoryRecord reflection, IReadOnlyList<long> evidence, long countedUpTo, CancellationToken cancellationToken);

        /// <summary>内省の記憶が根拠にした記憶を、<see cref="ReadAsync"/> と同じ順に読む。</summary>
        /// <param name="reflection">保存してある内省の記憶。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <exception cref="ArgumentException">記憶がないか、内省でないか、まだ保存していない。</exception>
        UniTask<IReadOnlyList<MemoryRecord>> ReadEvidenceAsync(MemoryRecord reflection, CancellationToken cancellationToken);

        /// <summary>キャラクターの、利用者との関係のまとめを読む。</summary>
        /// <param name="personaId">まとめを読むキャラクターの ID。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>まとめ。まだ保存していなければ null。</returns>
        UniTask<RelationshipSummary> ReadRelationshipAsync(Guid personaId, CancellationToken cancellationToken);

        /// <summary>利用者との関係のまとめを保存する。そのキャラクターのまとめがあれば、置き換える。</summary>
        /// <param name="summary">保存するまとめ。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <exception cref="ArgumentNullException">まとめがない。</exception>
        UniTask SaveRelationshipAsync(RelationshipSummary summary, CancellationToken cancellationToken);
    }
}
