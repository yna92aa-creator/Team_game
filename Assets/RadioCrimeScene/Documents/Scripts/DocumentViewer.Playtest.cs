using System;
using UnityEngine;
using UnityEngine.UI;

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

    internal static string[] LoadWritersNotes()
    {
        var board = LoadPlaytestDocuments()?.whiteboard;
        return board == null ? null : WritersNotes(board);
    }

    static string[] WritersNotes(EvidencePage page)
    {
        var lines = page.lines ?? Array.Empty<string>();
        var notes = new string[lines.Length + 2];
        Array.Copy(lines, notes, lines.Length);
        notes[lines.Length] = page.handwritten;
        notes[lines.Length + 1] = string.Join("\n", page.contacts ?? Array.Empty<string>());
        return notes;
    }

    static PlaytestDocuments LoadPlaytestDocuments()
    {
        var asset = Resources.Load<TextAsset>("DocumentData/PlaytestEvidence");
        return asset == null ? null : JsonUtility.FromJson<PlaytestDocuments>(asset.text);
    }

    bool TryBuildPlaytestDocument(string docId)
    {
        if (docId == StudioScrapbook)
        {
            var spread = Resources.Load<Texture2D>("DocumentData/StudioScrapbook");
            var pages = LoadPlaytestDocuments()?.scrapbook;
            if (spread != null)
            {
                BuildScrapbookSpread(spread, pages);
                return true;
            }
            if (pages == null || pages.Length == 0) return false;
            BuildScrapbook(pages, 0, null);
            return true;
        }

        switch (docId)
        {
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
            case StudioListenerReport: BuildPlaytestPage(documents.report, docId); break;
            case StudioArchive0520: BuildPlaytestPage(documents.archive, docId); break;
            case WritersWhiteboard: BuildWritersWhiteboard(documents.whiteboard); break;
            case WritersBinders: BuildPlaytestPage(documents.binders, docId); break;
        }
        return true;
    }

    void BuildScrapbookSpread(Texture2D spread, EvidencePage[] pages)
    {
        Begin(spread.width, Color.clear, font, 0);
        var page = NewRect("ScrapbookSpread", paperRt);
        Place(page, 0, 0, spread.width, spread.height);
        var image = page.gameObject.AddComponent<RawImage>();
        image.texture = spread;
        image.raycastTarget = false;
        y = spread.height;
        if (pages != null && pages.Length > 0)
        {
            PageArrow(width - 90, y, "›", () => BuildScrapbook(pages, 0, spread));
            y += 90;
        }
        End();
    }

    void BuildScrapbook(EvidencePage[] pages, int index, Texture2D spread)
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
        PageArrow(pad, y, "‹", () =>
        {
            if (index == 0 && spread != null) BuildScrapbookSpread(spread, pages);
            else BuildScrapbook(pages, (index + count - 1) % count, spread);
        });
        PageArrow(width - pad - 90, y, "›", () =>
        {
            if (index == count - 1 && spread != null) BuildScrapbookSpread(spread, pages);
            else BuildScrapbook(pages, (index + 1) % count, spread);
        });
        int coverPages = spread == null ? 0 : 1;
        MakeText(paperRt, $"{index + 1 + coverPages} / {count + coverPages}", width / 2 - 75, y, 150, 90, 30,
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
        Begin(WritersWhiteboardLayout.BoardWidth, new Color32(225, 223, 214, 255), font, 24);
        var messages = WritersNotes(page);
        var layout = WritersWhiteboardLayout.Load();
        if (layout == null || layout.Notes == null || layout.Notes.Length != messages.Length)
        {
            foreach (string message in messages) T(message, 29, gap: 14);
            End();
            return;
        }

        const float boardHeight = WritersWhiteboardLayout.BoardHeight;
        var frame = new Color32(141, 138, 127, 255);
        Bar(0, 0, width, 11, frame);
        Bar(0, 0, 11, boardHeight, frame);
        Bar(width - 11, 0, 11, boardHeight, frame);
        Bar(0, boardHeight - 16, width, 16, frame);

        for (int i = 0; i < messages.Length; i++)
        {
            var settings = layout.Notes[i];
            float x = settings.position.x * width;
            float top = settings.position.y * boardHeight;
            float w = settings.size.x * width, h = settings.size.y * boardHeight;
            var rotation = Quaternion.Euler(0, 0, settings.rotation);
            var shadow = Bar(x + 4, top + 6, w, h, new Color32(58, 51, 39, 53));
            shadow.localRotation = rotation;
            var note = Bar(x, top, w, h, settings.color);
            note.localRotation = rotation;

            if (settings.paper == WritersWhiteboardLayout.Paper.Notebook)
            {
                for (int row = 1; row <= 5; row++)
                {
                    NoteDetail(note, 14, row * h / 6f, w - 27, 1, new Color32(109, 126, 122, 45));
                    NoteDetail(note, 0, row * h / 6f - 3, 6, 6, new Color32(104, 101, 87, 110));
                }
            }
            if (settings.paper == WritersWhiteboardLayout.Paper.StickyNote)
                NoteDetail(note, 0, 0, w, h * .12f, new Color32(112, 92, 55, 22));

            if (settings.fastener == WritersWhiteboardLayout.Fastener.Tape)
            {
                var tape = NoteDetail(note, w * .31f, -h * .062f, w * .35f, h * .15f, new Color32(192, 176, 145, 210));
                tape.localRotation = Quaternion.Euler(0, 0, i % 2 == 0 ? 8 : -9);
            }
            else
            {
                var pin = NoteDetail(note, w * .5f - 5, h * .075f - 5, 12, 12, new Color32(105, 109, 101, 255));
                pin.GetComponent<UnityEngine.UI.Image>().sprite = ring;
                var shine = NoteDetail(note, w * .5f - 3, h * .075f - 4, 4, 4, new Color32(231, 226, 208, 255));
                shine.GetComponent<UnityEngine.UI.Image>().sprite = ring;
            }

            var writing = MakeText(note, messages[i], w * .095f, h * .185f, w * .81f, h * .69f, 30,
                new Color32(52, 46, 39, 255), TextAnchor.MiddleLeft, false, false, WritersWhiteboardLayout.Handwriting);
            writing.resizeTextForBestFit = true;
            writing.resizeTextMinSize = 16;
            writing.resizeTextMaxSize = 30;
            writing.verticalOverflow = UnityEngine.VerticalWrapMode.Truncate;
        }
        y = boardHeight - pad;
        End();
    }

    RectTransform NoteDetail(RectTransform note, float x, float top, float w, float h, Color color)
    {
        var detail = Bar(x, top, w, h, color);
        detail.SetParent(note, false);
        return detail;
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
