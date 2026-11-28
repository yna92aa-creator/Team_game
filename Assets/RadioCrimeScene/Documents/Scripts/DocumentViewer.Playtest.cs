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
        public string[] lines, columns;
        public EvidenceRow[] rows;
        public bool photo;
    }

    [Serializable]
    class EvidenceRow
    {
        public string[] cells;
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

        var asset = Resources.Load<TextAsset>("DocumentData/PlaytestEvidence");
        if (asset == null) return false;
        var documents = JsonUtility.FromJson<PlaytestDocuments>(asset.text);
        switch (docId)
        {
            case StudioScrapbook: BuildScrapbook(documents.scrapbook, 0); break;
            case StudioListenerReport: BuildPlaytestPage(documents.report, docId); break;
            case StudioArchive0520: BuildPlaytestPage(documents.archive, docId); break;
            case WritersWhiteboard: BuildPlaytestPage(documents.whiteboard, docId); break;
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
                         docId == WritersWhiteboard ? new Color32(250, 250, 248, 255) :
                         new Color32(247, 244, 235, 255);
        Begin(900, background, font, 48);
        if (docId == StudioListenerReport)
        {
            Shard(paperRt, 6, 20, 240, 2, new Color32(222, 218, 208, 255), 26f);
            Shard(paperRt, 640, 9, 230, 2, new Color32(226, 222, 213, 255), -12f);
        }
        DrawEvidencePage(page, docId);
        scrollable = docId == WritersBinders;
        End();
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
            Color color = docId == WritersWhiteboard ? new Color32(160, 160, 160, 255) : Ink;
            T(page.handwritten, 32, color: color, italic: docId == StudioScrapbook);
        }
    }

    void AddScrapbookSlip(float top, float height)
    {
        Bar(pad - 16, top, width - 2 * pad + 32, height, new Color32(251, 250, 246, 255)).SetAsFirstSibling();
    }
}
