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
        [SerializeField] Behaviour[] disableWhileOpen;
        [SerializeField] bool hideModelWhileOpen = true;

        PhoneContent content;

        public void Interact() => Inspect();

        // Call this from the map controller after a successful interaction raycast.
        public void Inspect()
        {
            if (!Application.isPlaying || PhoneUI.IsOpen || PhoneUI.JustClosed ||
                PhotoViewer.IsShowing || MailApp.IsOpen || InspectTarget.Active != null) return;

            if (content == null)
                content = PhoneDataLoader.Load(contentResource);
            if (content == null) return;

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
            });
        }
    }
}
