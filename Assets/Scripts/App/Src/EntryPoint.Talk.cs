using System.Collections.Generic;
using Hmcs.Talk;
using UnityEngine;

namespace Hmcs.App
{
    public partial class EntryPoint
    {
        /// <summary>メニューの「話しかける」で開く、会話の画面。シーンでつなぐ。</summary>
        [SerializeField] TalkView talkView;

        readonly TalkPartner talkPartner = new TalkPartner();

        /// <summary>メニューに「話しかける」を足す。会話の画面がつながれていないか、API キーがなければ、ログで知らせて、足さない。</summary>
        /// <param name="trunk">キャラクターの頭と胴の当たり判定。会話の画面を、この横に出す。</param>
        void AddTalkItem(IReadOnlyList<Collider> trunk)
        {
            if (CanTalk()) menu.AddItem("話しかける", () => OpenTalk(trunk));
        }

        bool CanTalk()
        {
            if (talkView == null)
            {
                Debug.LogWarning($"{LogPrefix} 会話の画面がつながれていないので、メニューに「話しかける」を出さない。");
                return false;
            }

            if (ApiKeySource.Find() != null) return true;

            Debug.LogWarning(
                $"{LogPrefix} API キーが見つからないので、メニューに「話しかける」を出さない。環境変数 {ApiKeySource.VariableName} に入れる。");
            return false;
        }

        void OpenTalk(IReadOnlyList<Collider> trunk)
        {
            var eventCamera = Camera.main;
            if (eventCamera == null)
            {
                Debug.LogWarning($"{LogPrefix} キャラクターを映すカメラが見つからないので、会話の画面を開かない。");
                return;
            }

            talkView.Open(trunk, eventCamera, talkPartner.ReplyAsync);
        }
    }
}
