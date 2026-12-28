namespace Hmcs.Llm.Ruri.Editor
{
    /// <summary>アプリが読むファイルを作るための、取るファイルと、できるファイルの控え。</summary>
    internal sealed class RuriManifest
    {
        /// <summary>今使っている版の控え。</summary>
        /// <remarks>
        /// できるモデルの値は、com.unity.ai.inference 2.6.1 で変換したものである。パッケージの版を上げたら、
        /// 参照の値とのテスト（<c>RuriEmbeddingsTests</c>）を通してから替える。
        /// </remarks>
        internal static RuriManifest Current => new RuriManifest(
            new RuriDownload(
                "https://huggingface.co/onnx-community/ruri-v3-30m-ONNX/resolve/1b41a27f31213fc55a9c4653c067770e39406408/onnx/model.onnx",
                "model.onnx",
                "5ffd75c4d39c2d783efc46f45c1b5c9b0e19699e2b2b60396ae45dbd7d8ef869"),
            new RuriDownload(
                "https://huggingface.co/cl-nagoya/ruri-v3-30m/resolve/24899e5de370b56d179604a007c0d727bf144504/tokenizer.json",
                "tokenizer.json",
                "0a94ac9a0a02c067bdef25b72ae9f4ee33f48f552e55988d444f6d25eeb1d062"),
            "4ce8cc4c852bff3611eab68c3b894e94e0883ebdb5cfd7913118ddd1ab8393e5",
            "Assets/Scripts/Llm/Ruri/Editor/ruri-v3-30m-LICENSE.txt");

        /// <summary>取るファイルと、できるファイルの控えから作る。</summary>
        /// <param name="onnx">変換する前のモデル。</param>
        /// <param name="tokenizer">文字の区切りの表。</param>
        /// <param name="modelHash">変換したモデルの SHA-256。小文字の 16 進で書く。</param>
        /// <param name="licensePath">同梱するライセンスの文のファイル。</param>
        internal RuriManifest(RuriDownload onnx, RuriDownload tokenizer, string modelHash, string licensePath)
        {
            Onnx = onnx;
            Tokenizer = tokenizer;
            ModelHash = modelHash;
            LicensePath = licensePath;
        }

        /// <summary>変換する前のモデル。</summary>
        internal RuriDownload Onnx { get; }

        /// <summary>文字の区切りの表。</summary>
        internal RuriDownload Tokenizer { get; }

        /// <summary>変換したモデルの SHA-256。小文字の 16 進。</summary>
        internal string ModelHash { get; }

        /// <summary>同梱するライセンスの文のファイル。</summary>
        internal string LicensePath { get; }
    }
}
