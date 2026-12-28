using System;

namespace Hmcs.Llm.Ruri
{
    /// <summary>PC の中で動く ruri-v3-30m で、文章を埋め込みに変える。記憶の文を変える口と、問いを変える口を持つ。</summary>
    /// <remarks>
    /// 通信も API キーも使わない。作った側が持ち主になり、使い終わったら閉じる。どのメンバーも、メインスレッドから呼ぶ。
    /// 2 つの口は、モデルを分け合い、頼まれた順に 1 つずつ計算する。閉じると、途中の頼みは取り消しとして終わる。
    /// モデルのファイルを読めないときは、どの頼みも <see cref="LlmFailureKind.NeedsUserAction"/> の失敗になる。
    /// </remarks>
    public sealed class RuriEmbeddings : IDisposable
    {
        /// <summary>モデルの名前。作った埋め込みと一緒に残す。</summary>
        public const string ModelName = "ruri-v3-30m";

        const string DocumentPrefix = "検索文書: ";
        const string QueryPrefix = "検索クエリ: ";

        readonly RuriEngine engine;

        /// <summary>アプリに同梱したモデルを、裏で読み込み始める。</summary>
        public RuriEmbeddings() : this(RuriFiles.FolderPath)
        {
        }

        /// <summary>渡したフォルダーのモデルを、裏で読み込み始める。テストで使う。</summary>
        /// <param name="folderPath">モデルのファイルのあるフォルダー。</param>
        internal RuriEmbeddings(string folderPath)
        {
            engine = new RuriEngine(folderPath);
            Documents = new RuriEmbeddingModel(engine, DocumentPrefix);
            Queries = new RuriEmbeddingModel(engine, QueryPrefix);
        }

        /// <summary>記憶として探される文を、埋め込みに変える口。</summary>
        public IEmbeddingModel Documents { get; }

        /// <summary>記憶を探す問いを、埋め込みに変える口。</summary>
        public IEmbeddingModel Queries { get; }

        /// <summary>途中の頼みを取り消して、モデルを捨てる。何度呼んでもよい。</summary>
        public void Dispose()
        {
            engine.Dispose();
        }
    }
}
