using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 메일 프로그램 아이콘을 코드로 그려서 만듭니다 (이미지 파일 필요 없음).
/// 선을 부드럽게(안티에일리어싱) 그려서 작게 보여도 깨지지 않습니다.
/// 좌표는 기본 64×64 칸(큰 아이콘은 128×128), 왼쪽 위가 (0,0)입니다.
/// </summary>
public static class MailIcons
{
    const float Stroke = 4.5f;
    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    // ── 도구 모음 ──
    public static Sprite Envelope => Get("envelope", p =>
    {
        p.Poly(true, V(8, 17), V(56, 17), V(56, 47), V(8, 47));
        p.Poly(false, V(9, 18), V(32, 36), V(55, 18));
    });

    public static Sprite Reply => Get("reply", p =>
    {
        p.Arc(28, 50, 24, 0f, 90f);
        p.Seg(28, 26, 13, 26);
        p.Poly(false, V(23, 15), V(12, 26), V(23, 37));
    });

    public static Sprite Forward => Get("forward", p =>
    {
        p.Arc(36, 50, 24, 90f, 180f);
        p.Seg(36, 26, 51, 26);
        p.Poly(false, V(41, 15), V(52, 26), V(41, 37));
    });

    /// <summary>전체답장: 편지지 모양 (모서리가 접힌 종이 + 글줄)</summary>
    public static Sprite LetterPaper => Get("letter", p =>
    {
        p.Poly(true, V(14, 7), V(40, 7), V(51, 18), V(51, 57), V(14, 57));
        p.Poly(false, V(40, 8), V(40, 18), V(50, 18));
        p.Seg(21, 28, 44, 28);
        p.Seg(21, 37, 44, 37);
        p.Seg(21, 46, 36, 46);
    });

    public static Sprite Trash => Get("trash", p =>
    {
        p.Seg(11, 16, 53, 16);
        p.Poly(false, V(25, 16), V(25, 9), V(39, 9), V(39, 16));
        p.Poly(false, V(16, 17), V(19, 56), V(45, 56), V(48, 17));
        p.Seg(27, 25, 27.5f, 48);
        p.Seg(37, 25, 36.5f, 48);
    });

    public static Sprite Folder => Get("folder", p =>
    {
        p.Poly(true, V(8, 18), V(25, 18), V(30, 24), V(56, 24), V(56, 51), V(8, 51));
        p.Seg(9, 29, 55, 29);
    });

    public static Sprite Tag => Get("tag", p =>
    {
        p.Poly(true, V(9, 9), V(33, 9), V(56, 32), V(33, 55), V(9, 31));
        p.Circle(20, 20, 4.5f);
    });

    public static Sprite Search => Get("search", p =>
    {
        p.Circle(27, 27, 15f);
        p.Seg(38, 38, 53, 53, 6f);
    });

    public static Sprite Contacts => Get("messenger_contacts", p =>
    {
        p.Circle(26, 21, 8f);
        p.Arc(26, 46, 14f, 0f, 180f);
        p.Arc(43, 21, 7f, -100f, 100f);
        p.Arc(43, 46, 12f, 0f, 96f);
    });

    public static Sprite SettingsGear => Get("messenger_settings", p =>
    {
        var edge = new Vector2[32];
        for (int i = 0; i < edge.Length; i++)
        {
            float a = i * Mathf.PI * 2f / edge.Length;
            float radius = i % 4 < 2 ? 23f : 17f;
            edge[i] = V(32f + Mathf.Cos(a) * radius, 32f + Mathf.Sin(a) * radius);
        }
        p.Poly(true, edge);
        p.Circle(32, 32, 8f);
    });

