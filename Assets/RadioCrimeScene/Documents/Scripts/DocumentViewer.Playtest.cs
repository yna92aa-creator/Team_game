using System;
using UnityEngine;

public partial class DocumentViewer
{
    public const string StudioScrapbook = "studio_scrapbook";
    public const string StudioListenerReport = "studio_listener_report";
    public const string StudioArchive0520 = "studio_archive_0520";
    public const string WritersWhiteboard = "writers_whiteboard";
    public const string WritersBinders = "writers_binders";

    [Serializable]
    class PlaytestDocuments
    {
        public EvidencePage[] scrapbook;
        public EvidencePage report, archive, whiteboard, binders;
    }

    [Serializable]
    class EvidencePage
    {
        public string title, subtitle, handwritten;
        public string[] lines, columns, contacts;
        public EvidenceRow[] rows;
        public bool photo;
    }

    [Serializable]
    class EvidenceRow
    {
        public string[] cells;
    }

    internal static string[] LoadWritersContacts() => LoadPlaytestDocuments()?.whiteboard?.contacts;

    static PlaytestDocuments LoadPlaytestDocuments()
    {
        var asset = Resources.Load<TextAsset>("DocumentData/PlaytestEvidence");
        return asset == null ? null : JsonUtility.FromJson<PlaytestDocuments>(asset.text);
    }

    bool TryBuildPlaytestDocument(string docId)
    {
        switch (docId)
        {
            case StudioScrapbook:
            case StudioListenerReport:
            case StudioArchive0520:
            case WritersWhiteboard:
            case WritersBinders:
                break;
            default:
                return false;
        }

        var documents = LoadPlaytestDocuments();
        if (documents == null) return false;
        switch (docId)
        {
            case StudioScrapbook: BuildScrapbook(documents.scrapbook, 0); break;
            case StudioListenerReport: BuildPlaytestPage(documents.report, docId); break;
            case StudioArchive0520: BuildPlaytestPage(documents.archive, docId); break;
            case WritersWhiteboard: BuildWritersWhiteboard(documents.whiteboard); break;
            case WritersBinders: BuildPlaytestPage(documents.binders, docId); break;
        }
        return true;
    }

    void BuildScrapbook(EvidencePage[] pages, int index)
    {
        Begin(900, new Color32(244, 240, 229, 255), font, 56);
        var page = pages[index];
        if (page.title != null || page.subtitle != null)
        {
            float top = y - 16;
            DrawEvidencePage(page, StudioScrapbook);
            AddScrapbookSlip(top, y - top);
        }
        else
        {
            DrawEvidencePage(page, StudioScrapbook);
        }
        y = Mathf.Max(y, 460);
        int count = pages.Length;
        PageArrow(pad, y, "‹", () => BuildScrapbook(pages, (index + count - 1) % count));
        PageArrow(width - pad - 90, y, "›", () => BuildScrapbook(pages, (index + 1) % count));
        MakeText(paperRt, $"{index + 1} / {count}", width / 2 - 75, y, 150, 90, 30,
                 Ink, TextAnchor.MiddleCenter, false, false, font);
        y += 90;
        End();
    }

    void BuildPlaytestPage(EvidencePage page, string docId)
    {
        var background = docId == StudioArchive0520 ? new Color32(232, 235, 238, 255) :
                         new Color32(247, 244, 235, 255);
        Begin(900, background, font, 48);
        if (docId == StudioListenerReport)
        {
            Shard(paperRt, 6, 20, 240, 2, new Color32(222, 218, 208, 255), 26f);
            Shard(paperRt, 640, 9, 230, 2, new Color32(226, 222, 213, 255), -12f);
        }
        DrawEvidencePage(page, docId);
        if (page.contacts != null)
            foreach (string contact in page.contacts) T(contact, 28, gap: 8);
        scrollable = docId == WritersBinders;
        End();
    }

