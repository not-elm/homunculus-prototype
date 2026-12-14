namespace Hmcs.App
{
    /// <summary>アプリを終える。</summary>
    internal static class AppExit
    {
        /// <summary>アプリを終える。利用者には確かめない。Unity エディターでは、再生を止める。</summary>
        internal static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            UnityEngine.Application.Quit();
#endif
        }
    }
}
