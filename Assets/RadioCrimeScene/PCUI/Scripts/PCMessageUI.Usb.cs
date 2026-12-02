using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 현재 PC에 꽂힌 RFID 리더기 USB마다 작업 표시줄에 '이동식 디스크' 칸이 생기고,
// 누르면 그 USB 의 출입 기록 파일을 메모장처럼 보여준다. (USB 를 하나도 안 챙겼으면 화면은 그대로)
// 파일 내용: Assets/Documents/Resources/DocumentData/*.json  →  { "lines": [ "한 줄", "한 줄", ... ] }
public partial class PCMessageUI
{
    [System.Serializable]
    class UsbFile
    {
        public string[] lines;
    }

    const float NW = 1400f, NH = 880f, NX = (SW - NW) / 2f, NY = 40f;   // 메모장 창
    const float DiskX = 474f, DiskW = 270f, DiskGap = 10f;               // 작업 표시줄의 이동식 디스크 칸

    readonly List<GameObject> diskButtons = new List<GameObject>();
    GameObject usbWindow;
    Text usbTitle, usbText;
    RectTransform usbContent;
    ScrollRect usbScroll;
    Font monoFont;
    int openUsbIndex = -1;

    bool UsbWindowOpen => usbWindow != null && usbWindow.activeSelf;

    // 작업 표시줄에 드라이브 칸을 미리 만들어 둔다 (BuildTaskbar 가 부름)
    void BuildUsbTaskbar(Transform bar)
    {
        diskButtons.Clear();
        for (int i = 0; i < RFIDUsbTarget.Readers.Length; i++)
        {
            int index = i;
            var label = ClassicButton(bar, RFIDUsbTarget.Readers[i].DiskLabel, DiskX, 5, DiskW, 34,
                                      () => OpenUsbFile(index), T_UI - 2);
            var go = label.transform.parent.gameObject;
            go.name = "RemovableDisk";
            go.SetActive(false);
            diskButtons.Add(go);
        }
    }

    // 창을 열 때마다: 꽂은 USB 를 모두 표의 순서대로(E:, F: …) 작업 표시줄에 보여준다
    void RefreshUsbDrives()
    {
        CloseUsbWindow();
        int slot = 0;
        for (int i = 0; i < diskButtons.Count; i++)
        {
            bool show = RFIDUsbTarget.IsPluggedIn(i, activeComputer);
            diskButtons[i].SetActive(show);
            if (!show) continue;
            ((RectTransform)diskButtons[i].transform).anchoredPosition = new Vector2(DiskX + slot * (DiskW + DiskGap), -5f);
            slot++;
        }
    }

    void BuildUsbWindow(Transform screen)
    {
        var win = Bevel(screen, "UsbNotepad", NX, NY, NW, NH, false, Face).transform;
        usbWindow = win.gameObject;
        win.GetComponent<Image>().raycastTarget = true;   // 창 뒤의 문자 목록이 눌리지 않게

        // 제목 막대
        Img(win, "TitleBar", 3, 3, NW - 6, 38, gradient, Color.white);
        usbTitle = Txt(win, "", 14, 3, NW - 90, 38, T_TITLE, Color.white, TextAnchor.MiddleLeft, true);
        usbTitle.horizontalOverflow = HorizontalWrapMode.Overflow;
        ClassicButton(win, "X", NW - 52, 6, 44, 32, CloseUsbWindow, 18, true);

        // 메뉴 (눌러도 아무 일 없음)
        string[] menus = { "파일(F)", "편집(E)", "서식(O)", "보기(V)", "도움말(H)" };
        for (int k = 0; k < menus.Length; k++)
            Txt(win, menus[k], 14 + k * 104, 46, 100, 32, T_UI, Ink, TextAnchor.MiddleLeft, false);
        ClassicButton(win, "USB 뽑기", NW - 150, 46, 136, 29, EjectOpenUsb);
        Img(win, "MenuLine1", 3, 80, NW - 6, 1, null, Shadow);
        Img(win, "MenuLine2", 3, 81, NW - 6, 1, null, Light);

        // 본문 (흰 바탕, 고정폭 글꼴, 위아래 스크롤)
        float ax = 6, ay = 86, aw = NW - 12, ah = NH - 92;
        var area = Bevel(win, "TextArea", ax, ay, aw, ah, true, Color.white).transform;
        var viewport = NewRect("Viewport", area);
        Place(viewport, 2, 2, aw - 4 - SB, ah - 4);
        viewport.gameObject.AddComponent<RectMask2D>();
        viewport.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, 0);
        usbContent = NewRect("Content", viewport);
        usbContent.anchorMin = new Vector2(0, 1); usbContent.anchorMax = new Vector2(1, 1);
        usbContent.pivot = new Vector2(0.5f, 1); usbContent.anchoredPosition = Vector2.zero;
        usbContent.sizeDelta = new Vector2(0, ah);
        usbScroll = viewport.gameObject.AddComponent<ScrollRect>();
        usbScroll.viewport = viewport; usbScroll.content = usbContent;
        usbScroll.horizontal = false; usbScroll.movementType = ScrollRect.MovementType.Clamped;
        usbScroll.scrollSensitivity = 40f;

