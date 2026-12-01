using UnityEngine;
using UnityEngine.UI;

// 서브 DJ 방(구석방) 강유찬의 물건들. DocumentViewer 와 같은 도구(T, Row, Rule, Bar …)로 그린다.
// 문구를 고칠 때는 아래 Build… 함수의 문장만 바꾸면 된다.
public partial class DocumentViewer
{
    public const string SubDJTermination = "subdj_termination";   // 짐 상자 위 계약 해지 통보서
    public const string SubDJBadge = "subdj_badge";               // 방문증
    public const string SubDJCamera = "subdj_camera";             // 카메라 (도윤을 몰래 따라다니며 찍은 사진들)
    public const string SubDJNotebook = "subdj_notebook";         // 기획 노트
    public const string SubDJCueSheets = "subdj_late_cuesheets";  // 문 밑으로 들어온 큐시트 뭉치
    public const string SubDJDoorNotice = "subdj_door_notice";    // 문 바깥 안내문

    // 카메라 사진들. 그림 파일은 Assets/Documents/Resources/DocumentData/ 에 넣는다 (stalker_01.png …).
    // 파일이 없으면 4번(무릎 꿇은 사진)은 예전 이름 subdj_camera_photo 나 코드 그림으로 대신 보여준다.
    static readonly (string resource, string file, string when, string exif)[] CameraPhotos =
    {
        ("DocumentData/stalker_01", "IMG_1026_1512.JPG", "2026-10-26  15:12", "1/250s   F5.6   ISO 200"),
        ("DocumentData/stalker_02", "IMG_1026_1520.JPG", "2026-10-26  15:20", "1/250s   F5.6   ISO 200"),
        ("DocumentData/stalker_03", "IMG_1103_1938.JPG", "2026-11-03  19:38", "1/30s   F2.8   ISO 3200"),
        ("DocumentData/stalker_04", "IMG_1103_1941.JPG", "2026-11-03  19:41", "1/30s   F2.8   ISO 3200"),
        ("DocumentData/stalker_05", "IMG_1103_1944.JPG", "2026-11-03  19:44", "1/30s   F2.8   ISO 3200"),
        ("DocumentData/stalker_06", "IMG_1112_2306.JPG", "2026-11-12  23:06", "1/15s   F2.8   ISO 6400"),
    };
    const int CameraStartPhoto = 0;
    const string OldCameraPhoto = "DocumentData/subdj_camera_photo";

    const string SubDJName = "강유찬";
    const string DJName = "서도윤";

    Sprite disc;
    int cameraIndex = -1;
    AudioSource cameraPhotoAudio;

    // DocumentViewer.Show 의 switch 에 없는 서류는 여기서 찾는다
    bool TryBuildExtra(string docId)
    {
        switch (docId)
        {
            case SubDJTermination: BuildTermination(); return true;
            case SubDJBadge: BuildVisitorBadge(); return true;
            case SubDJCamera: cameraIndex = CameraStartPhoto; BuildCamera(); return true;
            case SubDJNotebook: BuildIdeaNotebook(); return true;
            case SubDJCueSheets: BuildLateCueSheets(); return true;
            case SubDJDoorNotice: BuildDoorNotice(); return true;
            case StudioBrokenUSB: BuildBrokenUSB(); return true;   // DocumentViewer.Studio.cs
        }
        return TryBuildPlaytestDocument(docId);
    }

    // 짐 상자 위 봉투: 2주 전 계약 해지 통보서. 방문증으로는 7층에 못 들어간다는 안내가 있다.
    void BuildTermination()
    {
        Begin(1080, new Color32(250, 249, 244, 255), font, 64);
        T("한빛방송", 26, color: Gray, gap: 2);
        T("계약 해지 통보서", 48, TextAnchor.MiddleCenter, true, gap: 26);
        Rule(3);
        T("문서번호 :  편성-2026-1111", 28);
        T($"수     신 :  {SubDJName}  (「비 오는 밤의 라디오」 서브 진행자)", 28);
        T("발     신 :  한빛방송 라디오제작국 편성팀", 28);
        T("일     자 :  2026년 11월 11일", 28, gap: 20);
        Rule(2);
        T("귀하와 체결한 「비 오는 밤의 라디오」 진행자 출연 계약(2023년 7월 ~)을 아래와 같은 사유로 해지함을 통보합니다.", 28, gap: 22);
        T("1. 해지 사유", 28, bold: true, gap: 6);
        T("   사내 구성원에 대해 사실이 확인되지 않은 내용을 온라인 커뮤니티에 게시하고 유포함 (2026년 11월 3일 게시글)", 28, gap: 6);
        T("   출연 계약서 제12조 (품위 유지 의무) 위반", 28, gap: 18);
        T("2. 해지 효력일 :  2026년 11월 12일", 28, bold: true, gap: 18);
        T("3. 출입증 회수", 28, bold: true, gap: 6);
        T("   사원 출입증은 효력일 자로 회수합니다. 이후 개인 물품 정리 등으로 방문할 경우 1층 안내데스크에서 방문증을 발급받으시기 바랍니다. 방문증으로는 사무 구역(7층)에 출입할 수 없습니다.", 28, gap: 36);
        T("한빛방송 라디오제작국 편성팀장", 30, TextAnchor.MiddleRight, true, gap: 0);
        Stamp(width - pad - 30, y - 26, "편성", 88);
        End();
    }

