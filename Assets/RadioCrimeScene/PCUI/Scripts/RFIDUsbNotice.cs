using UnityEngine;

// 화면 아래쪽에 2초 정도 뜨는 짧은 안내 문구
public class RFIDUsbNotice : MonoBehaviour
{
    const float Duration = 2f, Fade = 0.3f;
    static RFIDUsbNotice instance;

    string message;
    float startTime;
    GUIStyle style;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => instance = null;

    public static void Show(string message)
    {
        if (instance == null) instance = new GameObject("RFIDUsbNotice").AddComponent<RFIDUsbNotice>();
        instance.message = message;
        instance.startTime = Time.unscaledTime;
        instance.enabled = true;
    }

    void Update()
    {
        if (Time.unscaledTime - startTime > Duration) enabled = false;
    }

    void OnGUI()
    {
        float t = Time.unscaledTime - startTime;
        float alpha = Mathf.Clamp01(Mathf.Min(t / Fade, (Duration - t) / Fade));
        if (alpha <= 0f || string.IsNullOrEmpty(message)) return;

        style ??= new GUIStyle(GUI.skin.label) { font = GameFonts.Korean, alignment = TextAnchor.MiddleCenter, wordWrap = true };
        style.fontSize = Mathf.Max(18, Screen.height / 26);   // 휴대폰에서도 읽히는 크기
        float w = Mathf.Min(Screen.width * 0.92f, style.fontSize * 22f);
        float h = style.fontSize * 2.4f;
        var box = new Rect((Screen.width - w) * 0.5f, Screen.height * 0.72f - h * 0.5f, w, h);

        Color prev = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.65f * alpha);
        GUI.DrawTexture(box, Texture2D.whiteTexture);
        style.normal.textColor = new Color(1f, 1f, 1f, alpha);
        GUI.color = Color.white;
        GUI.Label(box, message, style);
        GUI.color = prev;
    }
}