        usbText = Txt(usbContent, "", 14, 10, aw - 4 - SB - 28, ah, T_BODY, Ink, TextAnchor.UpperLeft, false);
        usbText.font = MonoFont();
        usbText.supportRichText = false;   // 파일 내용을 글자 그대로 (색·굵게 없음)
        usbText.lineSpacing = 1.1f;

        // 스크롤바 (모양 + 위/아래 버튼)
        Bevel(area, "ScrollTrack", aw - SB - 2, 2, SB, ah - 4, false, Face);
        ClassicButton(area, "▲", aw - SB - 2, 2, SB, 40, () => ScrollUsb(-1), 12);
        ClassicButton(area, "▼", aw - SB - 2, ah - 42, SB, 40, () => ScrollUsb(1), 12);

        usbWindow.SetActive(false);
    }

    // 메모장 느낌의 고정폭 글꼴. 한글 고정폭 글꼴이 이 기기에 없으면 게임 기본 글꼴을 쓴다.
    Font MonoFont()
    {
        if (monoFont != null) return monoFont;
        string[] wanted = { "GulimChe", "굴림체", "DotumChe", "돋움체", "D2Coding", "NanumGothicCoding", "나눔고딕코딩" };
        var installed = new HashSet<string>();
        try { installed.UnionWith(Font.GetOSInstalledFontNames()); } catch { }
        foreach (var name in wanted)
            if (installed.Contains(name))
                return monoFont = Font.CreateDynamicFontFromOSFont(name, T_BODY);
        return monoFont = font;
    }

    void OpenUsbFile(int index)
    {
        if (!RFIDUsbTarget.IsPluggedIn(index, activeComputer)) return;
        openUsbIndex = index;
        var reader = RFIDUsbTarget.Readers[index];
        usbTitle.text = reader.WindowTitle;
        var asset = Resources.Load<TextAsset>(reader.json);
        UsbFile file = null;
        if (asset != null)
        {
            try { file = JsonUtility.FromJson<UsbFile>(asset.text); } catch { }
        }
        usbText.text = file?.lines != null
            ? string.Join("\n", file.lines)
            : $"파일을 열 수 없습니다. ({reader.json}.json)";

        usbWindow.SetActive(true);
        if (file?.lines != null)
            DetectiveNotebook.Record("rfid-log:" + index, $"{reader.place} 출입 기록", usbText.text);

        float h = usbText.preferredHeight + 24f;
        var vp = (RectTransform)usbScroll.viewport;
        usbText.rectTransform.sizeDelta = new Vector2(usbText.rectTransform.sizeDelta.x, h);
        usbContent.sizeDelta = new Vector2(0, Mathf.Max(h + 10f, vp.rect.height));
        Canvas.ForceUpdateCanvases();
        usbScroll.verticalNormalizedPosition = 1f;   // 파일 맨 위부터
    }

    void CloseUsbWindow()
    {
        openUsbIndex = -1;
        if (usbWindow != null) usbWindow.SetActive(false);
    }

    void EjectOpenUsb()
    {
        if (!RFIDUsbTarget.Eject(openUsbIndex, activeComputer)) return;
        RefreshUsbDrives();
        RFIDUsbNotice.Show("USB를 뽑아 챙겼다.");
    }

    // dir: -1 위로, 1 아래로 (몇 줄씩)
    void ScrollUsb(int dir)
    {
        float total = usbContent.rect.height - ((RectTransform)usbScroll.viewport).rect.height;
        if (total <= 0) return;
        float step = T_BODY * 1.3f * 4f;
        usbScroll.verticalNormalizedPosition = Mathf.Clamp01(usbScroll.verticalNormalizedPosition - dir * step / total);
    }
}