    public static Sprite BubbleBody => Get("messenger_bubble", p =>
    {
        for (int y = 0; y < p.Size; y++)
            for (int x = 0; x < p.Size; x++)
            {
                float dx = x + 0.5f - Mathf.Clamp(x + 0.5f, 12f, 52f);
                float dy = y + 0.5f - Mathf.Clamp(y + 0.5f, 12f, 52f);
                p.a[y * p.Size + x] = Mathf.Clamp01(12f - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
            }
    }, border: new Vector4(13f, 13f, 13f, 13f));

    public static Sprite BubbleTail => Get("messenger_bubble_tail", p => p.FillTri(V(0, 30), V(64, 2), V(64, 62)));

    public static Sprite DropDown => Get("dropdown", p => p.FillTri(V(14, 24), V(50, 24), V(32, 44)));

    /// <summary>창 닫기 ✕ (고화질 128칸, 굵게)</summary>
    public static Sprite CloseX => Get("closex", p =>
    {
        p.Seg(26, 26, 102, 102, 24f);
        p.Seg(102, 26, 26, 102, 24f);
    }, 128);

    /// <summary>상태줄: 와이파이 연결됨 (부채꼴 신호, 고화질 128칸)</summary>
    public static Sprite WifiSignal => Get("wifisignal", p =>
    {
        const float cx = 64, cy = 104;
        p.Arc(cx, cy, 82f, 45f, 135f, 32, 15f);
        p.Arc(cx, cy, 56f, 45f, 135f, 24, 15f);
        p.Arc(cx, cy, 30f, 45f, 135f, 16, 15f);
        p.FillCircle(cx, cy, 10f);
    }, 128);

    // ── 왼쪽 메일함 ──
    public static Sprite PaperPlane => Get("plane", p =>
    {
        p.Poly(true, V(7, 29), V(57, 9), V(38, 55), V(29, 36));
        p.Seg(29, 36, 56, 10);
    });

    public static Sprite StarOutline => Get("star", p =>
    {
        var pts = new Vector2[10];
        for (int i = 0; i < 10; i++)
        {
            float r = i % 2 == 0 ? 26f : 11f;
            float ang = (90f + i * 36f) * Mathf.Deg2Rad;
            pts[i] = V(32f + Mathf.Cos(ang) * r, 34f - Mathf.Sin(ang) * r);
        }
        p.Poly(true, pts);
    });

    public static Sprite Warning => Get("warning", p =>
    {
        p.Poly(true, V(32, 8), V(58, 54), V(6, 54));
        p.Seg(32, 23, 32, 39, 5f);
        p.Seg(32, 46, 32, 47, 5.5f);
    });

    // ── 인터넷 연결 없음 화면 ──

    /// <summary>모니터 안에 지구본 (128칸)</summary>
    public static Sprite MonitorGlobe => Get("monitor", p =>
    {
        p.Poly(true, V(12, 12), V(116, 12), V(116, 86), V(12, 86), 9f);   // 화면 테두리
        p.Seg(64, 90, 64, 104, 13f);                                       // 목
        p.Seg(42, 109, 86, 109, 9f);                                       // 받침
        DrawGlobe(p, 64, 49, 22f, 5f);
    }, 128);

    /// <summary>빨간 배지 바탕 (흰색으로 그려서 Image 색으로 빨갛게)</summary>
    public static Sprite FilledCircle => Get("dot", p => p.FillCircle(32, 32, 30));

    /// <summary>다시 연결: 둥근 화살표 ⟳</summary>
    public static Sprite Refresh => Get("refresh", p =>
    {
        p.Arc(32, 33, 18, 110f, 400f, 30);
        // 화살촉 (호 끝, 오른쪽 위)
        float a = 400f * Mathf.Deg2Rad;
        var end = V(32 + Mathf.Cos(a) * 18f, 33 - Mathf.Sin(a) * 18f);
        var t = V(-Mathf.Sin(a), -Mathf.Cos(a)).normalized;      // 진행 방향
        var n = V(-t.y, t.x);
        p.FillTri(end + t * 9f, end - t * 3f + n * 9f, end - t * 3f - n * 9f);
    });

    /// <summary>상태줄: 지구본 (연결됨)</summary>
    public static Sprite Globe => Get("globe", p => DrawGlobe(p, 32, 32, 22f, 4f));

    /// <summary>상태줄: 지구본 + ⊘ (연결 끊김, 고화질 128칸, 굵은 선)</summary>
    public static Sprite GlobeOffline => Get("globeoff", p =>
    {
        DrawGlobe(p, 55, 55, 46f, 11f);
        p.EraseCircle(98, 98, 32f);
        p.Circle(98, 98, 22f, 11f);
        p.Seg(83, 113, 113, 83, 11f);
    }, 128);

    /// <summary>와이파이 부채꼴 + 오른쪽 아래 자물쇠</summary>
    public static Sprite WifiLock => Get("wifilock", p =>
    {
        const float cx = 28, cy = 46;
        p.Arc(cx, cy, 30f, 45f, 135f, 16, 5f);
        p.Arc(cx, cy, 20f, 45f, 135f, 12, 5f);
        p.Arc(cx, cy, 10f, 45f, 135f, 8, 5f);
        p.FillCircle(cx, cy, 3.5f);
        p.EraseCircle(49, 49, 15f);
        p.Arc(49, 46, 5.5f, 0f, 180f, 10, 3.5f);                    // 자물쇠 고리
        p.FillTri(V(41, 46), V(57, 46), V(57, 58));                  // 몸통 (삼각형 두 개로 사각형)
        p.FillTri(V(41, 46), V(57, 58), V(41, 58));
    });

    /// <summary>정보 ⓘ</summary>
    public static Sprite Info => Get("info", p =>
    {
        p.Circle(32, 32, 24f, 4.5f);
        p.Seg(32, 28, 32, 46, 5.5f);
        p.FillCircle(32, 19, 3.5f);
    });

    /// <summary>뒤로 가기 ←</summary>
    public static Sprite BackArrow => Get("back", p =>
    {
        p.Seg(12, 32, 54, 32, 5f);
        p.Poly(false, V(28, 16), V(12, 32), V(28, 48));
    });

    // ── 화면 픽셀 크기 그대로 그리는 아이콘 (줄여서 생기는 흐림이 없음) ──

    /// <summary>
    /// 상태줄 네트워크 아이콘을 화면에 보일 픽셀 크기(px) 그대로 그립니다.
    /// 큰 그림을 줄이면 흐려지므로, 보일 크기에 맞춰 새로 그려서 또렷하게 만듭니다.
    /// </summary>
    public static Sprite NetIconAt(bool connected, int px)
    {
        px = Mathf.Clamp(px, 8, 256);
        float k = px / 128f;                                   // 128칸 기준 좌표 → 실제 픽셀
        float wMin = 1.6f;                                      // 아주 작아도 선이 끊기지 않게 최소 굵기
        System.Func<float, float> W = w => Mathf.Max(wMin, w * k);
        if (connected)
        {
            return GetExact("wifi_px" + px, px, p =>
            {
                float cx = 64 * k, cy = 108 * k;
                p.Arc(cx, cy, 90 * k, 45f, 135f, 32, W(17f));
                p.Arc(cx, cy, 61 * k, 45f, 135f, 24, W(17f));
                p.Arc(cx, cy, 32 * k, 45f, 135f, 16, W(17f));
                p.FillCircle(cx, cy, Mathf.Max(1.6f, 12f * k));
            });
        }
        return GetExact("globeoff_px" + px, px, p =>
        {
            DrawGlobe(p, 55 * k, 55 * k, 46 * k, W(13f));
            p.EraseCircle(98 * k, 98 * k, 33 * k);
            p.Circle(98 * k, 98 * k, 22 * k, W(13f));
            p.Seg(83 * k, 113 * k, 113 * k, 83 * k, W(13f));
        });
    }

    /// <summary>상태줄 말풍선(💬) 아이콘: 둥근 네모 + 왼쪽 아래 꼬리 + 점 세 개, 화면 픽셀 크기 그대로</summary>
    public static Sprite ChatIconAt(int px)
    {
        px = Mathf.Clamp(px, 8, 256);
        float k = px / 128f;
        float w = Mathf.Max(1.6f, 10f * k);
        return GetExact("chat_px" + px, px, p =>
        {
            float l = 12 * k, r = 116 * k, t = 18 * k, b = 88 * k, rad = 20 * k;
            // 둥근 모서리 네모
            p.Seg(l + rad, t, r - rad, t, w);
            p.Seg(r, t + rad, r, b - rad, w);
            p.Seg(l, t + rad, l, b - rad, w);
            p.Seg(r - rad, b, 58 * k, b, w);              // 아래 변 (꼬리 오른쪽)
            p.Seg(l + rad, b, 34 * k, b, w);              // 아래 변 (꼬리 왼쪽)
            p.Arc(l + rad, t + rad, rad, 90f, 180f, 8, w);
            p.Arc(r - rad, t + rad, rad, 0f, 90f, 8, w);
            p.Arc(r - rad, b - rad, rad, 270f, 360f, 8, w);
            p.Arc(l + rad, b - rad, rad, 180f, 270f, 8, w);
            // 꼬리
            p.Seg(34 * k, b, 28 * k, 112 * k, w);
            p.Seg(28 * k, 112 * k, 58 * k, b, w);
            // 점 세 개
            float dot = Mathf.Max(1.3f, 8f * k);
            p.FillCircle(42 * k, 53 * k, dot);
            p.FillCircle(64 * k, 53 * k, dot);
            p.FillCircle(86 * k, 53 * k, dot);
        });
    }

    /// <summary>밉맵 없이 1:1로 쓰는 정확한 크기의 아이콘</summary>
    static Sprite GetExact(string key, int size, Action<Painter> draw)
    {
        if (cache.TryGetValue(key, out var s) && s != null) return s;
        var p = new Painter(size);
        draw(p);
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "MailIcon_" + key, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                px[(size - 1 - y) * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(p.a[y * size + x]) * 255f));
        tex.SetPixels32(px);
        tex.Apply(false, true);
        s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        s.name = tex.name;
        cache[key] = s;
        return s;
    }

