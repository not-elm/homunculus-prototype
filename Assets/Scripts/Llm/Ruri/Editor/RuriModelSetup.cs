using System;
using System.IO;
using System.Net;
using Unity.InferenceEngine;
using UnityEditor;
using UnityEngine;

namespace Hmcs.Llm.Ruri.Editor
{
    /// <summary>埋め込みのモデルのファイルを、アプリが読む場所に用意する。</summary>
    /// <remarks>
    /// ファイルは Git に入れていない。初めて開いたプロジェクトでは、メニューから 1 度用意する。
    /// アプリのビルドは、先に <see cref="TryPrepare"/> を呼ぶ。もう用意してあれば、通信しない。
    /// </remarks>
    public static class RuriModelSetup
    {
        const string LogPrefix = "[Embedding]";
        const string MenuPath = "Homunculus/埋め込みのモデルを用意";
        const string WorkFolder = "Library/Homunculus/ruri-v3-30m";
        const string ImportFolder = "Assets/RuriModelImport";

        /// <summary>モデルのファイルを用意する。結果と、失敗の理由は、ログに出る。</summary>
        /// <returns>用意できたか、もう用意してあれば true。</returns>
        public static bool TryPrepare()
        {
            return TryPrepare(new RuriModelFiles(RuriManifest.Current, WorkFolder, RuriFiles.FolderPath, Download, Convert));
        }

        /// <summary>渡した道具で、ファイルを用意する。</summary>
        /// <param name="files">ファイルを用意する道具。</param>
        /// <returns>用意できたか、もう用意してあれば true。</returns>
        internal static bool TryPrepare(RuriModelFiles files)
        {
            try
            {
                if (files.AreReady()) return true;

                files.Prepare();
                Debug.Log($"{LogPrefix} 埋め込みのモデルを用意した。");
                return true;
            }
            catch (Exception error)
            {
                Debug.LogError($"{LogPrefix} 埋め込みのモデルを用意できなかった（{error.GetType().Name}: {error.Message}）。");
                return false;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        [MenuItem(MenuPath)]
        static void PrepareFromMenu()
        {
            if (!TryPrepare()) return;

            AssetDatabase.Refresh();
            Debug.Log($"{LogPrefix} 埋め込みのモデルは、使えるようになっている。");
        }

        [MenuItem(MenuPath, true)]
        static bool CanPrepareFromMenu()
        {
            return !EditorApplication.isPlayingOrWillChangePlaymode;
        }

        static void Download(string address, string path)
        {
            ShowProgress($"{Path.GetFileName(path)} を取っている…", 0.2f);
            using var client = new WebClient();
            client.DownloadFile(address, path);
        }

        /// <summary>ONNX を、一時のアセットとして読み込んで、アプリが読む形で書き出す。</summary>
        /// <param name="onnxPath">ONNX のファイル。</param>
        /// <param name="outputPath">書き出す先。</param>
        static void Convert(string onnxPath, string outputPath)
        {
            ShowProgress("モデルを変換している…", 0.8f);
            var assetPath = $"{ImportFolder}/{Path.GetFileName(onnxPath)}";
            try
            {
                Directory.CreateDirectory(ImportFolder);
                File.Copy(onnxPath, assetPath, true);
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
                ModelWriter.Save(outputPath, ModelLoader.Load(AssetDatabase.LoadAssetAtPath<ModelAsset>(assetPath)));
            }
            finally
            {
                AssetDatabase.DeleteAsset(ImportFolder);
            }
        }

        static void ShowProgress(string text, float progress)
        {
            EditorUtility.DisplayProgressBar("埋め込みのモデルの用意", text, progress);
        }
    }
}
