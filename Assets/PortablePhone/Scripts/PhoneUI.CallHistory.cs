using UnityEngine;

namespace PortablePhone
{
    public partial class PhoneUI
    {
        GameObject callHistoryPage;

        void BuildCallHistory()
        {
            callHistoryPage = Page("CallHistory");
            var page = callHistoryPage.transform;
            BuildPhonePageHeader(page, "통화내역", ShowHome);

            var entries = new[]
            {
                (contact: "아빠", when: "9월 29일 오전 08시 15분", kind: "발신"),
                (contact: "070-1234-5678", when: "9월 27일", kind: "수신거절"),
                (contact: "민수", when: "9월 20일 17시 10분", kind: "수신"),
                (contact: "민수", when: "9월 17일 18시 40분", kind: "발신")
            };

            for (int i = 0; i < entries.Length; i++)
            {
                var entry = entries[i];
                var row = Img(page, "Call", 26, 203 + i * 138, SW - 52, 124, rounded, Color.white);
                Txt(row.transform, entry.contact, 24, 12, 500, 48, 34, Dark, TextAnchor.MiddleLeft, true);
                Txt(row.transform, entry.when, 24, 65, 500, 42, 26, Gray, TextAnchor.MiddleLeft, false);
                Color kindColor = entry.kind == "수신거절" ? new Color32(159, 47, 57, 255) : Gray;
                Txt(row.transform, entry.kind, SW - 250, 18, 174, 44, 26, kindColor, TextAnchor.MiddleRight, false);
            }
        }

        void ShowCallHistory()
        {
            if (benchGallery) SetPage(callHistoryPage);
            else Toast("통화 기록이 없습니다");
        }
    }
}