    static void DrawGlobe(Painter p, float cx, float cy, float r, float w)
    {
        p.Circle(cx, cy, r, w);
        p.Ellipse(cx, cy, r * 0.45f, r, w * 0.85f);
        p.Seg(cx - r, cy, cx + r, cy, w * 0.85f);
        float dy = r * 0.5f, dx = Mathf.Sqrt(r * r - dy * dy);
        p.Seg(cx - dx, cy - dy, cx + dx, cy - dy, w * 0.8f);
        p.Seg(cx - dx, cy + dy, cx + dx, cy + dy, w * 0.8f);
    }

    /// <summary>제목 표시줄용 가로 그라데이션 (왼쪽 → 오른쪽)</summary>
    public static Sprite Gradient(Color left, Color right)
    {
        string key = "grad" + left + right;
        if (cache.TryGetValue(key, out var s) && s != null) return s;
        const int n = 128;
        var tex = new Texture2D(n, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "MailGradient" };
        for (int x = 0; x < n; x++) tex.SetPixel(x, 0, Color.Lerp(left, right, x / (n - 1f)));
        tex.Apply(false, true);
        s = Sprite.Create(tex, new Rect(0, 0, n, 1), new Vector2(0.5f, 0.5f), 100f);
        cache[key] = s;
        return s;
    }

