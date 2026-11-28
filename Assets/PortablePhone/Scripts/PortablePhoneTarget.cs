using System.Collections.Generic;
using UnityEngine;

namespace PortablePhone
{
    [DisallowMultipleComponent]
    public sealed class PortablePhoneTarget : MonoBehaviour, IInteractable
    {
        [SerializeField] string contentResource = "PortablePhoneData/Example";
        [SerializeField] string wallpaperSprite = "wallpaper_ocean";
        [SerializeField] bool lightWallpaper;
        [SerializeField] bool benchGallery;
        [SerializeField] Behaviour[] disableWhileOpen;
        [SerializeField] bool hideModelWhileOpen = true;
        [Tooltip("이 폰만의 잠금 화면 알림. 형식: 앱 이름|날짜|본문|아이콘색(#RRGGBB)")]
        [SerializeField] List<string> lockNotifications = new List<string>();
        [Tooltip("켜면 잠금 화면을 눌러도 홈 화면으로 넘어가지 않음")]
        [SerializeField] bool lockOnly;

        PhoneContent content;

        public void Interact() => Inspect();

        // Call this from the map controller after a successful interaction raycast.
        public void Inspect()
        {
            if (!Application.isPlaying || PhoneUI.IsOpen || PhoneUI.JustClosed ||
                PhotoViewer.IsShowing || MailApp.IsOpen || InspectTarget.Active != null) return;

            if (content == null)
            {
                content = PhoneDataLoader.Load(contentResource);
                if (content != null && (benchGallery || wallpaperSprite == "wallpaper_cat"))
                {
                    var benchContent = PhoneDataLoader.Load("PortablePhoneData/Bench");
                    if (benchContent != null) content.conversations = benchContent.conversations;
                }
            }
            if (content == null) return;
            content.lockNotifications = lockNotifications;
            content.lockOnly = lockOnly;

            var renderers = GetComponentsInChildren<Renderer>();
            Vector3 origin = renderers.Length > 0 ? renderers[0].bounds.center : transform.position;
            var hidden = new List<Renderer>();
            if (hideModelWhileOpen)
            {
                foreach (var renderer in renderers)
                {
                    if (!renderer.enabled) continue;
                    renderer.enabled = false;
                    hidden.Add(renderer);
                }
            }

            PhoneUI.Get().Open(content, disableWhileOpen, origin, wallpaperSprite, lightWallpaper, () =>
            {
                foreach (var renderer in hidden)
                    if (renderer != null) renderer.enabled = true;
            }, benchGallery);
        }
    }
}
