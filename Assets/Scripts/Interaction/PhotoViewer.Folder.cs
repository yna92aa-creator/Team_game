using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public partial class PhotoViewer
{
    [SerializeField] Texture closedFolderArt;
    [SerializeField] Texture openFolderArt;
    RawImage folderFront;
    RawImage folderSpread;
    float folderTurn;

    void BuildFolder()
    {
        photoRt.GetComponent<RawImage>().enabled = false;
        folderSpread = CreateFolderImage("Open Assignment Photo", openFolderArt, new Vector2(1f, .5f));
        folderFront = CreateFolderImage("Closed Assignment Photo", closedFolderArt, new Vector2(0f, .5f));
        folderSpread.GetComponent<Button>().onClick.AddListener(() => TurnFolder(false));
        folderFront.GetComponent<Button>().onClick.AddListener(() => TurnFolder(true));
    }

    RawImage CreateFolderImage(string label, Texture texture, Vector2 pivot)
    {
        var image = new GameObject(label, typeof(RectTransform)).AddComponent<RawImage>();
        var rect = image.rectTransform;
        rect.SetParent(card, false);
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.pivot = pivot;
        image.texture = texture;
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.None;
        return image;
    }

    void LayoutFolder(float aspect, float maxW, float maxH)
    {
        float spreadAspect = openFolderArt != null ? openFolderArt.width / (float)openFolderArt.height : aspect;
        float frontAspect = closedFolderArt != null ? closedFolderArt.width / (float)closedFolderArt.height : aspect;
        float spreadHeight = Mathf.Min(maxH, maxW / spreadAspect);
        float spreadWidth = spreadHeight * spreadAspect;
        float frontWidth = Mathf.Min(spreadWidth * .64f, spreadHeight * frontAspect) * .84f;
        float coverProjection = Mathf.Max(0f, Mathf.Cos(Mathf.PI * folderTurn));
        float reveal = Mathf.Lerp(.5f, 1f, folderTurn);
        float spreadAlpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.08f, .48f, folderTurn));

        folderSpread.rectTransform.anchoredPosition = new Vector2(spreadWidth * .5f, 0f);
        folderSpread.rectTransform.sizeDelta = new Vector2(spreadWidth * reveal, spreadHeight);
        folderSpread.uvRect = new Rect(1f - reveal, 0f, reveal, 1f);
        folderSpread.color = new Color(1f, 1f, 1f, spreadAlpha);
        folderSpread.raycastTarget = spreadAlpha > .1f;

        folderFront.rectTransform.anchoredPosition =
            new Vector2(Mathf.Lerp(-frontWidth * .5f, 0f, Mathf.Clamp01(folderTurn * 2f)), 0f);
        folderFront.rectTransform.sizeDelta = new Vector2(frontWidth * coverProjection, frontWidth / frontAspect);
        folderFront.gameObject.SetActive(coverProjection > .001f);
    }

    void TurnFolder(bool open)
    {
        if (!busy) StartCoroutine(AnimateFolder(open ? 1f : 0f));
    }

    IEnumerator AnimateFolder(float target)
    {
        busy = true;
        float start = folderTurn;
        const float turnSeconds = .55f;
        for (float elapsed = 0f; elapsed < turnSeconds; elapsed += Time.unscaledDeltaTime)
        {
            folderTurn = Mathf.SmoothStep(start, target, elapsed / turnSeconds);
            Layout();
            yield return null;
        }
        folderTurn = target;
        Layout();
        busy = false;
    }
}
