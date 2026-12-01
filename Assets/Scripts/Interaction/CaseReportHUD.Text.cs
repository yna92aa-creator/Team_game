using UnityEngine;
using UnityEngine.UI;

public partial class CaseReportHUD
{
    void BuildReportText(RectTransform page)
    {
        // Noto Sans KR ships with the game, so the report looks the same on every PC.
        var font = PortablePhone.GameFonts.Korean;
        var ink = new Color32(24, 18, 14, 255);
        var cream = new Color32(255, 244, 225, 255);
        void Write(string value, float x, float y, float width, float height, int size,
            bool bold = true, bool banner = false, TextAnchor alignment = TextAnchor.MiddleLeft,
            float strokeWidth = 1.05f, bool manualWrap = false, float pageAngle = .65f)
        {
            bool rightPage = x >= 800f;
            if (rightPage) y -= 4f;
            else if (x is 123 or 286) y -= 4f;
            var box = NewRect(value.Split('\n')[0], page);
            box.anchorMin = new Vector2(x / 1536f, 1f - (y + height) / 1024f);
            box.anchorMax = new Vector2((x + width) / 1536f, 1f - y / 1024f);
            box.offsetMin = box.offsetMax = Vector2.zero;
            if (rightPage)
                box.localRotation = Quaternion.Euler(0f, 0f, pageAngle);
            var glyphRect = NewRect("Glyphs", box);
            glyphRect.anchorMin = glyphRect.anchorMax = glyphRect.pivot = Vector2.one * .5f;
            var label = glyphRect.gameObject.AddComponent<Text>();
            label.font = font;
            label.text = value;
            label.fontStyle = FontStyle.Normal;
            label.color = banner ? cream : ink;
            label.alignment = alignment;
            label.lineSpacing = 1.12f;
            if (alignment == TextAnchor.MiddleCenter || banner || manualWrap)
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
            // Noto Sans KR has a taller line than the old serif font; never drop a line that is a hair too tall.
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            if (bold)
            {
                var stroke = glyphRect.gameObject.AddComponent<Outline>();
                stroke.effectColor = new Color(label.color.r, label.color.g, label.color.b, .70f);
                stroke.effectDistance = Vector2.one * strokeWidth;
            }
            box.gameObject.AddComponent<ReportTextScale>().SetSize(label, page, size);
        }

        void Cell(string value, float x, float y, float width, float height, int size)
        {
            Write(value, x, y, width, height, size, alignment: TextAnchor.MiddleCenter);
        }

        // Left side of the black bar, vertically centred in it (bar y 117-178).
        Write("사건 보고서", 194, 117, 300, 61, 40, banner: true, strokeWidth: 1.85f);
        Write("사건번호 2026-0929-01", 495, 129, 225, 34, 18, true, true, TextAnchor.MiddleRight);
        Write("사건 개요", 156, 182, 350, 36, 28, true, strokeWidth: 1.6f);
        Cell("사건 발생일시", 123, 230, 162, 37, 21);
        Cell("2026년 9월 29일(일)", 286, 228, 253, 37, 21);
        Cell("사건 종류", 123, 268, 162, 36, 21);
        Cell("살인사건", 286, 267, 253, 36, 21);
        Cell("피해자", 123, 305, 162, 36, 21);
        Cell("한지석", 286, 304, 253, 36, 21);
        Cell("직업", 123, 342, 162, 37, 21);
        Cell("문예창작과 교수", 286, 341, 253, 37, 21);
        Write("사망 추정 시각", 152, 388, 360, 36, 28, true, strokeWidth: 1.6f);
        Cell("사망 추정 시각", 120, 446, 189, 40, 22);
        Cell("21:00", 309, 446, 217, 40, 24);
        Write("•", 124, 489, 15, 34, 20);
        Write("21시~23시 사이로 추정되나, 피해자가\n사망 당시 착용하고 있던 손목시계가\n21시 정각에 멈춰있는 상태로\n깨져있는 것이 확인됨.", 141, 485, 384, 134, 20);
        Write("•", 124, 618, 15, 34, 20);
        Write("이 점을 고려하여, 사망 시각을 21시로 추정.", 141, 618, 384, 34, 20, manualWrap: true);
        Write("추정 살해 도구", 152, 681, 360, 36, 28, true, strokeWidth: 1.6f);
        Cell("금색 트로피", 393, 772, 164, 39, 22);
        Write("펼쳐진 책과 월계수 장식이 달린\n트로피로, 살해 도구로 추정됨.", 410, 810, 305, 94, 20);
        Write("수사 진행 상황", 842, 94, 530, 37, 28, true, strokeWidth: 1.6f);
        Write("• 용의자 3명 중 2명을 사건 현장으로 소환하였음.\n• 나머지 1명은 출석이 어려워 별도로 심문을 완료함.", 824, 142, 574, 91, 23);
        Write("별도 심문 용의자", 845, 244, 500, 42, 28, true, strokeWidth: 1.6f);
        Cell("이름", 1007, 314, 109, 48, 23);
        Cell("박지환", 1132, 311, 253, 51, 23);
        Cell("소속", 1007, 364, 109, 49, 23);
        Cell("별빛 출판사 편집부 직원", 1132, 361, 255, 51, 22);
        Cell("심문 방식", 1007, 414, 109, 49, 22);
        Cell("별도 심문(비대면 진행)", 1132, 411, 258, 51, 22);
        Write("진술 내용", 852, 492, 500, 39, 28, true, strokeWidth: 1.6f);
        Write("“교수님이 그날 저녁 7시까지 연구실로 오라고 하셨어요.\n근데 아무리 기다려도 안 오시더라고요. 연락도 안 받으셔서\n그냥 돌아왔습니다.”", 850, 548, 553, 111, 21, manualWrap: true, pageAngle: .25f);
        Write("“9시에는 회사에 있었습니다.”", 850, 681, 520, 37, 22, pageAngle: .25f);
        Write("추가 제출 자료", 856, 749, 550, 42, 28, true, strokeWidth: 1.6f);
        Write("피해자와의 통화내역 녹음본을 제출하였음.", 870, 844, 533, 36, 21);
        Write("(통화 종료 시각 22:13)", 1170, 879, 244, 32, 20);
    }
}

internal sealed class ReportTextScale : MonoBehaviour
{
    Text label;
    RectTransform page;
    int referenceSize;

    public void SetSize(Text text, RectTransform parent, int size)
    {
        label = text;
        page = parent;
        referenceSize = size;
        Resize();
    }

    void OnRectTransformDimensionsChange() => Resize();

    void Resize()
    {
        if (label == null || page == null) return;
        const float samples = 3f;
        var box = (RectTransform)transform;
        label.rectTransform.sizeDelta = box.rect.size * samples;
        label.rectTransform.localScale = Vector3.one / samples;
        label.fontSize = Mathf.Max(1, Mathf.RoundToInt(referenceSize * page.rect.width * samples / 1536f));
    }
}