    // 사건 당일 받은 방문증
    void BuildVisitorBadge()
    {
        Begin(560, new Color32(250, 212, 70, 255), font, 40);
        var brown = new Color32(70, 52, 12, 255);
        T("VISITOR", 30, TextAnchor.MiddleCenter, true, color: brown, gap: 0);
        T("방  문  자", 62, TextAnchor.MiddleCenter, true, gap: 6);
        T("한빛방송 본관", 26, TextAnchor.MiddleCenter, color: brown, gap: 22);
        float top = y;
        Bar(pad, top, width - pad * 2, 330, Color.white);
        pad += 22; y += 20;
        Row("번호", "V-1124-07", 26);
        Row("성명", SubDJName, 26);
        Row("방문 목적", "짐 정리", 26);
        Row("발급", "2026-11-24  19:52", 26);
        Row("출입 가능", "1층 · 스튜디오 층", 26);
        y += 6;
        T("※ 사무 구역(7층) 출입 불가", 22, color: Gray, gap: 4);
        T("※ 퇴실 시 1층 안내데스크에 반납", 22, color: Gray, gap: 0);
        pad -= 22;
        y = Mathf.Max(y + 20, top + 330 + 16);
        End();
    }

    // 카메라 재생 화면: 도윤을 몰래 따라다니며 찍은 사진들. 양옆 화살표로 넘긴다.
    void BuildCamera()
    {
        int n = CameraPhotos.Length;
        cameraIndex = ((cameraIndex % n) + n) % n;
        var info = CameraPhotos[cameraIndex];

        Begin(1240, new Color32(22, 22, 26, 255), font, 36);
        var white = new Color32(235, 235, 240, 255);
        MakeText(paperRt, "▶  재생", pad, y, 300, 40, 26, white, TextAnchor.MiddleLeft, true, false, font);
        MakeText(paperRt, $"{cameraIndex + 1} / {n}", width - pad - 200, y, 200, 40, 26, white, TextAnchor.MiddleRight, false, false, font);
        y += 52;

        float pw = width - pad * 2, ph = pw * 0.6f, px = pad, py = y;
        var photo = Resources.Load<Texture2D>(info.resource);
        if (photo == null && cameraIndex == 3) photo = Resources.Load<Texture2D>(OldCameraPhoto);
        if (photo != null)
        {
            var rt = NewRect("Photo", paperRt);
            Place(rt, px, py, pw, ph);
            var raw = rt.gameObject.AddComponent<RawImage>();
            raw.texture = photo;
            raw.raycastTarget = false;
        }
        else if (cameraIndex == 3)
        {
            DrawCameraFallback(px, py, pw, ph);
        }
        else
        {
            Bar(px, py, pw, ph, new Color32(10, 10, 12, 255));
            MakeText(paperRt, "사진을 불러올 수 없습니다", px, py, pw, ph, 30, new Color32(140, 140, 150, 255),
                     TextAnchor.MiddleCenter, false, false, font);
        }

        // 양옆 화살표 (사진 위의 반투명 동그라미)
        CameraArrow(px + 20, py + ph / 2f - 45, "‹", -1);
        CameraArrow(px + pw - 110, py + ph / 2f - 45, "›", +1);
        y = py + ph + 22;

        T(info.file, 28, color: white, bold: true, gap: 6);
        T($"{info.when}   ·   {info.exif}", 24, color: new Color32(190, 190, 200, 255), gap: 0);
        End();
    }

