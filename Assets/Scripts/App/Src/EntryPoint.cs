using UnityEngine;
using UniVRM10;

namespace App
{
    public class EntryPoint : MonoBehaviour
    {
        [SerializeField] private string vrmPath;

        private async void Start()
        {
            var instance = await Vrm10.LoadPathAsync(
                vrmPath,
                ct: destroyCancellationToken,
                vrmMetaInformationCallback: (thumbnail, vrm10Meta, vrm0Meta) =>
                    Debug.Log(vrm10Meta != null ? vrm10Meta.Name : vrm0Meta?.title)
            );
        }
    }
}