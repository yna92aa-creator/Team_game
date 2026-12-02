using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

internal sealed class DetectiveNotebook : MonoBehaviour
{
    sealed class Evidence
    {
        internal string title;
        internal string details;
        internal Texture[] images;
        internal Action reopen;
    }

    static readonly Dictionary<string, Dictionary<string, Evidence>> cases = new();
    static DetectiveNotebook active;
    static int closedFrame = -1;
    internal static bool BlocksInput => active != null || closedFrame == Time.frameCount;
    internal static bool IsCase(string path) => path == FirstPersonDetective.RadioScenePath ||
        path == OpeningSequence.HotelGymScenePath || path == OpeningSequence.TeamGameScenePath;

    CursorLockMode previousLock;
    bool previousVisibility;
    GameObject view;
    RectTransform rows;
    ScrollRect scroll;
    Text heading;
    GameObject back;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetRecords()
    {
        cases.Clear();
        active = null;
        closedFrame = -1;
    }

    internal static void Record(string id, string title, string details = null, Texture[] images = null, Action reopen = null)
    {
        string path = SceneManager.GetActiveScene().path;
        if (!IsCase(path) || string.IsNullOrWhiteSpace(title)) return;
        if (!cases.TryGetValue(path, out var entries))
            cases.Add(path, entries = new Dictionary<string, Evidence>());
        if (entries.ContainsKey(id)) return;

        if (images != null)
        {
            for (int i = 0; i < images.Length; i++)
            {
                if (images[i] is not RenderTexture rendered || !rendered) continue;
                var previous = RenderTexture.active;
                var copy = new Texture2D(rendered.width, rendered.height, TextureFormat.RGBA32, false);
                try
                {
                    RenderTexture.active = rendered;
                    copy.ReadPixels(new Rect(0, 0, rendered.width, rendered.height), 0, 0);
                    copy.Apply(false, true);
                    images[i] = copy;
                }
                finally { RenderTexture.active = previous; }
            }
        }
        entries.Add(id, new Evidence { title = title, details = details, images = images, reopen = reopen });
    }

    internal void Open()
    {
        if (active != null || DocumentViewer.IsOpen || PhotoZoom.IsOpen || PhotoViewer.IsShowing ||
            PhoneUI.IsOpen || PortablePhone.PhoneUI.IsOpen || PCMessageUI.IsOpen || MailApp.IsOpen ||
            InspectTarget.Active != null || DialogueTarget.IsTalking || TeamGameSoundSettings.IsOpen)
            return;
        if (!view) BuildView();
        active = this;
        previousLock = Cursor.lockState;
        previousVisibility = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        view.SetActive(true);
        ShowList();
    }

    void Update()
    {
        if (active == this && PhoneInput.EscDown()) Close();
    }

    void OnDisable() => Close();

    void Close()
    {
        if (active != this) return;
        closedFrame = Time.frameCount;
        active = null;
        view.SetActive(false);
        Cursor.lockState = previousLock;
        Cursor.visible = previousVisibility;
    }

    void ClearRows()
    {
        foreach (Transform row in rows)
        {
            row.gameObject.SetActive(false);
            Destroy(row.gameObject);
        }
    }

    void ShowList()
    {
        ClearRows();
        heading.text = "탐정노트 · 수집 증거";
        back.SetActive(false);
        var hintRow = DeductionSubmissionUI.Box("Clue hint", rows, 0, 0, 1, 1, new Color32(207, 175, 132, 255));
        hintRow.gameObject.AddComponent<LayoutElement>().minHeight = 48f;
        var hintButton = hintRow.gameObject.AddComponent<Button>();
        DeductionSubmissionUI.StyleControl(hintButton, hintRow.GetComponent<Image>());
        AddLabel(hintRow, "아직 못 찾은 단서 힌트", 19).alignment = TextAnchor.MiddleCenter;
        hintButton.onClick.AddListener(ShowHint);

        cases.TryGetValue(gameObject.scene.path, out var entries);
        if (entries == null || entries.Count == 0)
            AddLabel(rows, "아직 수집한 증거가 없습니다.", 19);
        else
            foreach (var evidence in entries.Values)
            {
                var row = DeductionSubmissionUI.Box("Evidence", rows, 0, 0, 1, 1, new Color32(238, 215, 181, 255));
                row.gameObject.AddComponent<LayoutElement>().minHeight = 44f;
                var button = row.gameObject.AddComponent<Button>();
                DeductionSubmissionUI.StyleControl(button, row.GetComponent<Image>());
                var label = AddLabel(row, evidence.title, 19);
                label.rectTransform.offsetMin = new Vector2(12, 4);
                label.rectTransform.offsetMax = new Vector2(-12, -4);
                button.onClick.AddListener(() => ShowEvidence(evidence));
            }
        ResetScroll();
    }