    void CameraArrow(float x, float yy, string label, int step)
    {
        PageArrow(x, yy, label, () =>
        {
            cameraIndex += step;
            BuildCamera();
            if (cameraPhotoAudio == null)
            {
                var clip = Resources.Load<AudioClip>("DocumentData/CameraPhotoClick");
                if (clip == null) return;
                cameraPhotoAudio = gameObject.AddComponent<AudioSource>();
                cameraPhotoAudio.playOnAwake = false;
                cameraPhotoAudio.spatialBlend = 0f;
                cameraPhotoAudio.clip = clip;
                cameraPhotoAudio.volume = 0.45f;
                TeamGameSoundSettings.Register(cameraPhotoAudio);
            }
            cameraPhotoAudio.Play();
        });
    }

    void PageArrow(float x, float yy, string label, UnityEngine.Events.UnityAction onClick)
    {
        if (disc == null) disc = MakeRing(64, 32f);
        var rt = NewRect("Arrow", paperRt);
        Place(rt, x, yy, 90, 90);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = disc;
        img.color = new Color(0, 0, 0, 0.45f);
        Btn(img, () => onClick());
        MakeText(rt, label, 0, -6, 90, 90, 64, Color.white, TextAnchor.MiddleCenter, true, false, font);
    }

    // 그림 파일이 없을 때: 코드로 단순하게 그린 무릎 꿇은 장면
    void DrawCameraFallback(float px, float py, float pw, float ph)
    {
        Bar(px, py, pw, ph, new Color32(14, 18, 30, 255));                               // 밤하늘
        Bar(px, py + ph * 0.30f, pw, ph * 0.70f, new Color32(44, 42, 48, 255));          // 집 담벼락
        Bar(px + pw * 0.08f, py + ph * 0.40f, pw * 0.12f, ph * 0.12f, new Color32(90, 80, 60, 255));   // 꺼진 창
        Bar(px + pw * 0.80f, py + ph * 0.38f, pw * 0.10f, ph * 0.14f, new Color32(150, 120, 70, 255)); // 켜진 창
        Bar(px, py + ph * 0.88f, pw, ph * 0.12f, new Color32(28, 28, 32, 255));          // 바닥

        float dx = px + pw * 0.55f, dw = pw * 0.16f, dy = py + ph * 0.40f, dh = ph * 0.48f;
        Bar(dx, dy, dw, dh, new Color32(226, 190, 118, 255));
        var shadowCol = new Color32(20, 18, 22, 255);
        Disc(dx + dw * 0.5f, dy + dh * 0.20f, dw * 0.24f, shadowCol);
        Bar(dx + dw * 0.32f, dy + dh * 0.30f, dw * 0.36f, dh * 0.70f, shadowCol);

        float kx = dx - pw * 0.07f, ky = py + ph * 0.88f;
        RotBar(kx, ky - ph * 0.04f, pw * 0.07f, ph * 0.06f, 0f, shadowCol);
        RotBar(kx + pw * 0.012f, ky - ph * 0.15f, pw * 0.045f, ph * 0.17f, -20f, shadowCol);
        Disc(kx + pw * 0.04f, ky - ph * 0.25f, pw * 0.032f, shadowCol);

        MakeText(paperRt, "2026/11/03  19:41", px + pw - 330, py + ph - 52, 310, 40, 26,
                 new Color32(255, 170, 60, 255), TextAnchor.MiddleRight, true, false, font);
    }

    // 강유찬의 기획 노트 (개인 노트)
    void BuildIdeaNotebook()
    {
        Begin(1000, new Color32(250, 248, 236, 255), font, 70);
        T("기획 노트", 40, bold: true, gap: 2);
        T(SubDJName, 26, color: Gray, gap: 28);

        T("2024. 3. 4.", 26, bold: true, gap: 4);
        T("코너 기획 : 비 오는 날의 사연함", 30, bold: true, gap: 6);
        T("비 오는 날에만 여는 사연함. 청취자가 미뤄 둔 이야기를 하나씩 꺼내 읽고, 비가 그치면 사연함도 닫힌다.", 28, gap: 6);
        T("첫 곡은 빗소리로 시작, 마지막엔 '오늘 사연함은 여기서 닫을게요'", 26, color: Gray, gap: 6);
        T("3/11  도윤 선배께 메일로 보냄", 26, color: PenBlue, italic: true, gap: 30);

        T("2024. 3. 25.", 26, bold: true, gap: 4);
        T("오늘 방송에 나왔다. 비 오는 날의 사연함.", 28, gap: 6);
        T("큐시트 기획란 : 서도윤", 28, gap: 30);

        T("2025. 6. 9.", 26, bold: true, gap: 4);
        T("사연 소개 연습 31번째. 녹음해서 들어 보니 많이 늘었다.", 28, gap: 30);

        T("2026. 11. 12.", 26, bold: true, gap: 4);
        T("짐 싸러 가야 한다.", 28, gap: 0);
        End();

        float paperHeight = holder.sizeDelta.y;
        var line = new Color32(205, 214, 232, 255);
        for (float yy = 150; yy + 1 <= paperHeight - 36; yy += 46)
            Bar(36, yy, width - 72, 1, line).SetAsFirstSibling();
        Bar(pad - 16, 0, 2, paperHeight, new Color32(232, 150, 150, 255)).SetAsFirstSibling();
    }

