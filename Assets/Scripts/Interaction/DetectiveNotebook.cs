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
        internal Texture cardImage;   // 카드에만 쓰는 물건 사진
        internal Action reopen;
        internal bool testimony, placeholder;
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
    Text heading, counter;
    GameObject back;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetRecords()
    {
        cases.Clear();
        active = null;
        closedFrame = -1;
    }

    internal static void RecordTestimony(string id, string speaker, string line, Camera camera)
    {
        string path = SceneManager.GetActiveScene().path;
        if (!IsCase(path) || string.IsNullOrWhiteSpace(line) ||
            (cases.TryGetValue(path, out var entries) && entries.ContainsKey(id))) return;
        if (path == OpeningSequence.TeamGameScenePath)
        {
            string resource = speaker == "한도현" ? "NotebookHanDohyeon" :
                speaker == "윤서하" ? "NotebookYunSeoha" : null;
            if (resource != null)
            {
                var photo = Resources.Load<Texture2D>("OpeningCaseImages/" + resource);
                if (photo)
                {
                    Record(id, speaker, line, new Texture[] { photo }, testimony: true);
                    return;
                }
            }
        }
        var portrait = RenderTexture.GetTemporary(320, 240, 24);
        try
        {
            var request = new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest
                { destination = portrait };
            bool supported = camera && UnityEngine.Rendering.RenderPipeline.SupportsRenderRequest(camera, request);
            if (supported)
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera, request);
            Record(id, speaker, line, supported ? new Texture[] { portrait } : null, testimony: true);
        }
        finally { RenderTexture.ReleaseTemporary(portrait); }
    }

    internal static void Record(string id, string title, string details = null, Texture[] images = null, Action reopen = null, bool testimony = false)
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
        entries.Add(id, new Evidence { title = title, details = details, images = images, reopen = reopen, testimony = testimony });
    }

    internal static bool NeedsCardImage(string id) =>
        cases.TryGetValue(SceneManager.GetActiveScene().path, out var entries) &&
        entries.TryGetValue(id, out var item) && !item.cardImage;

    // 02 서류: 카드용 윗부분 사진과 책 안에서 보여 줄 전체 사진
    internal static void SetDocumentImages(string id, Texture card, Texture page)
    {
        if (cases.TryGetValue(SceneManager.GetActiveScene().path, out var entries) && entries.TryGetValue(id, out var item))
        {
            item.cardImage = card;
            item.images = new[] { page };
        }
    }

    internal static void SetCardImage(string id, Texture image)
    {
        if (cases.TryGetValue(SceneManager.GetActiveScene().path, out var entries) && entries.TryGetValue(id, out var item))
            item.cardImage = image;
    }

    internal static void RecordRadioDevice(string id, string title)
    {
        if (SceneManager.GetActiveScene().path == FirstPersonDetective.RadioScenePath)
            Record(id, title, "내용 확인은 사건 현장에서 가능");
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
        testimonyPage = false;
        radioPage = 0;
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

    const string NotebookTitle = "<탐정노트 - 수집한 증거>";
    const string TestimonyTitle = "<용의자의 증언>";
    static readonly (string Id, string Title)[] ProfessorSlots =
    {
        ("photo:Desk_Calendar", "달력"), ("photo:Photo_Frame", "사진"),
        ("photo:Open_CCTV", "CCTV(1)"), ("photo:Hall_CCTV", "CCTV(2)"),
        ("photo:Corridor_Board", "게시판"), ("photo:Newspaper Interaction", "신문"),
        ("photo:Drawer2_Manuscript", "원고지"), ("photo:Shining_Sea_Book", "책"),
        ("photo:EcoBag", "소지품"), ("photo:WiFi_Sign", "와이파이 안내문"),
        ("device:laptop", "노트북"), ("device:bench-phone", "한도현의 핸드폰"),
        ("device:sofa-phone", "윤서하의 핸드폰")
    };
    static readonly (string Id, string Title)[] HotelSlots =
    {
        ("gym:lipstick", "소지품"), ("gym:Magazine_Interview", "테이블 위"),
        ("gym:phone:cafe", "핸드폰(1)"), ("gym:phone:actor", "핸드폰(2)"),
        ("gym:Jam", "밤잼"), ("gym:Menu_In", "메뉴판"), ("gym:Waste", "쓰레기")
    };
    // 02: 클릭하면 화면이 뜨는 것만 증거로 셈 (문 옆 USB 2개 제외). 제목이 null 이면 기록된 제목 그대로.
    // ':' 로 끝나면 그걸로 시작하는 기록 아무거나
    static readonly (string Id, string Title)[] RadioStudioSlots =
    {
        ("zoom:Studio_OnAirSign", null), ("zoom:Soheui_WetHandkerchief", null),
        ("zoom:C_FamilyPhoto", null),
        ("document:" + DocumentViewer.StudioBrokenUSB, null),
        ("document:" + DocumentViewer.StudioBroadcastChecklist, null),
        ("document:" + DocumentViewer.StudioScrapbook, null),
        ("document:" + DocumentViewer.SoheuiScript, null),
        ("document:" + DocumentViewer.SubDJTermination, null),
        ("document:" + DocumentViewer.SubDJBadge, null),
        ("document:" + DocumentViewer.SubDJCamera, null),
        ("document:" + DocumentViewer.SubDJNotebook, null),
        ("document:" + DocumentViewer.SubDJCueSheets, null),
        ("document:" + DocumentViewer.SubDJDoorNotice, null)
    };
    static readonly (string Id, string Title)[] RadioWritersSlots =
    {
        ("document:" + DocumentViewer.Receipt, null),
        ("document:" + DocumentViewer.Contract, null),
        ("document:" + DocumentViewer.Approval, null),
        ("document:" + DocumentViewer.Resignation, null),
        ("document:" + DocumentViewer.WriterResignation, null),
        ("document:" + DocumentViewer.TodayCueSheet, null),
        ("document:" + DocumentViewer.OldCueSheet, null),
        ("document:" + DocumentViewer.StoreReceipt, null),
        ("document:" + DocumentViewer.BusinessCards, null),
        ("document:" + DocumentViewer.WritersWhiteboard, null),
        // 휴대폰·데스크탑(마지막 RadioDeviceSlots 개)은 오른쪽 마지막 장에 따로 모음
        ("radio-phone:휴대폰", "서랍 속 휴대폰"),
        ("radio-phone:" + SoheuiEvidenceSetup.PhoneObjectName, "테이블 위 휴대폰"),
        ("radio-phone:" + DeadManPhoneSetup.ObjectName, "바닥 위 휴대폰"),
        ("radio-pc:모니터 1", "라디오룸 데스크탑"),
        ("radio-pc:책상 2 모니터", "공용 데스크탑")
    };
    const int RadioDeviceSlots = 5;
    RectTransform leftCards, rightCards, statements;
    GameObject spread, nextPage, previousPage, testimonyHeading;
    ScrollRect leftScroll, rightScroll, statementScroll;
    bool testimonyPage;
    int radioPage;
    List<Evidence> overflowEvidence = new();

    void ShowList()
    {
        bool hotel = gameObject.scene.path == OpeningSequence.HotelGymScenePath;
        if (hotel) testimonyPage = false;
        bool radio = gameObject.scene.path == FirstPersonDetective.RadioScenePath;
        heading.text = NotebookTitle;
        heading.gameObject.SetActive(radio || !testimonyPage);
        testimonyHeading.SetActive(!radio && testimonyPage);
        back.SetActive(false);
        scroll.gameObject.SetActive(false);
        spread.SetActive(true);
        leftScroll.gameObject.SetActive(radio || !testimonyPage || gameObject.scene.path == OpeningSequence.TeamGameScenePath);
        rightScroll.gameObject.SetActive(radio || !testimonyPage);
        statementScroll.gameObject.SetActive(!radio && testimonyPage);
        nextPage.SetActive(!hotel && !testimonyPage);
        previousPage.SetActive(testimonyPage);
        ClearChildren(leftCards);
        ClearChildren(rightCards);
        ClearChildren(statements);

        cases.TryGetValue(gameObject.scene.path, out var entries);
        counter.gameObject.SetActive(false);   // 수집 현황은 각 사건 그리기에서 켬
        if (radio)
            DrawRadioPages(entries);
        else
            DrawCasePages(entries);

        Canvas.ForceUpdateCanvases();
        foreach (var page in new[] { leftScroll, rightScroll, statementScroll })
        {
            page.StopMovement();
            page.verticalNormalizedPosition = 1f;
        }
    }

    void DrawRadioPages(Dictionary<string, Evidence> entries)
    {
        const int cardsPerSide = 6;
        var studioCards = new List<Evidence>();
        var writersCards = new List<Evidence>();
        // 정해진 칸만 보여줌: 조사 중에 장 수·증거 수가 늘지 않게
        int found = AddRadioSlots(studioCards, RadioStudioSlots, entries) +
                    AddRadioSlots(writersCards, RadioWritersSlots, entries);

        // 오른쪽: 서류는 6개씩, 마지막 장은 휴대폰·데스크탑만
        int documents = writersCards.Count - RadioDeviceSlots;
        int documentPages = Mathf.CeilToInt(documents / (float)cardsPerSide);
        int totalPages = Mathf.Max(Mathf.CeilToInt(studioCards.Count / (float)cardsPerSide), documentPages + 1);
        heading.text = NotebookTitle;
        previousPage.SetActive(radioPage > 0);
        nextPage.SetActive(radioPage < totalPages - 1);

        int first = radioPage * cardsPerSide;
        int end = first + cardsPerSide;
        DrawCards(leftCards, studioCards, Mathf.Min(first, studioCards.Count), Mathf.Min(end, studioCards.Count), frameThumbnail: true);
        if (radioPage < documentPages)
            DrawCards(rightCards, writersCards, first, Mathf.Min(end, documents), frameThumbnail: true);
        else if (radioPage == documentPages)
            DrawCards(rightCards, writersCards, documents, writersCards.Count);

        counter.text = $"수집한 증거  {found} / {RadioStudioSlots.Length + RadioWritersSlots.Length}";
        counter.gameObject.SetActive(true);
    }

    static int AddRadioSlots(List<Evidence> records, (string Id, string Title)[] slots, Dictionary<string, Evidence> entries)
    {
        int found = 0;
        foreach (var slot in slots)
        {
            Evidence item = null;
            if (entries != null)
            {
                if (slot.Id.EndsWith(":", StringComparison.Ordinal))
                {
                    foreach (var pair in entries)
                        if (pair.Key.StartsWith(slot.Id, StringComparison.Ordinal)) { item = pair.Value; break; }
                }
                else entries.TryGetValue(slot.Id, out item);
            }
            if (item == null) { records.Add(new Evidence { title = "?", placeholder = true }); continue; }
            found++;
            records.Add(slot.Title == null ? item : new Evidence
                { title = slot.Title, details = item.details, images = item.images, reopen = item.reopen,
                  cardImage = item.cardImage ? item.cardImage : CardImage(slot.Id) });
        }
        return found;
    }

    void DrawCasePages(Dictionary<string, Evidence> entries)
    {
        var records = new List<Evidence>();
        bool professor = gameObject.scene.path == OpeningSequence.TeamGameScenePath;
        bool hotel = gameObject.scene.path == OpeningSequence.HotelGymScenePath;
        if (!testimonyPage && (professor || hotel))
        {
            foreach (var slot in hotel ? HotelSlots : ProfessorSlots)
            {
                Evidence item = null;
                if (entries != null && !entries.TryGetValue(slot.Id, out item) && slot.Title == "게시판")
                    entries.TryGetValue("inspect:Corridor_Board", out item);
                records.Add(item == null ? new Evidence { title = "??", placeholder = true } :
                    new Evidence { title = slot.Title, images = item.images, details = item.details, reopen = item.reopen,
                        cardImage = CardImage(slot.Id) });
            }
        }
        if (!hotel && entries != null)
            foreach (var pair in entries)
            {
                if (pair.Key.StartsWith("device-note:", StringComparison.Ordinal) ||
                    (professor && (pair.Key.StartsWith("mail:", StringComparison.Ordinal) ||
                        pair.Key.StartsWith("portable-chat:", StringComparison.Ordinal))))
                    continue;
                var item = pair.Value;
                if (item.testimony != testimonyPage) continue;
                if (!testimonyPage && professor && (pair.Key == "inspect:Corridor_Board" ||
                    Array.Exists(ProfessorSlots, slot => slot.Id == pair.Key))) continue;
                records.Add(item);
            }

        const int cardsPerSpread = 12;
        if (professor)
        {
            if (testimonyPage)
                DrawCards(leftCards, overflowEvidence, 0, overflowEvidence.Count);
            else
            {
                int firstCount = Mathf.Min(cardsPerSpread, records.Count);
                DrawCards(leftCards, records, 0, Mathf.Min(6, firstCount));
                DrawCards(rightCards, records, Mathf.Min(6, firstCount), firstCount);
            }
        }
        else if (!testimonyPage)
        {
            int split = (records.Count + 1) / 2;
            DrawCards(leftCards, records, 0, split);
            DrawCards(rightCards, records, split, records.Count);
        }

        // 수집 현황: "수집한 증거 3 / 12"
        counter.gameObject.SetActive(!testimonyPage);
        if (!testimonyPage)
        {
            int found = records.FindAll(r => !r.placeholder).Count;
            counter.text = professor || hotel ? $"수집한 증거  {found} / {records.Count}" : $"수집한 증거  {found}개";
        }

        if (testimonyPage)
        {
            if (records.Count == 0)
                AddLabel(statements, "아직 들은 증언이 없습니다.", 17).alignment = TextAnchor.UpperLeft;
            for (int i = 0; i < records.Count; i++)
                AddCard(statements, records[i], i % 2, 2, i / 2, 124);
            statements.sizeDelta = new Vector2(0, Mathf.Max(30, ((records.Count + 1) / 2) * 124));
        }
        else
        {
            if (records.Count == 0)
                AddLabel(leftCards, "아직 수집한 증거가 없습니다.", 17).alignment = TextAnchor.UpperLeft;
            overflowEvidence = professor && records.Count > cardsPerSpread
                ? records.GetRange(cardsPerSpread, records.Count - cardsPerSpread) : new List<Evidence>();
        }
    }

    void DrawCards(RectTransform page, List<Evidence> records, int start, int end, bool frameThumbnail = false)
    {
        for (int i = start; i < end; i++)
        {
            int index = i - start;
            if (NewCardStyle) AddCard(page, records[i], index % 3, 3, index / 3, 134, 108, frameThumbnail: frameThumbnail);
            else AddCard(page, records[i], index % 3, 3, index / 3, 116, frameThumbnail: frameThumbnail);
        }
        page.sizeDelta = NewCardStyle
            ? new Vector2(0, Mathf.Max(30, ((end - start + 2) / 3) * 134 + CardTopRoom))
            : new Vector2(0, Mathf.Max(30, ((end - start + 2) / 3) * 116));
    }

    GameObject MakePageTurn(RectTransform parent, bool forward)
    {
        float left = forward ? .83f : .045f;
        float right = forward ? .97f : .20f;
        var area = DeductionSubmissionUI.Box("Page turn", parent, left, .045f, right, .145f, Color.clear);
        var label = AddLabel(area, forward ? "다음 장  ›" : "‹  이전 장", 16);
        label.alignment = forward ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
        var button = area.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() =>
        {
            if (gameObject.scene.path == FirstPersonDetective.RadioScenePath)
                radioPage += forward ? 1 : -1;
            else
                testimonyPage = forward;
            ShowList();
        });
        return area.gameObject;
    }

    static void ClearChildren(RectTransform parent)
    {
        foreach (Transform child in parent)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }
    }

    const float CardTopRoom = 14f;
    // 새 카드 모양(폴라로이드·점선 칸·넓은 줄 간격): 01·02·03 모두
    bool NewCardStyle => true;
    static readonly Color32 PlaceholderInk = new Color32(170, 146, 112, 255);

    void AddCard(RectTransform page, Evidence evidence, int column, int columns, int row, float height, float cardHeight = -1, bool frameThumbnail = false)
    {
        bool empty = evidence.placeholder && NewCardStyle;
        bool polaroid = NewCardStyle && !evidence.placeholder && !evidence.testimony;
        bool fittedCard = evidence.title is "게시판" or "한도현의 핸드폰" or "윤서하의 핸드폰";
        RectTransform card;
        if (empty)
        {
            // 아직 못 찾은 칸: 옅은 종이색 + 점선 테두리
            card = DeductionSubmissionUI.Box("Evidence slot", page, (column + .04f) / columns, 1,
                (column + .96f) / columns, 1, new Color32(246, 233, 205, 110));
        }
        else if (polaroid)
        {
            // 찾은 증거: 폴라로이드 사진처럼 흰 테두리, 그림자, 살짝 기울임
            card = DeductionSubmissionUI.Box("Evidence card", page, (column + .04f) / columns, 1,
                (column + .96f) / columns, 1, new Color32(253, 251, 246, 255));
            var shadow = card.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, .28f);
            shadow.effectDistance = new Vector2(2.5f, -3.5f);
            if (!fittedCard && !frameThumbnail)
                card.localRotation = Quaternion.Euler(0, 0, Tilt(evidence.title));
        }
        else
            card = DeductionSubmissionUI.FramedBox("Evidence card", page, (column + .04f) / columns, 1,
                (column + .96f) / columns, 1, new Color32(252, 240, 211, 255), new Color32(178, 150, 110, 255));
        float top = cardHeight > 0 ? CardTopRoom : 0f;   // 첫 줄 테이프가 위에서 잘리지 않게
        card.offsetMin = new Vector2(0, cardHeight > 0 ? -row * height - top - cardHeight : -(row + 1) * height + 8);
        card.offsetMax = new Vector2(0, -row * height - top);
        var button = card.gameObject.AddComponent<Button>();
        DeductionSubmissionUI.StyleControl(button, card.GetComponent<Image>());
        button.interactable = !empty;
        if (empty)
        {
            var colors = button.colors;
            colors.disabledColor = Color.white;     // 회색으로 어둡게 칠하지 않는다
            button.colors = colors;
            AddDashedBorder(card, PlaceholderInk);
        }
        button.onClick.AddListener(() => ShowEvidence(evidence));
        if (polaroid)
        {
            var tape = DeductionSubmissionUI.Box("Masking tape", card, .33f, .94f, .67f, 1.07f, new Color32(214, 182, 112, 230));
            tape.localRotation = Quaternion.Euler(0, 0, -Tilt(evidence.title + "tape") * 1.6f);
            tape.GetComponent<Image>().raycastTarget = false;
        }
        var mat = DeductionSubmissionUI.Box("Photo mat", card, .06f, .30f, .94f, .94f,
            empty ? new Color32(0, 0, 0, 0) : polaroid ? new Color32(236, 228, 214, 255) : new Color32(224, 205, 171, 255));
        mat.GetComponent<Image>().raycastTarget = false;
        Texture thumbnail = evidence.cardImage;
        if (!thumbnail && evidence.images != null)
            foreach (var texture in evidence.images)
                if (texture) { thumbnail = texture; break; }
        if (thumbnail)
        {
            if (frameThumbnail)
            {
                var matImage = mat.GetComponent<Image>();
                var inset = DeductionSubmissionUI.Box("Thumbnail inset", mat, 0, 0, 1, 1, matImage.color);
                inset.offsetMin = Vector2.one * 2f;
                inset.offsetMax = Vector2.one * -2f;
                inset.GetComponent<Image>().raycastTarget = false;
                matImage.color = new Color32(111, 108, 101, 255);
                mat = inset;
            }
            var photoParent = fittedCard
                ? DeductionSubmissionUI.Rect("Photo padding", mat, .05f, .04f, .95f, .96f)
                : mat;
            var photo = DeductionSubmissionUI.Rect("Thumbnail", photoParent, 0, 0, 1, 1);
            var image = photo.gameObject.AddComponent<RawImage>();
            Rect crop = evidence.title switch
            {
                "게시판" => new Rect(.02f, .56f, .96f, .42f),
                "한도현의 핸드폰" => new Rect(.05f, .42f, .90f, .43f),
                "윤서하의 핸드폰" => new Rect(.045f, .30f, .91f, .55f),
                _ => new Rect(0f, 0f, 1f, 1f)
            };
            if (fittedCard)
            {
                image.texture = thumbnail;
                image.uvRect = crop;
                var border = image.gameObject.AddComponent<UnityEngine.UI.Outline>();
                border.effectColor = new Color32(123, 105, 82, 255);
                border.effectDistance = new Vector2(1f, 1f);
                border.useGraphicAlpha = false;
            }
            else
                SetNotebookPhoto(image, Thumbnail(thumbnail));
            image.raycastTarget = false;
            var fit = photo.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = thumbnail.width * crop.width / (thumbnail.height * crop.height);

        }
        else
        {
            var mark = AddLabel(mat, evidence.placeholder ? "?" : evidence.testimony ? "증언" : "기록", empty ? 30 : evidence.placeholder ? 32 : 16);
            mark.alignment = TextAnchor.MiddleCenter;
            if (empty) mark.color = PlaceholderInk;
        }
        var caption = AddLabel(DeductionSubmissionUI.Rect("Caption", card, .04f, .01f, .96f, .29f),
            empty ? "미발견" : evidence.title, 15);
        caption.alignment = TextAnchor.MiddleCenter;
        if (empty) caption.color = PlaceholderInk;
        caption.resizeTextForBestFit = true;
        caption.resizeTextMinSize = 10;
        caption.resizeTextMaxSize = 15;
    }

    // 같은 증거는 항상 같은 각도로 (-3° ~ 3°)
    static Texture CardImage(string id) => id switch
    {
        "photo:Photo_Frame" => Resources.Load<Texture2D>("OpeningCaseImages/NotebookPhotoFrame"),
        "photo:Open_CCTV" or "photo:Hall_CCTV" => Resources.Load<Texture2D>("OpeningCaseImages/NotebookCCTV"),
        "radio-phone:휴대폰" => Resources.Load<Texture2D>("OpeningCaseImages/RadioDrawerPhone"),
        "radio-phone:" + SoheuiEvidenceSetup.PhoneObjectName => Resources.Load<Texture2D>("OpeningCaseImages/RadioTablePhone"),
        "radio-phone:" + DeadManPhoneSetup.ObjectName => Resources.Load<Texture2D>("OpeningCaseImages/RadioFloorPhone"),
        "radio-pc:모니터 1" => Resources.Load<Texture2D>("OpeningCaseImages/RadioStudioMonitor"),
        "radio-pc:책상 2 모니터" => Resources.Load<Texture2D>("OpeningCaseImages/RadioSharedMonitor"),
        _ => null
    };

    static float Tilt(string key)
    {
        int h = 17;
        foreach (char c in key ?? "") h = unchecked(h * 31 + c);
        return ((h & 0x7fffffff) % 600) / 100f - 3f;
    }

    static void AddDashedBorder(RectTransform card, Color color)
    {
        const int dashes = 9;
        const float thick = 1.6f;
        for (int i = 0; i < dashes; i++)
        {
            float a = (i + .2f) / dashes, b = (i + .7f) / dashes;
            Dash(card, new Vector2(a, 1), new Vector2(b, 1), new Vector2(0, -thick), Vector2.zero, color);
            Dash(card, new Vector2(a, 0), new Vector2(b, 0), Vector2.zero, new Vector2(0, thick), color);
            Dash(card, new Vector2(0, a), new Vector2(0, b), Vector2.zero, new Vector2(thick, 0), color);
            Dash(card, new Vector2(1, a), new Vector2(1, b), new Vector2(-thick, 0), Vector2.zero, color);
        }
    }

    static void Dash(RectTransform parent, Vector2 min, Vector2 max, Vector2 offMin, Vector2 offMax, Color color)
    {
        var dash = DeductionSubmissionUI.Rect("Dash", parent, min.x, min.y, max.x, max.y);
        dash.offsetMin = offMin;
        dash.offsetMax = offMax;
        var image = dash.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
    }

    void ShowDetailPage()
    {
        if (counter) counter.gameObject.SetActive(false);
        spread.SetActive(false);
        scroll.gameObject.SetActive(true);
    }

    static ScrollRect MakePageScroll(RectTransform panel, string name, float x0, float y0, float x1, float y1,
        out RectTransform content)
    {
        var viewport = DeductionSubmissionUI.Box(name, panel, x0, y0, x1, y1, Color.clear);
        viewport.gameObject.AddComponent<RectMask2D>();
        var page = viewport.gameObject.AddComponent<ScrollRect>();
        page.viewport = viewport;
        page.horizontal = false;
        page.movementType = ScrollRect.MovementType.Clamped;
        content = DeductionSubmissionUI.Rect("Cards", viewport, 0, 1, 1, 1);
        content.pivot = new Vector2(.5f, 1f);
        page.content = content;
        return page;
    }

    static readonly (string Title, string Detail)[] PhoneNotes =
    {
        ("아빠와의 문자내역", "오후 7시쯤 주고받은 문자로 볼 때, 한도현은 그 무렵 아버지를 만난 듯하다."),
        ("새온카드 결제내역", "오후 9시 45분, 24시 편의점 수원역점에서 결제한 기록이 남아 있다."),
        ("서울역 셀카", "9월 29일, 한도현이 서울역에서 찍은 셀카다."),
        ("QR코드", "이 QR코드로 한도현의 KTX 승차권을 확인할 수 있다.")
    };
    static readonly (string Title, string Detail)[] LaptopNotes =
    {
        ("별빛 출판사와의 약속", "보낸 메일에는 9월 29일 오후 7시, 별빛출판사 계약 담당자와 만나기로 한 약속이 적혀 있다."),
        ("한지석의 유언장", "유언장에는 한도현이 상속인으로 지정되어 있다."),
        ("윤서하와의 대화", "윤서하가 여러 번 연락했지만, 대화 기록에 한지석의 답장은 없다."),
        ("새온은행 알림내역", "은행 알림을 보면 한지석이 한도현의 대출을 대신 상환한 듯하다.")
    };

    internal static bool HasDeviceRecord(string id) =>
        cases.TryGetValue(SceneManager.GetActiveScene().path, out var entries) && entries.ContainsKey(id);

    internal static void DiscoverDeviceNote(string device, int index)
    {
        if (SceneManager.GetActiveScene().path == OpeningSequence.TeamGameScenePath)
            Record("device-note:" + device + ":" + index, "확인한 단서");
    }

    void AddDeviceNotes(string device)
    {
        bool laptop = device == "노트북";
        if (laptop && !MailApp.WifiConnected)
        {
            // '노트북' 이름 바로 아래 가운데, 조금 작게
            var hint = AddLabel(rows, "와이파이 연결이 필요할 것 같다.", 15);
            hint.alignment = TextAnchor.MiddleCenter;
        }
        cases.TryGetValue(gameObject.scene.path, out var entries);
        var notes = laptop ? LaptopNotes : PhoneNotes;
        for (int i = 0; i < notes.Length; i++)
        {
            bool unlocked = entries?.ContainsKey("device-note:" + (laptop ? "laptop" : "phone") + ":" + i) == true;
            var box = DeductionSubmissionUI.FramedBox("Device note", rows, 0, 0, 1, 1,
                new Color32(250, 237, 207, 255), new Color32(174, 144, 104, 255));
            box.gameObject.AddComponent<LayoutElement>().preferredHeight = unlocked ? 95f : 44f;
            var font = Resources.Load<Font>("Fonts/April16Promise");
            if (!unlocked)
            {
                var unknown = AddLabel(box, "??", 17);
                unknown.font = font ? font : unknown.font;
                unknown.alignment = TextAnchor.MiddleCenter;
                continue;
            }

            var title = AddLabel(DeductionSubmissionUI.Rect("Note title", box, .025f, .59f, .975f, .89f),
                notes[i].Title, 19);
            title.font = font ? font : title.font;
            title.fontStyle = FontStyle.Bold;
            var body = AddLabel(DeductionSubmissionUI.Rect("Note body", box, .025f, .10f, .975f, .52f),
                notes[i].Detail, 17);
            body.font = font ? font : body.font;
            body.alignment = TextAnchor.UpperLeft;
            body.resizeTextForBestFit = true;
            body.resizeTextMinSize = 13;
            body.resizeTextMaxSize = 17;
        }
    }

    // 큰 증거 사진을 카드 크기로 단계별(절반씩)로 줄여 계단 현상 없이 선명하게 만든다.
    static readonly Dictionary<(Texture, int), Texture> thumbnails = new();
    const int ThumbnailSize = 384;

    static Texture Thumbnail(Texture source, int maxSize = ThumbnailSize)
    {
        if (!source) return source;
        if (thumbnails.TryGetValue((source, maxSize), out var cached) && cached) return cached;
        int w = source.width, h = source.height;
        float scale = Mathf.Min(1f, (float)maxSize / Mathf.Max(w, h));
        int tw = Mathf.Max(1, Mathf.RoundToInt(w * scale)), th = Mathf.Max(1, Mathf.RoundToInt(h * scale));

        Texture current = source;
        RenderTexture step = null;
        int cw = w, ch = h;
        do
        {
            cw = Mathf.Max(tw, cw / 2);
            ch = Mathf.Max(th, ch / 2);
            var next = RenderTexture.GetTemporary(cw, ch, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            next.filterMode = FilterMode.Bilinear;
            Graphics.Blit(current, next);
            if (step != null) RenderTexture.ReleaseTemporary(step);
            step = next;
            current = next;
        } while (cw > tw || ch > th);

        var previous = RenderTexture.active;
        var result = new Texture2D(tw, th, TextureFormat.RGBA32, true) { name = source.name };
        try
        {
            RenderTexture.active = step;
            result.ReadPixels(new Rect(0, 0, tw, th), 0, 0);
            result.Apply(true, true);
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(step);
        }
        result.filterMode = FilterMode.Trilinear;
        result.anisoLevel = 4;
        result.wrapMode = TextureWrapMode.Clamp;
        thumbnails[(source, maxSize)] = result;
        return result;
    }

    static void SetNotebookPhoto(RawImage image, Texture texture)
    {
        bool phone = texture.name is "NotebookBenchPhone" or "NotebookSofaPhone";
        if (phone)
        {
            // 휴대폰 사진은 파일 자체에 부드러운 둥근 모서리(투명)가 들어 있어 마스크 없이 그대로 쓴다.
            // 마스크는 가장자리를 계단처럼 깨지게 만들어서 쓰지 않는다. 조금 작게 그려 더 또렷하게.
            image.rectTransform.localScale = Vector3.one * .9f;
        }
        image.texture = texture;
    }

    void ShowPhotoSpread(Texture left, Texture right)
    {
        var spreadRow = DeductionSubmissionUI.Rect("Photo spread", rows, 0, 0, 1, 1);
        spreadRow.gameObject.AddComponent<LayoutElement>().preferredHeight = scroll.viewport.rect.height - 28f;
        PlacePhoto(spreadRow, left, .03f, .47f);
        PlacePhoto(spreadRow, right, .53f, .97f);
    }

    static void PlacePhoto(RectTransform parent, Texture texture, float x0, float x1)
    {
        var area = DeductionSubmissionUI.Rect("Page photo", parent, x0, .06f, x1, .94f);
        var image = DeductionSubmissionUI.Rect("Image", area, 0, 0, 1, 1);
        var graphic = image.gameObject.AddComponent<RawImage>();
        SetNotebookPhoto(graphic, Thumbnail(texture, 1024));
        graphic.raycastTarget = false;
        var aspect = image.gameObject.AddComponent<AspectRatioFitter>();
        aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        aspect.aspectRatio = (float)texture.width / texture.height;
    }

    void ShowTestimonySpread(Evidence evidence)
    {
        var spreadRow = DeductionSubmissionUI.Rect("Testimony spread", rows, 0, 0, 1, 1);
        spreadRow.gameObject.AddComponent<LayoutElement>().preferredHeight = scroll.viewport.rect.height - 28f;

        Texture photo = null;
        if (evidence.images != null)
            foreach (var texture in evidence.images)
                if (texture) { photo = texture; break; }
        if (photo)
        {
            var area = DeductionSubmissionUI.Rect("Left page photo", spreadRow, .06f, .08f, .44f, .92f);
            var image = DeductionSubmissionUI.Rect("Image", area, 0, 0, 1, 1);
            var graphic = image.gameObject.AddComponent<RawImage>();
            SetNotebookPhoto(graphic, Thumbnail(photo, 1024));
            graphic.raycastTarget = false;
            var aspect = image.gameObject.AddComponent<AspectRatioFitter>();
            aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            aspect.aspectRatio = (float)photo.width / photo.height;
        }

        if (!string.IsNullOrEmpty(evidence.details))
        {
            var line = AddLabel(DeductionSubmissionUI.Rect("Right page line", spreadRow, .55f, .08f, .95f, .92f),
                "“" + evidence.details.Trim() + "”", 21);
            line.alignment = TextAnchor.MiddleCenter;
            line.lineSpacing = 1.25f;
            line.resizeTextForBestFit = true;
            line.resizeTextMinSize = 14;
            line.resizeTextMaxSize = 21;
        }
    }

    // 02 데스크탑: 왼쪽 페이지에 데스크탑 사진, 오른쪽 페이지에 확인한 화면 (못 본 건 ?? 칸)
    static readonly Dictionary<string, (string Id, string Title)[]> RadioDesktopNotes = new()
    {
        ["라디오룸 데스크탑"] = new[]
        {
            ("radio-pc:모니터 1", "문자관리시스템 v2.3"),
            ("rfid-log:1", "이동식 디스크(F:)의 출입 통제 기록")
        },
        ["공용 데스크탑"] = new[]
        {
            ("radio-note:shared-messages", "문자 관리 시스템"),
            ("radio-note:shared-broadcast", "방송 녹음 기록"),
            ("rfid-log:0", "이동식 디스크(E:)의 출입 통제 기록")
        }
    };

    internal static void RecordRadioNote(string id) => Record("radio-note:" + id, "확인한 화면");

    void ShowDesktopSpread(Evidence evidence, (string Id, string Title)[] notes)
    {
        var spreadRow = DeductionSubmissionUI.Rect("Desktop spread", rows, 0, 0, 1, 1);
        spreadRow.gameObject.AddComponent<LayoutElement>().preferredHeight = scroll.viewport.rect.height - 28f;
        if (evidence.cardImage)
        {
            // 조금 작게: 왼쪽 페이지 가운데
            var area = notes == null
                ? DeductionSubmissionUI.Rect("Phone photo", spreadRow, .16f, .2f, .34f, .8f)
                : DeductionSubmissionUI.Rect("Desktop photo", spreadRow, .12f, .22f, .38f, .78f);
            var graphic = DeductionSubmissionUI.Rect("Image", area, 0, 0, 1, 1).gameObject.AddComponent<RawImage>();
            SetNotebookPhoto(graphic, Thumbnail(evidence.cardImage, 512));
            graphic.raycastTarget = false;
            var aspect = graphic.gameObject.AddComponent<AspectRatioFitter>();
            aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            aspect.aspectRatio = (float)evidence.cardImage.width / evidence.cardImage.height;
        }
        var font = Resources.Load<Font>("Fonts/April16Promise");
        if (notes == null)
        {
            // 휴대폰: 오른쪽 페이지에 안내 한 줄
            var line = AddLabel(DeductionSubmissionUI.Rect("Phone note", spreadRow, .55f, .3f, .95f, .7f),
                evidence.title switch
                {
                    "서랍 속 휴대폰" => "왜 서랍 안에 넣어 두었을까.\n누가 쓰던 휴대폰인지 확인해 보자.",
                    "테이블 위 휴대폰" => "누군가 급히 두고 간 걸까.\n최근 문자부터 살펴보자.",
                    "바닥 위 휴대폰" => "바닥에 떨어져 있던 휴대폰이다.\n문자 기록을 확인해 보자.",
                    _ => "내용 확인은 사건 현장에서 직접 해야 할 것 같다."
                }, 20);
            line.font = font ? font : line.font;
            line.alignment = TextAnchor.MiddleCenter;
            line.lineSpacing = 1.3f;
            return;
        }
        cases.TryGetValue(gameObject.scene.path, out var entries);
        for (int i = 0; i < notes.Length; i++)
        {
            bool unlocked = entries?.ContainsKey(notes[i].Id) == true;
            float top = .90f - i * .17f;
            var box = DeductionSubmissionUI.FramedBox("Desktop note", spreadRow, .55f, top - .13f, .95f, top,
                new Color32(250, 237, 207, 255), new Color32(174, 144, 104, 255));
            var label = AddLabel(box, unlocked ? notes[i].Title : "??", unlocked ? 19 : 17);
            label.font = font ? font : label.font;
            label.alignment = TextAnchor.MiddleCenter;
            if (unlocked) label.fontStyle = FontStyle.Bold;
        }
    }

    Image detailBackground;
    static readonly Color DetailBackground = new Color(1f, 1f, 1f, .28f);

    // 02 서류: 왼쪽 페이지에 서류 사진, 오른쪽 페이지에 메모와 '크게 보기' 버튼
    void ShowDocumentSpread(Evidence evidence, Texture page)
    {
        var spreadRow = DeductionSubmissionUI.Rect("Document spread", rows, 0, 0, 1, 1);
        spreadRow.gameObject.AddComponent<LayoutElement>().preferredHeight = scroll.viewport.rect.height - 28f;
        PlacePhoto(spreadRow, page, .04f, .46f);
        var font = Resources.Load<Font>("Fonts/April16Promise");
        var memo = MemoBox(spreadRow, .58f, .48f, .92f, .74f);
        var line = AddLabel(memo, "현장에서 확인한 서류다.\n자세한 내용은 크게 펼쳐 보자.", 19);
        line.font = font ? font : line.font;
        line.alignment = TextAnchor.MiddleCenter;
        line.lineSpacing = 1.2f;
        var open = DeductionSubmissionUI.FramedBox("Open document", spreadRow, .63f, .28f, .87f, .4f,
            new Color32(221, 192, 153, 255), new Color32(174, 144, 104, 255));
        var button = open.gameObject.AddComponent<Button>();
        DeductionSubmissionUI.StyleControl(button, open.GetComponent<Image>());
        AddLabel(open, "크게 보기", 19).alignment = TextAnchor.MiddleCenter;
        var reopen = evidence.reopen;
        button.onClick.AddListener(() => { Close(); reopen(); });
    }

    static RectTransform MemoBox(RectTransform parent, float x0, float y0, float x1, float y1)
    {
        var memo = DeductionSubmissionUI.FramedBox("Memo", parent, x0, y0, x1, y1,
            new Color32(250, 240, 214, 255), new Color32(196, 168, 126, 255));
        var inner = DeductionSubmissionUI.Rect("Memo text", memo, 0, 0, 1, 1);
        inner.offsetMin = new Vector2(14, 10);
        inner.offsetMax = new Vector2(-14, -10);
        return inner;
    }

    void ShowEvidence(Evidence evidence)
    {
        bool radio = gameObject.scene.path == FirstPersonDetective.RadioScenePath;
        Texture documentPage = null;
        if (radio && evidence.images != null)
            foreach (var texture in evidence.images)
                if (texture) { documentPage = texture; break; }
        if (evidence.reopen != null && !documentPage)
        {
            Close();
            evidence.reopen();
            return;
        }
        ClearRows();
        ShowDetailPage();
        heading.gameObject.SetActive(true);
        heading.text = evidence.title;
        back.SetActive(true);
        if (radio && evidence.reopen != null)
        {
            ShowDocumentSpread(evidence, documentPage);
            ResetScroll();
            return;
        }
        if (radio &&
            (RadioDesktopNotes.TryGetValue(evidence.title, out var desktopNotes) || evidence.title.EndsWith("휴대폰")))
        {
            ShowDesktopSpread(evidence, desktopNotes);
            ResetScroll();
            return;
        }
        bool device = evidence.title == "노트북" || evidence.title == "한도현의 핸드폰";
        bool testimony = evidence.testimony;   // 용의자 증언: 사진은 작게, 말은 사진 아래 가운데
        if (!device && !testimony && !string.IsNullOrEmpty(evidence.details))
            AddLabel(rows, evidence.details, 19).alignment = TextAnchor.UpperLeft;
        if (testimony)
        {
            // 용의자 증언: 왼쪽 페이지에 사진, 오른쪽 페이지에 대사
            ShowTestimonySpread(evidence);
            ResetScroll();
            return;
        }
        if (!device && evidence.images != null && evidence.images.Length >= 2 && evidence.images[0] && evidence.images[1])
        {
            // 사진이 두 장인 증거(CCTV 등): 왼쪽 페이지, 오른쪽 페이지에 한 장씩
            ShowPhotoSpread(evidence.images[0], evidence.images[1]);
            ResetScroll();
            return;
        }
        if (evidence.images != null)
            foreach (var texture in evidence.images)
            {
                if (!texture) continue;
                var frame = DeductionSubmissionUI.Rect("Evidence image", rows, 0, 0, 1, 1);
                float availableWidth = scroll.viewport.rect.width - 32f;
                float height = Mathf.Min(scroll.viewport.rect.height * (device ? .55f : testimony ? .58f : .85f), availableWidth * texture.height / texture.width);
                frame.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
                var image = DeductionSubmissionUI.Rect("Image", frame, 0, 0, 1, 1);
                var graphic = image.gameObject.AddComponent<RawImage>();
                SetNotebookPhoto(graphic, texture);
                graphic.raycastTarget = false;
                var aspect = image.gameObject.AddComponent<AspectRatioFitter>();
                aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                aspect.aspectRatio = (float)texture.width / texture.height;
            }
        if (testimony && !string.IsNullOrEmpty(evidence.details))
            AddLabel(rows, "“" + evidence.details.Trim() + "”", 19).alignment = TextAnchor.UpperCenter;
        if (device)
        {
            var name = AddLabel(rows, evidence.title, 22);
            name.alignment = TextAnchor.MiddleCenter;
            name.fontStyle = FontStyle.Bold;
            AddDeviceNotes(evidence.title);
        }
        ResetScroll();
    }

    void ResetScroll()
    {
        LayoutRebuilder.ForceRebuildLayoutImmediate(rows);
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
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        DeductionSubmissionUI.Box("Backdrop", view.transform, 0, 0, 1, 1, new Color(0f, 0f, 0f, .72f));
        var panel = DeductionSubmissionUI.FramedBox("Notebook", view.transform, .05f, .07f, .95f, .93f,
            new Color32(99, 67, 49, 255), new Color32(67, 45, 36, 255));

        DeductionSubmissionUI.FramedBox("Left paper", panel, .018f, .028f, .499f, .972f,
            new Color32(239, 218, 179, 255), new Color32(176, 141, 101, 255));
        var rightPaper = DeductionSubmissionUI.FramedBox("Right paper", panel, .501f, .028f, .982f, .972f,
            new Color32(245, 225, 191, 255), new Color32(176, 141, 101, 255));
        DeductionSubmissionUI.Box("Spine shadow", panel, .493f, .035f, .507f, .965f, new Color32(111, 78, 52, 85));
        var spreadRect = DeductionSubmissionUI.Rect("Open spread", panel, 0, 0, 1, 1);
        spread = spreadRect.gameObject;
        leftScroll = MakePageScroll(spreadRect, "Left evidence", .052f, .16f, .47f, .76f, out leftCards);
        rightScroll = MakePageScroll(spreadRect, "Right evidence", .533f, .16f, .95f, .76f, out rightCards);
        if (gameObject.scene.path == FirstPersonDetective.RadioScenePath)
        {
            leftScroll.enabled = false;
            rightScroll.enabled = false;
        }
        statementScroll = MakePageScroll(spreadRect, "Testimony", .533f, .16f, .95f, .76f, out statements);
        var title = DeductionSubmissionUI.Rect("Testimony title", spreadRect, .535f, .79f, .83f, .96f);
        AddLabel(title, TestimonyTitle, 24).fontStyle = FontStyle.Bold;
        testimonyHeading = title.gameObject;
        nextPage = MakePageTurn(spreadRect, true);
        previousPage = MakePageTurn(spreadRect, false);

        for (int i = 0; i < 2; i++)
        {
            float top = .92f - i * .074f;
            var tab = DeductionSubmissionUI.Box("Yellow bookmark", rightPaper, 1f, top - .047f, 1.105f, top,
                new Color32(226, 172, 49, 255));
            tab.GetComponent<Image>().raycastTarget = false;
            DeductionSubmissionUI.Box("Paper highlight", tab, .05f, .23f, .92f, .94f,
                new Color32(250, 204, 78, 255)).GetComponent<Image>().raycastTarget = false;
            DeductionSubmissionUI.Box("Fold", tab, 0, 0, .15f, 1,
                new Color32(194, 141, 39, 255)).GetComponent<Image>().raycastTarget = false;
        }

        var header = DeductionSubmissionUI.Rect("Header", panel, .055f, .79f, .48f, .96f);
        heading = AddLabel(header, "", 26);
        heading.fontStyle = FontStyle.Bold;
        heading.resizeTextForBestFit = true;
        heading.resizeTextMinSize = 14;
        heading.resizeTextMaxSize = 26;
        counter = AddLabel(DeductionSubmissionUI.Rect("Collected count", panel, .535f, .845f, .80f, .935f), "", 19);
        counter.fontStyle = FontStyle.Bold;
        counter.color = new Color32(140, 92, 52, 255);
        var backRect = DeductionSubmissionUI.Box("Back", panel, .72f, .84f, .825f, .94f, new Color32(221, 192, 153, 255));
        back = backRect.gameObject;
        var backButton = back.AddComponent<Button>();
        DeductionSubmissionUI.StyleControl(backButton, back.GetComponent<Image>());
        AddLabel(backRect, "목록", 19).alignment = TextAnchor.MiddleCenter;
        backButton.onClick.AddListener(ShowList);
        var close = DeductionSubmissionUI.Box("Close", panel, .84f, .84f, .945f, .94f, new Color32(221, 192, 153, 255));
        var button = close.gameObject.AddComponent<Button>();
        DeductionSubmissionUI.StyleControl(button, close.GetComponent<Image>());
        AddLabel(close, "닫기", 19).alignment = TextAnchor.MiddleCenter;
        button.onClick.AddListener(Close);

        var viewport = DeductionSubmissionUI.Box("Evidence list", panel, .06f, .07f, .94f, .78f, new Color(1f, 1f, 1f, .28f));
        detailBackground = viewport.GetComponent<Image>();
        viewport.gameObject.AddComponent<RectMask2D>();
        scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.horizontal = false;
        scroll.scrollSensitivity = 42f;
        viewport.GetComponent<Image>().raycastTarget = true;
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
        label.font = Resources.Load<Font>("Fonts/April16Promise") ?? GameFonts.Korean;
        label.text = title;
        label.fontSize = size;
        label.supportRichText = false;
        label.alignment = TextAnchor.MiddleLeft;
        label.color = OpeningSequence.CasePhotoEntryInk;
        label.raycastTarget = false;
        return label;
    }
}