    void ShowHint()
    {
        ClearRows();
        heading.text = "아직 못 찾은 단서 힌트";
        back.SetActive(true);
        AddLabel(rows, FindNearestClue(), 22).alignment = TextAnchor.UpperLeft;
        ResetScroll();
    }

    string FindNearestClue()
    {
        Scene scene = gameObject.scene;
        cases.TryGetValue(scene.path, out var entries);
        var detective = FirstPersonDetective.Instance;
        var walker = FindAnyObjectByType<FirstPersonWalker>();
        var camera = Camera.main;
        Vector3 position = detective && detective.gameObject.scene == scene ? detective.transform.position :
            walker && walker.gameObject.scene == scene ? walker.transform.position :
            camera ? camera.transform.position : transform.position;
        float nearest = float.PositiveInfinity;
        string message = "이 사건에서 더 안내할 수 있는 미수집 단서가 없습니다.";
        var passage = FindAnyObjectByType<RoomPassage>();
        string Place(Component target, string fallback)
        {
            return scene.path == FirstPersonDetective.RadioScenePath && passage
                ? passage.ClueLocation(target.transform) : fallback;
        }

        bool Collected(string id) => id != null && entries?.ContainsKey(id) == true;

        void Consider(Component target, string id, Vector3 cluePosition, string location, string description)
        {
            if (!target || !target.gameObject.activeInHierarchy || target.gameObject.scene != scene ||
                Collected(id) || string.IsNullOrWhiteSpace(description)) return;
            float distance = (cluePosition - position).sqrMagnitude;
            if (distance >= nearest) return;
            nearest = distance;
            message = $"{location}에 {description} 있을 것 같다.";
        }

        foreach (var target in FindObjectsByType<DocumentClickTarget>())
        {
            var (location, description) = DocumentHint(target.docId);
            Consider(target, "document:" + target.docId, target.transform.position,
                location ?? Place(target, "현장"), description);
        }
        foreach (var target in FindObjectsByType<RFIDUsbTarget>())
            if (!RFIDUsbTarget.IsTaken(target.readerIndex))
                Consider(target, "rfid:" + target.readerIndex, target.transform.position,
                    target.Info.place + " 출입문 옆 리더기", "출입 기록 USB가");
        foreach (var target in FindObjectsByType<PCClickTarget>())
            for (int i = 0; i < RFIDUsbTarget.Readers.Length; i++)
                if (RFIDUsbTarget.IsPluggedIn(i, target))
                    Consider(target, "rfid-log:" + i, target.transform.position,
                        Place(target, "현장") + " 컴퓨터", "USB에 담긴 출입 기록이");
        foreach (var target in FindObjectsByType<PhotoZoom>())
            if (target.photo || target.IsWetHandkerchief)
                Consider(target, "zoom:" + target.name, target.transform.position, Place(target, "현장"),
                    target.IsWetHandkerchief ? "자세히 살펴볼 만한 손수건이" :
                    target.IsOnAirSign ? "방송 상태를 알려주는 표시등이" : "자세히 볼 만한 사진이");
        foreach (var target in FindObjectsByType<PhotoViewer>())
            Consider(target, "photo:" + target.name, target.transform.position, target.HintPlace, target.HintDescription);
        foreach (var target in FindObjectsByType<InspectTarget>())
            Consider(target, "inspect:" + target.name, target.transform.position, "게시판", "확인해 볼 만한 공지가");
        foreach (var target in FindObjectsByType<PhoneClickTarget>())
            if (target.gameObject.scene == scene && target.HasUncollectedConversation(Collected))
                Consider(target, null, target.InteractionPoint, Place(target, "현장") + " 휴대폰", "아직 읽지 않은 대화가");
        foreach (var target in FindObjectsByType<PortablePhone.PortablePhoneTarget>())
            if (target.gameObject.scene == scene && target.HasUncollectedConversation(Collected))
                Consider(target, null, target.transform.position, "현장의 휴대폰", "아직 읽지 않은 대화가");
        foreach (var target in FindObjectsByType<LaptopMailOpener>())
            if (target.gameObject.scene == scene && target.App && target.App.HasUncollectedMail(Collected))
                Consider(target, null, target.transform.position, "노트북 메일함", "확인해 볼 만한 메일이");
        foreach (var target in FindObjectsByType<HotelGymClue>())
            Consider(target, target.NotebookId, target.PromptPosition(target.transform.position),
                "카페 안", $"살펴볼 만한 물건({target.NotebookTitle})이");
        foreach (var target in FindObjectsByType<HotelGymEvidence>())
            if (target.LipstickHintTarget is { } lipstick && lipstick)
                Consider(lipstick, "gym:lipstick", lipstick.bounds.center, "카페 바닥", "떨어진 물건이");
        return message;
    }

