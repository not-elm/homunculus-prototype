using System;
using System.IO;
using UnityEngine;

namespace Hmcs.Mods.Editor
{
    /// <summary>この PC の、アプリが利用者の MOD を読むフォルダーの場所。</summary>
    /// <remarks>
    /// アプリは、データの保存先の下の <see cref="UserMods.FolderName"/> を読む。データの保存先は、アプリの会社名と製品名から決まる。
    /// MOD の作者のプロジェクトでは、Unity が答えるデータの保存先は、作者のプロジェクトのものなので、ここで、アプリのものを組み立てる。
    /// </remarks>
    public static class AppUserMods
    {
        const string CompanyName = "DefaultCompany";
        const string ProductName = "homunculus";
        const string WindowsLocalLowSuffix = "Low";
        const string MacDataFolder = "Library/Application Support";

        /// <summary>利用者の MOD のフォルダー。MOD は、この直下に、識別子の名前のフォルダーで置く。</summary>
        /// <remarks>フォルダーは、まだないことがある。アプリは、起動のときに作る。</remarks>
        /// <exception cref="PlatformNotSupportedException">エディターが、Windows でも macOS でもない。</exception>
        public static string Folder => Path.Combine(AppDataFolder(), CompanyName, ProductName, UserMods.FolderName);

        static string AppDataFolder()
        {
            switch (Application.platform)
            {
                case RuntimePlatform.WindowsEditor:
                    return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) + WindowsLocalLowSuffix;
                case RuntimePlatform.OSXEditor:
                    return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), MacDataFolder);
                default:
                    throw new PlatformNotSupportedException(
                        $"アプリの MOD のフォルダーは、Windows と macOS でだけ分かります（{Application.platform}）。");
            }
        }
    }
}