    // 문 밑으로 들어온 큐시트 뭉치: 출력 시각이 전부 방송 2~3분 전
    void BuildLateCueSheets()
    {
        Begin(1100, new Color32(66, 62, 58, 255), font, 50);
        T("문 밑으로 들어온 큐시트", 30, bold: true, color: new Color32(235, 230, 220, 255), gap: 20);
        (string date, string printed, string onAir)[] sheets =
        {
            ("2025-01-14 (화)", "21:58", "22:00"),
            ("2025-03-05 (수)", "21:57", "22:00"),
            ("2025-08-21 (목)", "21:59", "22:00"),
            ("2026-02-11 (수)", "21:58", "22:00"),
            ("2026-10-07 (수)", "19:58", "20:00"),
            ("2026-11-05 (목)", "19:57", "20:00"),
        };
        float w = width - pad * 2;
        foreach (var s in sheets)
        {
            Bar(pad + 6, y + 6, w, 104, new Color(0, 0, 0, 0.35f));
            Bar(pad, y, w, 104, new Color32(250, 249, 244, 255));
            MakeText(paperRt, $"비 오는 밤의 라디오  큐시트    {s.date}", pad + 24, y + 12, w - 48, 40, 28, Ink, TextAnchor.MiddleLeft, true, false, font);
            MakeText(paperRt, $"방송 시작 {s.onAir}", pad + 24, y + 56, 400, 36, 24, Gray, TextAnchor.MiddleLeft, false, false, font);
            MakeText(paperRt, $"출력 {s.printed}  ·  작가실 복합기", pad + w - 524, y + 56, 500, 36, 24, Gray, TextAnchor.MiddleRight, false, false, font);
            y += 124;
        }
        y -= 20;
        End();
    }

    // 구석방 문 바깥에 붙은 A4 안내문
    void BuildDoorNotice()
    {
        Begin(840, Color.white, font, 70);
        y += 20;
        T("안   내", 64, TextAnchor.MiddleCenter, true, gap: 44);
        T("방송 중", 44, TextAnchor.MiddleCenter, true, gap: 6);
        T("서브 DJ 스튜디오 출입 금지", 50, TextAnchor.MiddleCenter, true, gap: 26);
        T("(ON AIR 표시등이 켜져 있는 동안)", 28, TextAnchor.MiddleCenter, color: Gray, gap: 56);
        T("용무는 작가실을 통해 전달해 주세요.", 30, TextAnchor.MiddleCenter, gap: 80);
        T($"DJ {DJName}", 32, TextAnchor.MiddleRight, true, gap: 6);
        T("2024. 8.", 26, TextAnchor.MiddleRight, color: Gray, gap: 0);
        End();
    }

    // ------------------------------------------------------------ 그림 도우미

    // 꽉 찬 동그라미 (cx, cy 는 종이 왼쪽 위 기준 중심)
    void Disc(float cx, float cy, float d, Color c)
    {
        if (disc == null) disc = MakeRing(64, 32f);
        var rt = NewRect("Disc", paperRt);
        Place(rt, cx - d / 2f, cy - d / 2f, d, d);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = disc;
        img.color = c;
        img.raycastTarget = false;
    }

    // 기울어진 막대 (cx, cy 는 중심, angle 은 도)
    void RotBar(float cx, float cy, float w, float h, float angle, Color c)
    {
        var rt = NewRect("Bar", paperRt);
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(cx, -cy);
        rt.sizeDelta = new Vector2(w, h);
        rt.localRotation = Quaternion.Euler(0, 0, angle);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = c;
        img.raycastTarget = false;
    }
}
