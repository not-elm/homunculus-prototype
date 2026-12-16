using UnityEngine;
using UnityEngine.EventSystems;

namespace Hmcs.PlanView.Tests.Player
{
    /// <summary>キャラクターの代わりの形に届いた左クリックを数える。</summary>
    internal sealed class ClickProbe : MonoBehaviour, IPointerClickHandler
    {
        /// <summary>届いた左クリックの数。</summary>
        internal int LeftClicks { get; private set; }

        /// <summary>左のボタンのクリックなら、数える。</summary>
        /// <param name="eventData">届いたクリック。</param>
        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left) LeftClicks++;
        }
    }
}