    static (string location, string description) DocumentHint(string id) => id switch
    {
        DocumentViewer.Receipt => ("원형 테이블 위", "배달 시간을 확인할 영수증이"),
        DocumentViewer.Contract => ("오승재의 첫 번째 서랍", "계약 관련 서류가"),
        DocumentViewer.Approval => ("오승재의 두 번째 서랍", "결재 관련 서류가"),
        DocumentViewer.Resignation => ("오승재의 세 번째 서랍", "인사 관련 서류가"),
        DocumentViewer.WriterResignation => (null, "메인 작가의 사직서가"),
        DocumentViewer.TodayCueSheet => ("양명진의 책상 위", "오늘 방송 순서를 적은 큐시트가"),
        DocumentViewer.OldCueSheet => ("양명진의 두 번째 서랍", "이전 방송의 큐시트가"),
        DocumentViewer.StoreReceipt => ("양명진의 휴지통 안", "구매 내역을 확인할 종이가"),
        DocumentViewer.BusinessCards => ("양명진의 첫 번째 서랍", "연락처를 확인할 명함이"),
        DocumentViewer.SoheuiScript => ("문소희의 서랍", "방송 클로징 원고가"),
        DocumentViewer.SubDJTermination => ("구석방 짐 상자 위", "계약 관련 통보서가"),
        DocumentViewer.SubDJBadge => ("구석방", "신분을 확인할 방문증이"),
        DocumentViewer.SubDJCamera => ("구석방", "사진이 든 카메라가"),
        DocumentViewer.SubDJNotebook => ("구석방", "기획 내용을 적은 노트가"),
        DocumentViewer.SubDJCueSheets => ("구석방 문 밑", "방송 기록을 확인할 큐시트가"),
        DocumentViewer.SubDJDoorNotice => ("구석방 문 바깥", "출입 관련 안내문이"),
        DocumentViewer.StudioBrokenUSB => ("라디오룸 시신 옆 바닥", "부서진 물건이"),
        DocumentViewer.StudioBroadcastChecklist => (null, "방송 준비 작업을 적은 체크리스트가"),
        DocumentViewer.StudioScrapbook => (null, "지난 방송을 정리한 스크랩북이"),
        DocumentViewer.StudioListenerReport => (null, "청취자 반응을 정리한 보고서가"),
        DocumentViewer.StudioArchive0520 => (null, "5월 20일 방송 기록이"),
        DocumentViewer.WritersWhiteboard => ("화이트보드", "방송 진행표가"),
        DocumentViewer.WritersBinders => ("수납장", "문서 바인더가"),
        _ => (null, null)
    };

