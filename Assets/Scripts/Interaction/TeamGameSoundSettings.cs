using TMPro;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

internal sealed class TeamGameSoundSettings : MonoBehaviour
{
    const string MusicKey = "Sound.Music";
    const string EffectsKey = "Sound.Effects";
    static readonly Dictionary<AudioSource, (float gain, bool music)> Sources = new();
    static TeamGameSoundSettings active;
    static float musicVolume = 1f, effectsVolume = 1f;
    static readonly Color Gold = new Color32(221, 169, 75, 255);
    static readonly Color Ink = new Color32(248, 231, 197, 255);
    static readonly Color Panel = new Color32(34, 33, 33, 250);
    GameObject settings;
    RectTransform gear;
    Sprite gearFace, gearSprite, knobSprite;

    internal static bool IsOpen => active && active.settings && active.settings.activeInHierarchy;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSettings()
    {
        Sources.Clear();
        active = null;
        musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, 1f));
        effectsVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(EffectsKey, 1f));
    }

    internal static void BuildForEpisode(Component owner, System.Func<bool> canOpen)
    {
        if (!UnityEngine.Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>())
            new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem),
                typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));

        var root = new GameObject("Sound settings canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.transform.SetParent(owner.transform, false);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 300;
        canvas.pixelPerfect = true;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1f;
        root.AddComponent<TeamGameSoundSettings>().Build(root.transform, canOpen);
    }

    internal static void Register(AudioSource source, bool music = false)
    {
        if (!source) return;
        var path = source.gameObject.scene.path;
        if (path != OpeningSequence.TeamGameScenePath && path != OpeningSequence.HotelGymScenePath &&
            path != FirstPersonDetective.RadioScenePath) return;
        if (!Sources.TryGetValue(source, out var entry))
        {
            entry = (source.volume, music);
            Sources.Add(source, entry);
        }
        source.volume = entry.gain * (entry.music ? musicVolume : effectsVolume);
    }

    internal static bool Contains(Vector2 pointer) => active && active.gear &&
        RectTransformUtility.RectangleContainsScreenPoint(active.gear, pointer);

    internal static void Close()
    {
        if (IsOpen)
        {
            active.settings.SetActive(false);
            PlayerPrefs.Save();
        }
    }

    internal void Build(Transform canvas, System.Func<bool> canOpen = null)
    {
        active = this;
        gear = Box("Sound settings button", canvas, 24, 24, 58, 58, Color.white);
        gearFace = MakeGearFace();
        var face = gear.GetComponent<Image>();
        face.sprite = gearFace;
        gearSprite = MakeIcon(true);
        knobSprite = MakeIcon(false);
        var icon = Box("Gear icon", gear, 0, 0, 30, 30, Gold).GetComponent<Image>();
        icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = icon.rectTransform.pivot =
            new Vector2(.5f, .5f);
        icon.rectTransform.anchoredPosition = Vector2.zero;
        icon.sprite = gearSprite;
        icon.raycastTarget = false;
        var toggle = gear.gameObject.AddComponent<Button>();
        toggle.targetGraphic = face;
        toggle.onClick.AddListener(() =>
        {
            if (IsOpen) Close();
            else if (!CaseReportHUD.IsOpen && !PortablePhone.PhoneUI.IsOpen &&
                !DialogueTarget.IsTalking && !PhotoViewer.IsShowing && !MailApp.IsOpen &&
                (canOpen == null || canOpen()))
                settings.SetActive(true);
        });
        var backdrop = Box("Sound settings backdrop", canvas, 0, 0, 0, 0, Color.clear);
        backdrop.anchorMin = Vector2.zero;
        backdrop.anchorMax = Vector2.one;
        backdrop.offsetMin = backdrop.offsetMax = Vector2.zero;
        backdrop.gameObject.AddComponent<Button>().onClick.AddListener(Close);
        var panel = Box("Sound settings panel", backdrop, 24, 96, 452, 190, Panel);
        var border = new Color32(186, 143, 71, 255);
        Box("Top border", panel, 0, 0, 452, 2, border).GetComponent<Image>().raycastTarget = false;
        Box("Bottom border", panel, 0, 188, 452, 2, border).GetComponent<Image>().raycastTarget = false;
        Box("Left border", panel, 0, 2, 2, 186, border).GetComponent<Image>().raycastTarget = false;
        Box("Right border", panel, 450, 2, 2, 186, border).GetComponent<Image>().raycastTarget = false;
        Box("Title divider", panel, 24, 60, 404, 1, new Color32(111, 91, 63, 255))
            .GetComponent<Image>().raycastTarget = false;
        settings = backdrop.gameObject;
        var panelInput = panel.gameObject.AddComponent<Button>();
        panelInput.transition = Selectable.Transition.None;
        panelInput.navigation = new Navigation { mode = Navigation.Mode.None };
        TextAt(panel, "소리 설정", 24, 10, 320, 48, 30, TextAlignmentOptions.MidlineLeft);
        var close = Box("Close sound settings", panel, 394, 9, 48, 48, Color.clear);
        TextAt(close, "×", 0, 0, 48, 48, 38, TextAlignmentOptions.Midline).color = Gold;
        close.gameObject.AddComponent<Button>().onClick.AddListener(Close);
        AddSlider(panel, "배경음악", 68, true);
        AddSlider(panel, "효과음", 123, false);
        settings.SetActive(false);
    }

    void AddSlider(RectTransform panel, string title, float y, bool music)
    {
        TextAt(panel, title, 24, y, 118, 46, 25, TextAlignmentOptions.MidlineLeft);
        var hit = Box(title + " slider", panel, 134, y, 220, 46, Color.clear);
        var track = Box("Track", hit, 9, 20, 202, 5, new Color32(81, 79, 79, 255));
        track.GetComponent<Image>().raycastTarget = false;
        var fill = Box("Fill", track, 0, 0, 0, 0, Gold);
        fill.sizeDelta = Vector2.zero;
        fill.GetComponent<Image>().raycastTarget = false;
        var handleArea = Rect("Handle track", hit, 9, 13.5f, 202, 18);
        var handle = Box("Handle", handleArea, 0, 0, 18, 0, Ink);
        handle.pivot = new Vector2(.5f, .5f);
        var handleImage = handle.GetComponent<Image>();
        handleImage.sprite = knobSprite;
        var percent = TextAt(panel, "", 374, y, 54, 46, 23, TextAlignmentOptions.MidlineRight);
        var slider = hit.gameObject.AddComponent<Slider>();
        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = handle.GetComponent<Image>();
        slider.minValue = 0;
        slider.maxValue = 100;
        slider.wholeNumbers = true;
        slider.SetValueWithoutNotify(Mathf.RoundToInt((music ? musicVolume : effectsVolume) * 100));
        percent.text = $"{slider.value:0}%";
        slider.onValueChanged.AddListener(value =>
        {
            percent.text = $"{value:0}%";
            if (music) musicVolume = value / 100f;
            else effectsVolume = value / 100f;
            PlayerPrefs.SetFloat(music ? MusicKey : EffectsKey, value / 100f);
            var expired = new List<AudioSource>();
            foreach (var entry in Sources)
            {
                if (!entry.Key) expired.Add(entry.Key);
                else if (entry.Value.music == music) entry.Key.volume = entry.Value.gain * value / 100f;
            }
            foreach (var source in expired) Sources.Remove(source);
        });
    }

    void Update()
    {
        if (active == this && IsOpen &&
            UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            Close();
    }

    internal static float EffectsGain => effectsVolume;

    static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(w, h);
        return rect;
    }

    static RectTransform Box(string name, Transform parent, float x, float y, float w, float h, Color color)
    {
        var rect = Rect(name, parent, x, y, w, h);
        rect.gameObject.AddComponent<Image>().color = color;
        return rect;
    }

    static TextMeshProUGUI TextAt(Transform parent, string value, float x, float y, float w, float h, int size, TextAlignmentOptions alignment)
    {
        var text = Rect(value, parent, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
        text.font = DeductionSubmissionUI.InterfaceFont;
        text.text = value;
        text.fontSize = size;
        text.color = new Color32(255, 246, 225, 255);
        text.alignment = alignment;
        text.raycastTarget = false;
        return text;
    }

    static Sprite MakeGearFace()
    {
        const int size = 116;
        const float cornerRadius = 17f;
        const float outline = 3f;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            const float innerExtent = size / 2f - cornerRadius - 1f;
            float dx = Mathf.Abs(x + .5f - size / 2f) - innerExtent;
            float dy = Mathf.Abs(y + .5f - size / 2f) - innerExtent;
            float distance = new Vector2(Mathf.Max(dx, 0f), Mathf.Max(dy, 0f)).magnitude +
                Mathf.Min(Mathf.Max(dx, dy), 0f) - cornerRadius;
            Color color = Color.Lerp(Panel, Gold, Mathf.Clamp01(distance + outline + .5f));
            color.a *= Mathf.Clamp01(.5f - distance);
            pixels[y * size + x] = color;
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f),
            100f, 0, SpriteMeshType.FullRect);
    }

    static Sprite MakeIcon(bool gearIcon)
    {
        const int size = 64;
        var pixels = new Color32[size * size];
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.filterMode = FilterMode.Bilinear;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            var point = new Vector2(x + .5f - size / 2f, y + .5f - size / 2f);
            float radius = point.magnitude;
            float outside = 30f;
            if (gearIcon)
            {
                float sector = Mathf.Repeat(Mathf.Atan2(point.y, point.x) * Mathf.Rad2Deg + 22.5f, 45f) - 22.5f;
                float angle = Mathf.Abs(sector);
                outside = Mathf.Lerp(30f, 23f, Mathf.InverseLerp(9f, 13f, angle));
            }

            float alpha = Mathf.Clamp01(outside - radius + .5f);
            if (gearIcon) alpha *= Mathf.Clamp01(radius - 13f + .5f);
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f));
    }

    void OnDestroy()
    {
        if (gearFace)
        {
            Destroy(gearFace.texture);
            Destroy(gearFace);
        }
        if (gearSprite)
        {
            Destroy(gearSprite.texture);
            Destroy(gearSprite);
        }
        if (knobSprite)
        {
            Destroy(knobSprite.texture);
            Destroy(knobSprite);
        }
    }

    void OnDisable()
    {
        if (active == this && settings && settings.activeSelf)
        {
            settings.SetActive(false);
            PlayerPrefs.Save();
        }
    }
}