    static Vector2 V(float x, float y) => new Vector2(x, y);

    static Sprite Get(string key, Action<Painter> draw, int size = 64, Vector4 border = default)
    {
        if (cache.TryGetValue(key, out var s) && s != null) return s;
        var p = new Painter(size);
        draw(p);
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "MailIcon_" + key, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                px[(size - 1 - y) * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(p.a[y * size + x] * 255f));
        tex.SetPixels32(px);
        tex.Apply(true, true);
        s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        s.name = tex.name;
        cache[key] = s;
        return s;
    }

    /// <summary>아주 작은 그림판: 거리 기반으로 선을 부드럽게 칠함</summary>
    class Painter
    {
        public readonly float[] a;
        readonly int n;
        public int Size => n;

        public Painter(int size) { n = size; a = new float[size * size]; }

        public void Seg(float x0, float y0, float x1, float y1, float w = Stroke)
        {
            var p0 = new Vector2(x0, y0); var p1 = new Vector2(x1, y1);
            int minX = Mathf.Max(0, (int)(Mathf.Min(x0, x1) - w)), maxX = Mathf.Min(n - 1, (int)(Mathf.Max(x0, x1) + w + 1));
            int minY = Mathf.Max(0, (int)(Mathf.Min(y0, y1) - w)), maxY = Mathf.Min(n - 1, (int)(Mathf.Max(y0, y1) + w + 1));
            Vector2 d = p1 - p0; float len2 = Mathf.Max(1e-6f, d.sqrMagnitude);
            for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                {
                    var c = new Vector2(x + 0.5f, y + 0.5f);
                    float t = Mathf.Clamp01(Vector2.Dot(c - p0, d) / len2);
                    float dist = Vector2.Distance(c, p0 + d * t);
                    float cov = Mathf.Clamp01(w * 0.5f - dist + 0.5f);
                    int i = y * n + x; if (cov > a[i]) a[i] = cov;
                }
        }

