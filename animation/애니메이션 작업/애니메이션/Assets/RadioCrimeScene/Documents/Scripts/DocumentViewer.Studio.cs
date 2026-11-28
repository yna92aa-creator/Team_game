using UnityEngine;
using UnityEngine.UI;

// 스튜디오(사건 현장)의 물건들. DocumentViewer 와 같은 도구로 그린다.
public partial class DocumentViewer
{
    public const string StudioBrokenUSB = "studio_broken_usb";   // 시신 옆 바닥의 부서진 USB

    // 시신 옆 바닥에 떨어진 부서진 USB. 라벨은 도윤의 글씨.
    void BuildBrokenUSB()
    {
        Begin(1000, new Color32(46, 44, 50, 255), font, 60);
        float cx = width / 2f, cy = y + 230;

        // 그림자와 몸통 (검은 플라스틱, 오른쪽 끝이 떨어져 나감)
        RotPanel(cx - 70 + 10, cy + 12, 440, 150, -10f, new Color(0, 0, 0, 0.35f));
        var body = RotPanel(cx - 70, cy, 440, 150, -10f, new Color32(34, 34, 38, 255));
        for (int i = 0; i < 5; i++)                                            // 깨진 끝의 들쭉날쭉한 조각
            Shard(body, 432 - (i % 2) * 6, 8 + i * 28, 18 + (i % 2) * 10, 24, new Color32(34, 34, 38, 255));

        // 라벨 스티커 (도윤의 글씨)
        var label = NewRect("Label", body);
        Place(label, 40, 22, 280, 106);
        var li = label.gameObject.AddComponent<Image>();
        li.color = new Color32(246, 244, 236, 255);
        li.raycastTarget = false;
        MakeText(label, "정선희 님 인터뷰", 14, 8, 260, 34, 26, PenBlue, TextAnchor.MiddleLeft, true, true, font);
        MakeText(label, "원본 (무삭제)", 14, 40, 260, 32, 24, PenBlue, TextAnchor.MiddleLeft, false, true, font);
        MakeText(label, "7/29", 14, 70, 260, 30, 22, PenBlue, TextAnchor.MiddleLeft, false, true, font);

        // 떨어져 나간 커넥터 (금속)
        var plug = RotPanel(cx + 250, cy + 70, 120, 62, 28f, new Color32(170, 172, 178, 255));
        var dark = new Color32(60, 60, 66, 255);
        Shard(plug, 28, 16, 20, 12, dark, 0f);
        Shard(plug, 72, 16, 20, 12, dark, 0f);
        Shard(plug, -10, 6, 14, 50, new Color32(34, 34, 38, 255), 0f);        // 커넥터에 붙어 남은 몸통 조각

        y = cy + 200;
        End();
    }

    // 기울어진 판 (cx, cy 는 중심). 자식은 판의 왼쪽 위 기준으로 Place 해서 같이 기울어진다.
    RectTransform RotPanel(float cx, float cy, float w, float h, float angle, Color c)
    {
        var rt = NewRect("Panel", paperRt);
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(cx, -cy);
        rt.sizeDelta = new Vector2(w, h);
        rt.localRotation = Quaternion.Euler(0, 0, angle);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = c;
        img.raycastTarget = false;
        return rt;
    }

    // 작은 조각 (깨진 끝, 커넥터 구멍)
    void Shard(RectTransform parent, float x, float yy, float w, float h, Color c, float angle = 35f)
    {
        var r = NewRect("Shard", parent);
        Place(r, x, yy, w, h);
        r.localRotation = Quaternion.Euler(0, 0, angle);
        var img = r.gameObject.AddComponent<Image>();
        img.color = c;
        img.raycastTarget = false;
    }
}
