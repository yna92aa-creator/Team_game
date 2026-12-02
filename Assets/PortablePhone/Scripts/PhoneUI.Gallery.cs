using UnityEngine;
using UnityEngine.UI;

namespace PortablePhone
{
    public partial class PhoneUI
    {
        bool benchGallery;
        GameObject galleryPage, galleryPhotoPage;
        RawImage galleryPhoto;

        void BuildGallery()
        {
            galleryPage = Page("Gallery");
            BuildPhonePageHeader(galleryPage.transform, "갤러리", ShowHome);
            var album = galleryPage.transform;
            Txt(album, "9월 29일", 34, 191, 724, 58, 31, Dark, TextAnchor.MiddleLeft, true);
            AddGalleryTile(album, "StationSelfie", 34, 262);
            AddGalleryTile(album, "TicketCheck", 406, 262);
            Txt(album, "9월 15일", 34, 659, 724, 58, 31, Dark, TextAnchor.MiddleLeft, true);
            AddGalleryTile(album, "NightSky", 34, 730);

            galleryPhotoPage = Page("GalleryPhoto");
            BuildPhonePageHeader(galleryPhotoPage.transform, "사진", () => SetPage(galleryPage));
            galleryPhoto = NewRect("Photo", galleryPhotoPage.transform).gameObject.AddComponent<RawImage>();
            galleryPhoto.raycastTarget = false;
        }

        void BuildPhonePageHeader(Transform page, string title, UnityEngine.Events.UnityAction back)
        {
            var arrow = Txt(page, "‹", 14, 97, 70, 80, 64, Dark, TextAnchor.MiddleCenter, false);
            arrow.raycastTarget = true;
            Btn(arrow, () =>
            {
                PlayBackSound();
                back();
            }, playTap: false);
            Txt(page, title, 88, 104, 640, 66, 40, Dark, TextAnchor.MiddleLeft, true);
        }

        void AddGalleryTile(Transform parent, string resource, float x, float y)
        {
            const float size = 352f;
            var tile = Img(parent, resource, x, y, size, size, null, Color.white, true);
            var texture = Resources.Load<Texture2D>("BenchGallery/" + resource);
            if (texture == null) return;
            var image = NewRect("Thumbnail", tile.transform).gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            FitGalleryImage(image, texture, 0f, 0f, size, size);
            Btn(tile, () =>
            {
                if (benchGallery && resource == "StationSelfie") global::DetectiveNotebook.DiscoverDeviceNote("phone", 2);
                if (benchGallery && resource == "TicketCheck") global::DetectiveNotebook.DiscoverDeviceNote("phone", 3);
                galleryPhoto.texture = texture;
                FitGalleryImage(galleryPhoto, texture, 18f, 193f, SW - 36f, NavY - 225f);
                SetPage(galleryPhotoPage);
            });
        }

        void ShowGallery()
        {
            if (benchGallery) SetPage(galleryPage);
            else Toast("저장된 사진이 없습니다");
        }

        static void FitGalleryImage(RawImage image, Texture texture, float x, float y, float width, float height)
        {
            float scale = Mathf.Min(width / texture.width, height / texture.height);
            float w = texture.width * scale, h = texture.height * scale;
            Place(image.rectTransform, x + (width - w) * .5f, y + (height - h) * .5f, w, h);
        }
    }
}