    void BuildWritersWhiteboard(EvidencePage page)
    {
        Begin(980, new Color32(249, 250, 247, 255), font, 38);
        var colors = new Color32[]
        {
            new Color32(255, 235, 150, 255),
            new Color32(247, 194, 204, 255),
            new Color32(194, 223, 247, 255),
            new Color32(202, 232, 174, 255)
        };
        float noteWidth = (width - 2 * pad - 30) / 2;
        string[] lines = page.lines ?? Array.Empty<string>();
        for (int i = 0; i < lines.Length; i += 2)
        {
            float leftHeight = AddWhiteboardNote(lines[i], pad, y, noteWidth,
                                                colors[i % colors.Length], 2f);
            float rightHeight = i + 1 < lines.Length
                ? AddWhiteboardNote(lines[i + 1], pad + noteWidth + 30, y + 6, noteWidth,
                                    colors[(i + 1) % colors.Length], -2f) + 6
                : 0;
            y += Mathf.Max(leftHeight, rightHeight) + 24;
        }

        float handwrittenHeight = !string.IsNullOrEmpty(page.handwritten)
            ? AddWhiteboardNote(page.handwritten, pad + 8, y + 8, noteWidth - 8,
                                new Color32(255, 218, 168, 255), -2.5f) + 8
            : 0;
        float contactsHeight = page.contacts != null && page.contacts.Length > 0
            ? AddWhiteboardNote(string.Join("\n", page.contacts), pad + noteWidth + 30, y, noteWidth,
                                new Color32(255, 240, 169, 255), 1.5f)
            : 0;
        y += Mathf.Max(handwrittenHeight, contactsHeight) + 12;

        var frame = new Color32(155, 164, 164, 255);
        float boardHeight = y + pad;
        Bar(0, 0, width, 9, frame);
        Bar(0, 0, 9, boardHeight, frame);
        Bar(width - 9, 0, 9, boardHeight, frame);
        Bar(0, boardHeight - 14, width, 14, frame);
        End();
    }

    float AddWhiteboardNote(string message, float x, float top, float noteWidth, Color32 paper, float tilt)
    {
        var note = Bar(x, top, noteWidth, 0, paper);
        var text = MakeText(note, message, 20, 23, noteWidth - 40, 0, 29,
                            Ink, TextAnchor.UpperLeft, false, false, font);
        float textHeight = Height(text, noteWidth - 40);
        text.rectTransform.sizeDelta = new Vector2(noteWidth - 40, textHeight);
        float noteHeight = Mathf.Max(106, textHeight + 46);
        note.sizeDelta = new Vector2(noteWidth, noteHeight);
        note.localRotation = Quaternion.Euler(0, 0, tilt);

        var shadow = Bar(x + 5, top + 7, noteWidth, noteHeight, new Color32(47, 44, 36, 48));
        shadow.localRotation = note.localRotation;
        shadow.SetSiblingIndex(note.GetSiblingIndex());
        var adhesive = Bar(0, 0, noteWidth, 16, new Color32(130, 100, 35, 24));
        adhesive.SetParent(note, false);
        adhesive.SetAsFirstSibling();
        return noteHeight;
    }

    void DrawEvidencePage(EvidencePage page, string docId)
    {
        if (!string.IsNullOrEmpty(page.title)) T(page.title, 39, gap: 20);
        if (!string.IsNullOrEmpty(page.subtitle)) T(page.subtitle, 30, gap: 24);
        if (page.rows != null)
        {
            float[] columns = docId == WritersBinders ? new[] { 0.25f, 0.38f, 0.37f } : new[] { 0.2f, 0.6f, 0.2f };
            Table(columns, page.columns, Array.ConvertAll(page.rows, row => row.cells), -1, 29, boldHeader: false);
        }
        if (page.lines != null)
        {
            foreach (string line in page.lines)
            {
                float top = y;
                T(line, 32, gap: 18);
                if (docId == StudioScrapbook && page.subtitle == null)
                    AddScrapbookSlip(top - 4, y - top - 8);
            }
        }
        if (page.photo)
        {
            float x = (width - 190) / 2;
            Bar(x, y, 190, 126, new Color32(210, 210, 210, 255));
            MakeText(paperRt, "사진", x, y, 190, 126, 30, Ink, TextAnchor.MiddleCenter, false, false, font);
            y += 144;
        }
        if (!string.IsNullOrEmpty(page.handwritten))
        {
            T(page.handwritten, 32, italic: docId == StudioScrapbook);
        }
    }

    void AddScrapbookSlip(float top, float height)
    {
        Bar(pad - 16, top, width - 2 * pad + 32, height, new Color32(251, 250, 246, 255)).SetAsFirstSibling();
    }
}
