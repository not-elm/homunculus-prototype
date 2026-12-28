using Hmcs.Characters;
using Hmcs.Menu;
using UnityEngine;
using UniVRM10;

namespace Hmcs.App
{
    public partial class EntryPoint
    {
        /// <summary>キャラクターの右クリックで開くメニュー。シーンでつなぐ。</summary>
        [SerializeField] CharacterMenu menu;

        /// <summary>
        /// メニューに項目を足し、キャラクターの右クリックで開くようにする。つながれていなければ、ログで知らせて、メニューなしで続ける。
        /// サインインしていなければ、ChatGPT の画面も開く。
        /// </summary>
        /// <param name="character">読み込んだ直後のキャラクター。</param>
        void ConnectMenu(Vrm10Instance character)
        {
            if (menu == null)
            {
                Debug.LogWarning($"{LogPrefix} メニューがつながれていないので、右クリックしても開かない。");
                return;
            }

            var body = BodyColliders.Attach(
                character.transform, bone => character.TryGetBoneTransform(bone, out var found) ? found : null);
            AddTalkItem(body.Trunk);
            AddPlanItem(body.Trunk);
            AddAccountItems(body.Trunk);
            menu.AddItem("アプリを終了", AppExit.Quit);
            CharacterMenuTrigger.Attach(character.gameObject, menu, body.Trunk);
            InviteToSignInAsync(body.Trunk, destroyCancellationToken).Forget();
        }
    }
}
