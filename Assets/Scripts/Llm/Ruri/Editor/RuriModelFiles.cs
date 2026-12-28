using System;
using System.IO;
using System.Security.Cryptography;

namespace Hmcs.Llm.Ruri.Editor
{
    /// <summary>モデルのファイルを取ってきて、中身を確かめ、アプリが読む形に変えて置く。</summary>
    /// <remarks>確かめるまでは、アプリが読む場所に何も置かない。</remarks>
    internal sealed class RuriModelFiles
    {
        readonly RuriManifest manifest;
        readonly string workFolder;
        readonly string outputFolder;
        readonly Action<string, string> download;
        readonly Action<string, string> convert;

        /// <summary>控えと、置き場所と、取り方と、変え方から作る。</summary>
        /// <param name="manifest">取るファイルと、できるファイルの控え。</param>
        /// <param name="workFolder">取ったファイルと、変えたファイルを置いておくフォルダー。</param>
        /// <param name="outputFolder">アプリが読むフォルダー。</param>
        /// <param name="download">URL と保存先のパスを受け取って、ファイルを取ってくる処理。</param>
        /// <param name="convert">ONNX のパスと保存先のパスを受け取って、アプリが読む形に変える処理。</param>
        internal RuriModelFiles(
            RuriManifest manifest, string workFolder, string outputFolder,
            Action<string, string> download, Action<string, string> convert)
        {
            this.manifest = manifest;
            this.workFolder = workFolder;
            this.outputFolder = outputFolder;
            this.download = download;
            this.convert = convert;
        }

        string OutputModel => Path.Combine(outputFolder, RuriFiles.Model);

        string OutputTokenizer => Path.Combine(outputFolder, RuriFiles.Tokenizer);

        string OutputLicense => Path.Combine(outputFolder, RuriFiles.License);

        /// <summary>今の控えのとおりのファイルが、アプリが読む場所にそろっているかを調べる。</summary>
        internal bool AreReady()
        {
            return HasContent(OutputTokenizer, manifest.Tokenizer.Hash)
                && HasContent(OutputLicense, HashOf(manifest.LicensePath))
                && HasContent(OutputModel, manifest.ModelHash);
        }

        /// <summary>ファイルを取って、確かめて、変えて、アプリが読む場所に置く。</summary>
        /// <exception cref="InvalidDataException">取ったファイルか、変えたファイルの中身が、控えと違う。</exception>
        internal void Prepare()
        {
            Directory.CreateDirectory(workFolder);
            var onnx = Fetch(manifest.Onnx);
            var tokenizer = Fetch(manifest.Tokenizer);
            var model = Path.Combine(workFolder, RuriFiles.Model);
            convert(onnx, model);
            RequireContent(model, manifest.ModelHash);

            Directory.CreateDirectory(outputFolder);
            File.Copy(tokenizer, OutputTokenizer, true);
            File.Copy(manifest.LicensePath, OutputLicense, true);
            File.Copy(model, OutputModel, true);
            File.Delete(model);
        }

        /// <summary>ファイルを取って、中身を確かめる。同じ中身のものを前に取っていれば、取らない。</summary>
        /// <param name="source">取るファイル。</param>
        /// <returns>取ったファイルのパス。</returns>
        string Fetch(RuriDownload source)
        {
            var path = Path.Combine(workFolder, source.FileName);
            if (HasContent(path, source.Hash)) return path;

            download(source.Address, path);
            RequireContent(path, source.Hash);
            return path;
        }

        static void RequireContent(string path, string hash)
        {
            if (HasContent(path, hash)) return;

            File.Delete(path);
            throw new InvalidDataException($"{Path.GetFileName(path)} の中身が、控えた値と違います。");
        }

        static bool HasContent(string path, string hash)
        {
            return File.Exists(path) && HashOf(path) == hash;
        }

        static string HashOf(string path)
        {
            using var algorithm = SHA256.Create();
            using var stream = File.OpenRead(path);
            return BitConverter.ToString(algorithm.ComputeHash(stream)).Replace("-", string.Empty).ToLowerInvariant();
        }
    }
}
