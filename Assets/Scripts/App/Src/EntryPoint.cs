using UnityEngine;
using UniVRM10;

namespace Hmcs.App
{
    public partial class EntryPoint : MonoBehaviour
    {
        [SerializeField] private string vrmPath;

        private async void Start()
        {
            LimitFramesInBackground();
            LiveAsync(destroyCancellationToken).Forget();

            var instance = await Vrm10.LoadPathAsync(
                CharacterFile.Choose(vrmPath),
                ct: destroyCancellationToken,
                vrmMetaInformationCallback: (thumbnail, vrm10Meta, vrm0Meta) =>
                    Debug.Log(vrm10Meta != null ? vrm10Meta.Name : vrm0Meta?.title)
            );
            ConnectMenu(instance);
            GiveBody(instance);
        }
    }
}