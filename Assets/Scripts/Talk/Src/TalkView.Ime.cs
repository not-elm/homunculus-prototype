using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hmcs.Talk
{
    public sealed partial class TalkView
    {
        const float ImeGap = 4f;

        CancellationTokenSource imePlacing;

        void StartPlacingIme()
        {
            imePlacing = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            PlaceImeEveryFrameAsync(imePlacing.Token).Forget();
        }

        void StopPlacingIme()
        {
            imePlacing?.Cancel();
            imePlacing?.Dispose();
            imePlacing = null;
        }

        /// <summary>開いている間、フレームの終わりごとに、IME が変換の候補を出す位置を、入力欄の並びの下へ置き直す。</summary>
        /// <remarks>
        /// 入力欄は、画面を描くたびに、文字の行の下の端を、候補を出す位置として OS に渡す。入力欄の並びは、行より下まであるので、
        /// そのままでは、候補のウィンドウが並びに重なる。描いたあとで書き換えるので、フレームの終わりを待つ。
        /// </remarks>
        /// <param name="cancellationToken">取り消しの合図。閉じたときに出る。</param>
        async UniTaskVoid PlaceImeEveryFrameAsync(CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                await Awaitable.EndOfFrameAsync(cancellationToken);
                if (IsInputFocused()) Input.compositionCursorPos = ToScreen(talk.panel, ImePlaceInPanel());
            }
        }

        bool IsInputFocused()
        {
            return isPlaced
                && talk.panel?.focusController.focusedElement is VisualElement focused
                && (focused == input || input.Contains(focused));
        }

        Vector2 ImePlaceInPanel()
        {
            var line = input.Q<TextElement>();
            var caret = line.LocalToWorld(input.textSelection.cursorPosition);
            return new Vector2(caret.x, entry.worldBound.yMax + ImeGap);
        }

        /// <summary>パネルの座標を、左上を原点とする画面のピクセルに直す。</summary>
        /// <param name="panel">座標の元のパネル。</param>
        /// <param name="place">パネルの座標での位置。</param>
        static Vector2 ToScreen(IPanel panel, Vector2 place)
        {
            var origin = RuntimePanelUtils.ScreenToPanel(panel, Vector2.zero);
            var perPixel = RuntimePanelUtils.ScreenToPanel(panel, Vector2.one) - origin;
            return new Vector2((place.x - origin.x) / perPixel.x, (place.y - origin.y) / perPixel.y);
        }
    }
}
