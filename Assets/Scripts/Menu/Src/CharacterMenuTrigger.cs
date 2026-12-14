using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Hmcs.Menu
{
    /// <summary>キャラクターの右クリックを見分けて、メニューを開く。キャラクターのルートに付ける。</summary>
    /// <remarks>
    /// クリックは、シーンの <see cref="EventSystem"/> から届く。キャラクターを映すカメラに <see cref="PhysicsRaycaster"/> が、
    /// キャラクターの中に当たり判定が要る。
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class CharacterMenuTrigger : MonoBehaviour, IPointerClickHandler
    {
        CharacterMenu menu;
        IReadOnlyList<Collider> trunk;

        /// <summary>キャラクターに付けて、右クリックでメニューが開くようにする。</summary>
        /// <param name="character">キャラクターのルート。この中のどの当たり判定の右クリックでも開く。</param>
        /// <param name="menu">開くメニュー。</param>
        /// <param name="trunk">キャラクターの頭と胴の当たり判定。メニューを、この横に出す。1 つ以上要る。</param>
        /// <exception cref="ArgumentException">頭と胴の当たり判定が 1 つもない。</exception>
        public static void Attach(GameObject character, CharacterMenu menu, IReadOnlyList<Collider> trunk)
        {
            if (character == null) throw new ArgumentNullException(nameof(character));
            if (menu == null) throw new ArgumentNullException(nameof(menu));
            if (trunk == null) throw new ArgumentNullException(nameof(trunk));
            if (trunk.Count == 0) throw new ArgumentException("頭と胴の当たり判定がありません。", nameof(trunk));

            var trigger = character.AddComponent<CharacterMenuTrigger>();
            trigger.menu = menu;
            trigger.trunk = trunk;
        }

        /// <summary>右のボタンのクリックなら、メニューを開く。</summary>
        /// <param name="eventData">届いたクリック。</param>
        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Right) return;

            menu.Open(trunk, eventData.pressEventCamera);
        }
    }
}
