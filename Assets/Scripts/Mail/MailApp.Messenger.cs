using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public partial class MailApp
{
    const string September28 = "9월 28일 토요일";
    const string September29 = "9월 29일 일요일";
    const string BankContact = "새온은행";

    static readonly (string name, (string text, string date)[] incoming, string reply)[] Conversations =
    {
        ("김주현 조교", new[] { ("말씀하셨던 부분은 정리해서 모레까지 메일로 보내드리면 될까요?", September29) }, "네, 그렇게 하세요."),
        ("학과 사무실", new[] { ("오늘 업무시간이 끝나서 문의하신 내용은 확인 후 내일 오전에 답변드리겠습니다.", September29) }, "알겠습니다."),
        ("윤서하 학생", new[] { ("교수님 계속 답장이 없으시네요", September28), ("정말 너무하신거 아닌가요?", null), ("전화 주세요.", September29) }, null),
        ("별빛 출판사", new[] { ("안녕하세요. 메일 확인 부탁드립니다~", September28) }, null),
        (BankContact, new[]
        {
            ("한지석 고객님, 한도현님의 대출금 3,500,000원을 대신 납부하셨습니다. 해당 대출은 정상적으로 해지되었습니다.", "2026년 6월 30일"),
            ("한지석 고객님, 한도현님의 대출금 8,000,000원을 대신 납부하셨습니다. 해당 대출은 정상적으로 해지되었습니다.", "2026년 8월 10일")
        }, null)
    };

    RectTransform messengerWindow, messengerOffline, messengerChat;
    Text messengerStatus, messengerTitle, historyError;
    Image messengerStatusDot;
    Button[] conversationButtons;
    Text[] conversationLabels;
    RectTransform[] conversationPanes;
    int selectedConversation;
    Coroutine historyErrorRoutine;

    void BuildMessenger()
    {
        const float width = 770f, height = 595f;
        messengerWindow = Rect(window, "Messenger", 730f, 150f, width, height);
        messengerWindow.gameObject.AddComponent<Image>().color = WindowBg;
        Outline(messengerWindow.gameObject, Border, 2f);

        const float titleHeight = 37f;
        var bar = Rect(messengerWindow, "TitleBar", 3f, 3f, width - 6f, titleHeight);
        var gradient = bar.gameObject.AddComponent<Image>();
        gradient.sprite = MailIcons.Gradient(TitleLeft, TitleRight);
        var drag = bar.gameObject.AddComponent<EventTrigger>();
        AddTrigger(drag, EventTriggerType.Drag, eventData => DragMessenger((PointerEventData)eventData));
        Icon(bar, MailIcons.ChatIconAt(32), 23f, titleHeight * 0.5f, 24f).color = Color.white;
        Label(bar, "Title", "메신저 v1.0", 21, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold, 42f, 0f, 500f, titleHeight);
        var close = CaptionButton(bar, width - 44f, 5f, 32f, 27f, () => SetMessengerOpen(false));
        // 메인 창 닫기 버튼과 같은 방식(막대 두 개)으로 직접 그려서 또렷하게
        Bar(close, 15f, 12.5f, 19f, 3f, 45f);
        Bar(close, 15f, 12.5f, 19f, 3f, -45f);

        MessengerTool("MessengerChats", MailIcons.ChatIconAt(32), 13f, () => SelectConversation(selectedConversation));
        MessengerTool("MessengerContacts", MailIcons.Contacts, 66f, null);
        MessengerTool("MessengerNotes", MailIcons.LetterPaper, 119f, null);
        MessengerTool("MessengerSettings", MailIcons.SettingsGear, 172f, null);
        var network = MakeButton(messengerWindow, "", width - 181f, 48f, 168f, 35f, ToggleWifiPopup, 18);
        network.gameObject.name = "MessengerNetwork";
        messengerStatusDot = Icon(network.transform, MailIcons.FilledCircle, 17f, 17.5f, 12f);
        messengerStatus = Label(network.transform, "NetworkStatus", "", 18, TextDark, TextAnchor.MiddleLeft, FontStyle.Normal, 31f, 0f, 134f, 35f);

        const float panelY = 91f, panelH = height - panelY - 11f, sideWidth = 194f, detailX = 213f, detailWidth = width - detailX - 11f;
        var side = Rect(messengerWindow, "Conversations", 11f, panelY, sideWidth, panelH);
        side.gameObject.AddComponent<Image>().color = SideBg;
        Outline(side.gameObject, Border, 1f);
        Label(side, "Title", "대화 목록", 21, TextDark, TextAnchor.MiddleLeft, FontStyle.Bold, 12f, 0f, sideWidth - 24f, 41f);
        Line(side, 0f, 40f, sideWidth, 1f, Border);

        conversationButtons = new Button[Conversations.Length];
        conversationLabels = new Text[Conversations.Length];
        conversationPanes = new RectTransform[Conversations.Length];
        for (int i = 0; i < Conversations.Length; i++)
        {
            int index = i;
            var button = MakeButton(side, "", 2f, 42f + i * 49f, sideWidth - 4f, 48f, () => SelectConversation(index), 18);
            button.gameObject.name = "Conversation" + i;
            button.transition = Selectable.Transition.None;
            conversationButtons[i] = button;
            Icon(button.transform, MailIcons.Contacts, 20f, 24f, 23f).color = TextGray;
            conversationLabels[i] = Label(button.transform, "Name", Conversations[i].name, 20, TextDark, TextAnchor.MiddleLeft, FontStyle.Bold, 38f, 0f, sideWidth - 44f, 48f);
        }

        messengerOffline = Rect(messengerWindow, "MessengerOffline", detailX, panelY, detailWidth, panelH);
        messengerOffline.gameObject.AddComponent<Image>().color = new Color32(242, 242, 242, 255);
        Outline(messengerOffline.gameObject, Border, 1f);
        const float errorScale = 0.68f;
        var errorLayout = Rect(messengerOffline, "ErrorLayout", 0f, -30f, detailWidth / errorScale, panelH / errorScale);
        errorLayout.localScale = Vector3.one * errorScale;
        BuildConnectionError(errorLayout, detailWidth / errorScale, () => { RefreshMessenger(); if (!WifiConnected) SetWifiPopup(true); });

        messengerChat = Rect(messengerWindow, "MessengerChat", detailX, panelY, detailWidth, panelH);
        messengerChat.gameObject.AddComponent<Image>().color = new Color32(247, 246, 243, 255);
        Outline(messengerChat.gameObject, Border, 1f);
        var header = Rect(messengerChat, "ChatHeader", 1f, 1f, detailWidth - 2f, 41f);
        header.gameObject.AddComponent<Image>().color = HeaderBg;
        messengerTitle = Label(header, "Contact", "", 22, TextDark, TextAnchor.MiddleLeft, FontStyle.Bold, 13f, 0f, detailWidth - 26f, 41f);
        var history = MakeButton(messengerChat, "이전 대화 불러오기", (detailWidth - 214f) * 0.5f, 53f, 214f, 34f,
            ShowHistoryError, 17);
        history.gameObject.name = "LoadPreviousMessages";
        historyError = Label(messengerChat, "HistoryError", "이전 대화 목록을 불러올 수 없습니다.", 18, TextGray, TextAnchor.MiddleCenter, FontStyle.Normal, 12f, 89f, detailWidth - 24f, 28f);

        for (int i = 0; i < Conversations.Length; i++)
        {
            var conversation = Conversations[i];
            var pane = Rect(messengerChat, "Chat" + i, 0f, 121f, detailWidth, panelH - 172f);
            conversationPanes[i] = pane;
            bool isBank = conversation.name == BankContact;
            RectTransform messages = pane;
            if (isBank)
                ScrollArea(pane, 0f, 0f, detailWidth, pane.rect.height, out messages, autoHide: true);
            float y = 12f;
            foreach (var message in conversation.incoming)
            {
                if (message.date != null)
                {
                    BuildChatDate(messages, detailWidth, y, message.date);
                    y += 32f;
                }
                y += isBank
                    ? BuildBankNotice(messages, detailWidth, y, message.text)
                    : BuildChatBubble(messages, detailWidth, y, message.text, false);
            }
            if (isBank)
                messages.sizeDelta = new Vector2(0f, y);
            if (conversation.reply != null)
                BuildChatBubble(pane, detailWidth, y, conversation.reply, true);
        }

        var composer = Rect(messengerChat, "ReadOnlyComposer", 1f, panelH - 49f, detailWidth - 2f, 48f);
        composer.gameObject.AddComponent<Image>().color = HeaderBg;
        var input = Rect(composer, "Input", 10f, 7f, detailWidth - 104f, 34f);
        input.gameObject.AddComponent<Image>().color = Color.white;
        Outline(input.gameObject, Border, 1f);
        Label(input, "Placeholder", "메시지 입력", 18, TextGray, TextAnchor.MiddleLeft, FontStyle.Normal, 10f, 0f, detailWidth - 124f, 34f);
        MakeButton(composer, "전송", detailWidth - 86f, 7f, 74f, 34f, () => { }, 17).interactable = false;
        messengerWindow.gameObject.SetActive(false);
    }

    void DragMessenger(PointerEventData pointer)
    {
        if (pointer.button != PointerEventData.InputButton.Left) return;
        var camera = pointer.pressEventCamera;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(window, pointer.position, camera, out var current) ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(window, pointer.position - pointer.delta, camera, out var previous))
            return;

        var position = messengerWindow.anchoredPosition + current - previous;
        position.x = Mathf.Clamp(position.x, 0f, window.rect.width - messengerWindow.rect.width);
        position.y = Mathf.Clamp(position.y, messengerWindow.rect.height - window.rect.height, 0f);
        messengerWindow.anchoredPosition = position;
    }

    void MessengerTool(string name, Sprite icon, float x, UnityEngine.Events.UnityAction action)
    {
        var button = MakeButton(messengerWindow, "", x, 48f, 48f, 35f, action ?? (() => { }), 17);
        button.gameObject.name = name;
        var colors = button.colors;
        colors.disabledColor = new Color(0.91f, 0.91f, 0.91f, 1f);
        button.colors = colors;
        button.interactable = action != null;
        var glyph = Icon(button.transform, icon, 24f, 17.5f, 25f);
        if (!button.interactable) glyph.color = new Color32(123, 121, 116, 255);
    }

    void BuildChatDate(RectTransform pane, float paneWidth, float y, string date)
    {
        const float padding = 16f;
        float labelWidth = date.StartsWith("2026년") ? 180f : 154f;
        float lineWidth = (paneWidth - labelWidth) * 0.5f - padding;
        Line(pane, padding, y + 12f, lineWidth, 1f, LineGray);
        Line(pane, paneWidth - padding - lineWidth, y + 12f, lineWidth, 1f, LineGray);
        Label(pane, "DateSeparator", date, 18, TextGray, TextAnchor.MiddleCenter, FontStyle.Normal,
            (paneWidth - labelWidth) * 0.5f, y, labelWidth, 25f);
    }

    readonly List<RectTransform> noticeInteriors = new List<RectTransform>();

    void FitNoticeBorder(RectTransform interior)
    {
        float b = 1f / Mathf.Max(0.05f, UiScale);   // 화면 픽셀 정확히 1칸
        interior.offsetMin = new Vector2(b, b);
        interior.offsetMax = new Vector2(-b, -b);
    }

    void FitAllNoticeBorders()
    {
        noticeInteriors.RemoveAll(x => x == null);
        foreach (var i in noticeInteriors) FitNoticeBorder(i);
    }

    float BuildBankNotice(RectTransform pane, float paneWidth, float y, string message)
    {
        const float inset = 18f, bandHeight = 29f;
        float width = paneWidth - 64f;
        float textWidth = width - 2f * inset;
        var card = Rect(pane, "BankNotice", 24f, y, width, 110f);
        var border = card.gameObject.AddComponent<Image>();
        border.sprite = MailIcons.BubbleBody;
        border.type = Image.Type.Sliced;
        border.color = new Color32(111, 124, 142, 255);

        var interior = Rect(card, "NoticeInterior", 1f, 1f, width - 2f, 108f);
        var fill = interior.gameObject.AddComponent<Image>();
        fill.sprite = MailIcons.BubbleBody;
        fill.type = Image.Type.Sliced;
        fill.color = Color.white;
        // 카드 안쪽 전체를 파란색(카드와 똑같은 둥근 모양)으로 칠하고, 띠 아래부터는 흰색으로 덮음
        // → 파란 띠의 위쪽 모서리가 카드 모서리와 완전히 같은 모양이 됨
        fill.color = new Color32(191, 207, 226, 255);
        var whiteBody = Rect(interior, "NoticeWhite", 0f, bandHeight, width - 2f, 80f);
        whiteBody.anchorMin = new Vector2(0f, 0f); whiteBody.anchorMax = new Vector2(1f, 1f);
        whiteBody.offsetMin = Vector2.zero; whiteBody.offsetMax = new Vector2(0f, -bandHeight);
        var wb = whiteBody.gameObject.AddComponent<Image>();
        wb.sprite = MailIcons.BubbleBody; wb.type = Image.Type.Sliced; wb.color = Color.white;
        var whiteTop = Rect(interior, "NoticeWhiteTop", 0f, bandHeight, width - 2f, 12f);
        whiteTop.gameObject.AddComponent<Image>().color = Color.white;
        var band = Rect(interior, "NoticeBand", 0f, 0f, width - 2f, bandHeight);
        Label(band, "NoticeLabel", "알림 도착", 19, Navy, TextAnchor.MiddleLeft,
            FontStyle.Bold, inset - 1f, 0f, textWidth, bandHeight);
        Label(interior, "NoticeTitle", "대출금 상환 안내", 20, TextDark, TextAnchor.MiddleLeft,
            FontStyle.Bold, inset - 1f, 34f, textWidth, 24f);
        var body = Label(interior, "NoticeBody", message, 18, TextDark, TextAnchor.UpperLeft,
            FontStyle.Normal, inset - 1f, 62f, textWidth, 84f);
        float bodyHeight = Mathf.Ceil(body.preferredHeight) + 4f;
        body.rectTransform.sizeDelta = new Vector2(textWidth, bodyHeight);
        float height = 62f + bodyHeight + 10f;
        card.sizeDelta = new Vector2(width, height);
        interior.sizeDelta = new Vector2(width - 2f, height - 2f);
        // 안쪽을 카드에 꽉 차게 늘리고, 테두리 두께는 '화면 픽셀 1칸'으로 (스크롤해도 선이 안 사라짐)
        interior.anchorMin = Vector2.zero; interior.anchorMax = Vector2.one;
        noticeInteriors.Add(interior);
        FitNoticeBorder(interior);
        return height + 12f;
    }

    float BuildChatBubble(RectTransform pane, float paneWidth, float y, string message, bool outgoing)
    {
        float maxWidth = paneWidth * 0.77f;
        Color fill = outgoing ? new Color32(246, 234, 199, 255) : new Color32(211, 225, 246, 255);
        const float tailSize = 20f;
        var bubble = Rect(pane, outgoing ? "Sent" : "Received", 25f, y, maxWidth, 42f);
        var body = bubble.gameObject.AddComponent<Image>();
        body.sprite = MailIcons.BubbleBody;
        body.type = Image.Type.Sliced;
        body.color = fill;
        var text = Label(bubble, "Message", message, 21, TextDark, TextAnchor.MiddleLeft, FontStyle.Normal, 12f, 0f, maxWidth - 24f, 42f);
        float width = Mathf.Clamp(Mathf.Ceil(text.preferredWidth) + 27f, 64f, maxWidth);
        float x = outgoing ? paneWidth - width - 25f : 25f;
        bubble.anchoredPosition = new Vector2(x, -y);
        text.rectTransform.sizeDelta = new Vector2(width - 24f, 42f);
        var tail = Icon(pane, MailIcons.BubbleTail, outgoing ? x + width + 3f : x - 3f, y + 18f, tailSize);
        tail.rectTransform.SetSiblingIndex(bubble.GetSiblingIndex());
        tail.color = fill;
        if (outgoing)
        {
            var tailRect = tail.rectTransform;
            tailRect.pivot = new Vector2(0.5f, 0.5f);
            tailRect.anchoredPosition += new Vector2(tailSize * 0.5f, -tailSize * 0.5f);
            tailRect.localScale = new Vector3(-1f, 1f, 1f);
        }
        float height = Mathf.Max(42f, text.preferredHeight + 17f);
        bubble.sizeDelta = new Vector2(width, height);
        text.rectTransform.sizeDelta = new Vector2(width - 24f, height);
        return height + 12f;
    }

    void SetMessengerOpen(bool open)
    {
        if (!open) ClearHistoryError();
        messengerWindow.gameObject.SetActive(open);
        if (!open) return;
        SetWifiPopup(false);
        SelectConversation(0);
    }

    void SelectConversation(int index)
    {
        selectedConversation = index;
        if (WifiConnected && messengerWindow && messengerWindow.gameObject.activeInHierarchy)
        {
            string contact = Conversations[index].name;
            if (contact == "윤서하 학생") DetectiveNotebook.DiscoverDeviceNote("laptop", 2);
            if (contact == BankContact) DetectiveNotebook.DiscoverDeviceNote("laptop", 3);
        }
        ClearHistoryError();
        RefreshMessenger();
    }

    void RefreshMessenger()
    {
        if (messengerWindow == null || !messengerWindow.gameObject.activeSelf) return;
        bool connected = WifiConnected;
        messengerOffline.gameObject.SetActive(!connected);
        messengerChat.gameObject.SetActive(connected);
        if (!connected) ClearHistoryError();
        messengerStatus.text = connected ? "연결됨" : "연결되지 않음";
        messengerStatusDot.color = connected ? new Color32(74, 154, 64, 255) : Color.gray;
        messengerTitle.text = Conversations[selectedConversation].name;
        for (int i = 0; i < Conversations.Length; i++)
        {
            bool selected = connected && i == selectedConversation;
            conversationButtons[i].interactable = connected;
            conversationButtons[i].targetGraphic.color = selected ? new Color32(190, 207, 230, 255) : FaceBg;
            conversationLabels[i].color = connected ? TextDark : TextGray;
            SyncTextShadow(conversationLabels[i]);
            conversationPanes[i].gameObject.SetActive(selected);
        }
    }

    void ShowHistoryError()
    {
        ClearHistoryError();
        historyError.gameObject.SetActive(true);
        historyErrorRoutine = StartCoroutine(HideHistoryError());
    }

    IEnumerator HideHistoryError()
    {
        yield return new WaitForSecondsRealtime(3f);
        historyError.gameObject.SetActive(false);
        historyErrorRoutine = null;
    }

    void ClearHistoryError()
    {
        if (historyErrorRoutine != null)
        {
            StopCoroutine(historyErrorRoutine);
            historyErrorRoutine = null;
        }
        historyError.gameObject.SetActive(false);
    }
}