        public void Poly(bool closed, params Vector2[] pts) => Poly(closed, pts, Stroke);

        public void Poly(bool closed, Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float w) => Poly(closed, new[] { p0, p1, p2, p3 }, w);

        void Poly(bool closed, Vector2[] pts, float w)
        {
            for (int i = 0; i < pts.Length - 1; i++) Seg(pts[i].x, pts[i].y, pts[i + 1].x, pts[i + 1].y, w);
            if (closed) Seg(pts[pts.Length - 1].x, pts[pts.Length - 1].y, pts[0].x, pts[0].y, w);
        }

        /// <summary>각도는 수학 기준(0°=오른쪽, 90°=위쪽)</summary>
        public void Arc(float cx, float cy, float r, float deg0, float deg1, int steps = 20, float w = Stroke) => EllipseArc(cx, cy, r, r, deg0, deg1, steps, w);

        public void Circle(float cx, float cy, float r, float w = Stroke) => Arc(cx, cy, r, 0f, 360f, 48, w);

        public void Ellipse(float cx, float cy, float rx, float ry, float w = Stroke) => EllipseArc(cx, cy, rx, ry, 0f, 360f, 48, w);

        void EllipseArc(float cx, float cy, float rx, float ry, float deg0, float deg1, int steps, float w)
        {
            Vector2 prev = Point(cx, cy, rx, ry, deg0);
            for (int i = 1; i <= steps; i++)
            {
                Vector2 cur = Point(cx, cy, rx, ry, Mathf.Lerp(deg0, deg1, i / (float)steps));
                Seg(prev.x, prev.y, cur.x, cur.y, w);
                prev = cur;
            }
        }

        static Vector2 Point(float cx, float cy, float rx, float ry, float deg)
        {
            float rad = deg * Mathf.Deg2Rad;
            return new Vector2(cx + Mathf.Cos(rad) * rx, cy - Mathf.Sin(rad) * ry);   // 화면 좌표는 아래로 갈수록 y 증가
        }

        public void FillCircle(float cx, float cy, float r)
        {
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    float cov = Mathf.Clamp01(r - d + 0.5f);
                    int i = y * n + x; if (cov > a[i]) a[i] = cov;
                }
        }

        /// <summary>원 안쪽을 지움 (배지를 얹을 자리 비우기)</summary>
        public void EraseCircle(float cx, float cy, float r)
        {
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    float keep = Mathf.Clamp01(d - r + 0.5f);
                    int i = y * n + x; a[i] *= keep;
                }
        }

        public void FillTri(Vector2 p0, Vector2 p1, Vector2 p2)
        {
            int minX = Mathf.Max(0, (int)Mathf.Min(p0.x, Mathf.Min(p1.x, p2.x)) - 1), maxX = Mathf.Min(n - 1, (int)Mathf.Max(p0.x, Mathf.Max(p1.x, p2.x)) + 1);
            int minY = Mathf.Max(0, (int)Mathf.Min(p0.y, Mathf.Min(p1.y, p2.y)) - 1), maxY = Mathf.Min(n - 1, (int)Mathf.Max(p0.y, Mathf.Max(p1.y, p2.y)) + 1);
            for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                {
                    var c = new Vector2(x + 0.5f, y + 0.5f);
                    float d = Mathf.Min(EdgeDist(p0, p1, c, p2), Mathf.Min(EdgeDist(p1, p2, c, p0), EdgeDist(p2, p0, c, p1)));
                    float cov = Mathf.Clamp01(d + 0.5f);
                    int i = y * n + x; if (cov > a[i]) a[i] = cov;
                }
        }

        static float EdgeDist(Vector2 a, Vector2 b, Vector2 c, Vector2 inside)
        {
            Vector2 e = b - a; Vector2 nn = new Vector2(-e.y, e.x).normalized;
            if (Vector2.Dot(inside - a, nn) < 0) nn = -nn;
            return Vector2.Dot(c - a, nn);
        }
    }
}
