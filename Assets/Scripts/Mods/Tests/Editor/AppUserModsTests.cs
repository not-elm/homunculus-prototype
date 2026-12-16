using System.IO;
using Hmcs.Mods.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Hmcs.Mods.Tests.Editor
{
    /// <summary>SDK が答える、アプリの利用者の MOD のフォルダーが、アプリの読む場所と同じであることを確かめる。</summary>
    /// <remarks>アプリの会社名か製品名を変えて、SDK の定数を変え忘れると、ここが落ちる。</remarks>
    public sealed class AppUserModsTests
    {
        /// <summary>アプリのプロジェクトでは、エディターのデータの保存先の下の、利用者の MOD のフォルダーと同じ場所である。</summary>
        [Test]
        public void Folder_InAppProject_IsWhereAppReadsUserMods()
        {
            var read = Path.GetFullPath(Path.Combine(Application.persistentDataPath, UserMods.FolderName));

            Assert.That(Path.GetFullPath(AppUserMods.Folder), Is.EqualTo(read));
        }
    }
}