    void ShowEvidence(Evidence evidence)
    {
        if (evidence.reopen != null)
        {
            Close();
            evidence.reopen();
            return;
        }
        ClearRows();
        heading.text = evidence.title;
        back.SetActive(true);
        if (!string.IsNullOrEmpty(evidence.details))
            AddLabel(rows, evidence.details, 19).alignment = TextAnchor.UpperLeft;
        if (evidence.images != null)
            foreach (var texture in evidence.images)
            {
                if (!texture) continue;
                var frame = DeductionSubmissionUI.Rect("Evidence image", rows, 0, 0, 1, 1);
                float availableWidth = scroll.viewport.rect.width - 32f;
                float height = Mathf.Min(scroll.viewport.rect.height * .85f, availableWidth * texture.height / texture.width);
                frame.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
                var image = DeductionSubmissionUI.Rect("Image", frame, 0, 0, 1, 1);
                var graphic = image.gameObject.AddComponent<RawImage>();
                graphic.texture = texture;
                graphic.raycastTarget = false;
                var aspect = image.gameObject.AddComponent<AspectRatioFitter>();
                aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                aspect.aspectRatio = (float)texture.width / texture.height;
            }
        ResetScroll();
    }

    void ResetScroll()
    {
        Canvas.ForceUpdateCanvases();
        scroll.StopMovement();
        scroll.verticalNormalizedPosition = 1f;
    }

    void BuildView()
    {
        view = new GameObject("Collected Evidence Canvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        view.transform.SetParent(transform, false);
        var canvas = view.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1400;
        var scaler = view.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(960, 540);
        scaler.matchWidthOrHeight = 0f;

        DeductionSubmissionUI.Box("Backdrop", view.transform, 0, 0, 1, 1, new Color(0f, 0f, 0f, .72f));
        var panel = DeductionSubmissionUI.FramedBox("Notebook", view.transform, .1f, .12f, .9f, .88f,
            new Color32(254, 244, 222, 255), new Color32(128, 93, 67, 255));

        var header = DeductionSubmissionUI.Rect("Header", panel, .06f, .80f, .64f, .97f);
        heading = AddLabel(header, "", 26);
        heading.fontStyle = FontStyle.Bold;
        heading.resizeTextForBestFit = true;
        heading.resizeTextMinSize = 14;
        heading.resizeTextMaxSize = 26;
        var backRect = DeductionSubmissionUI.Box("Back", panel, .65f, .82f, .79f, .95f, new Color32(221, 192, 153, 255));
        back = backRect.gameObject;
        var backButton = back.AddComponent<Button>();
        DeductionSubmissionUI.StyleControl(backButton, back.GetComponent<Image>());
        AddLabel(backRect, "목록", 19).alignment = TextAnchor.MiddleCenter;
        backButton.onClick.AddListener(ShowList);
        var close = DeductionSubmissionUI.Box("Close", panel, .80f, .82f, .94f, .95f, new Color32(221, 192, 153, 255));
        var button = close.gameObject.AddComponent<Button>();
        DeductionSubmissionUI.StyleControl(button, close.GetComponent<Image>());
        AddLabel(close, "닫기", 19).alignment = TextAnchor.MiddleCenter;
        button.onClick.AddListener(Close);

        var viewport = DeductionSubmissionUI.Box("Evidence list", panel, .06f, .07f, .94f, .78f, new Color(1f, 1f, 1f, .28f));
        viewport.gameObject.AddComponent<RectMask2D>();
        scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        rows = DeductionSubmissionUI.Rect("Rows", viewport, 0, 1, 1, 1);
        rows.pivot = new Vector2(.5f, 1f);
        var layout = rows.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(16, 16, 14, 14);
        layout.spacing = 10;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandHeight = false;
        rows.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.content = rows;
        view.SetActive(false);
    }

    static Text AddLabel(RectTransform parent, string title, int size)
    {
        var label = DeductionSubmissionUI.Rect("Label", parent, 0, 0, 1, 1).gameObject.AddComponent<Text>();
        label.font = GameFonts.Korean;
        label.text = title;
        label.fontSize = size;
        label.supportRichText = false;
        label.alignment = TextAnchor.MiddleLeft;
        label.color = OpeningSequence.CasePhotoEntryInk;
        label.raycastTarget = false;
        return label;
    }
}
