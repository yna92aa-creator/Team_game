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
                (contact: "아빠", when: "9월 29일 08시 15분", kind: "발신"),
                (contact: "070-1234-5678", when: "9월 27일", kind: "수신거절"),
                (contact: "민수", when: "9월 20일 17시 10분", kind: "수신"),
                (contact: "민수", when: "9월 17일 18시 40분", kind: "발신")
            };

            Color detailColor = new Color32(100, 97, 112, 255);
            for (int i = 0; i < entries.Length; i++)
            {
                var entry = entries[i];
                var row = Img(page, "Call", 22, 203 + i * 152, SW - 44, 138, rounded, Color.white);
                Txt(row.transform, entry.contact, 24, 16, 500, 48, 39, Dark, TextAnchor.MiddleLeft, true);
                Txt(row.transform, entry.when, 24, 71, 500, 44, 31, detailColor, TextAnchor.MiddleLeft, false);
                Color kindColor = entry.kind == "수신거절" ? new Color32(159, 47, 57, 255) : detailColor;
                Txt(row.transform, entry.kind, SW - 242, 22, 174, 44, 31, kindColor, TextAnchor.MiddleRight, false);
            }
        }

        void ShowCallHistory()
        {
            if (benchGallery) SetPage(callHistoryPage);
            else Toast("통화 기록이 없습니다");
        }
    }
}
