using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
internal sealed class BroadcastLog
{
    public string fileName;
    public BroadcastEntry[] entries;

    public static BroadcastLog Load()
    {
        var asset = Resources.Load<TextAsset>("20261124_DJ_Script");
        return asset == null ? null : JsonUtility.FromJson<BroadcastLog>(asset.text);
    }
}

[Serializable]
internal sealed class BroadcastEntry
{
    public string time, type, text;
}

// 공용 PC 문자 관리 시스템에 들어 있는 문자들. PCClickTarget 의 Inspector 에서 고칠 수 있다.
[Serializable]
public class PCMessage
{
    public string date;          // "2026-11-24"
    public string time;          // "21:15" 또는 서버 기록의 "21:15:30"
    public string number;
    public string nickname;      // 비어 있으면 (없음)
    [TextArea(1, 4)] public string text;
    public bool adopted;         // 방송 채택

    public PCMessage(string date, string time, string number, string nickname, string text, bool adopted = false)
    {
        this.date = date; this.time = time; this.number = number;
        this.nickname = nickname; this.text = text; this.adopted = adopted;
    }
}

[Serializable]
public class PCMessageContent
{
    public string today = "2026-11-24";
    public string clock = "23:40";
    public string server = "BRD-SMS01";
    public List<PCMessage> messages = new List<PCMessage>();

    [Serializable]
    class ListenerArchive
    {
        public ListenerMessage[] messages;
    }

    [Serializable]
    class ListenerMessage
    {
        public string date, time, phoneNumber, nickname, text;
    }

    public IReadOnlyList<PCMessage> WithListenerMessages()
    {
        var asset = Resources.Load<TextAsset>("LISTNER_MESSAGE");
        var archive = asset == null ? null : JsonUtility.FromJson<ListenerArchive>(asset.text);
        if (archive?.messages == null) return messages;

        var combined = new List<PCMessage>(messages);
        var known = new HashSet<(string date, string time, string number, string nickname, string text)>();
        foreach (var m in messages)
            known.Add((m.date, m.time, m.number, m.nickname, m.text));
        foreach (var m in archive.messages)
            if (known.Add((m.date, m.time, m.phoneNumber, m.nickname, m.text)))
                combined.Add(new PCMessage(m.date, m.time, m.phoneNumber, m.nickname, m.text));
        return combined;
    }

    // 사건 당일 문자 + 검색으로만 나오는 지난 문자(현장의 민재)
    // 비 이야기는 일부러 두 개만 섞어 둔다 (20:21 처음 비 왔다는 문자, 21:03 비 얘기를 안 한다는 문자)
    public static PCMessageContent Default()
    {
        var c = new PCMessageContent();
        string d = c.today;
        void Add(string time, string num, string nick, string text, bool adopted = false) =>
            c.messages.Add(new PCMessage(d, time, num, nick, text, adopted));

        Add("20:01:24", "010-6672-1180", "오늘도출근", "도윤D 안녕하세요~ 오늘도 잘 들을게요!");
        Add("20:04:07", "010-8834-1209", "수험생", "독서실에서 이어폰 끼고 듣는 중이에요. 모의고사 3일 남았어요ㅠ");
        Add("20:09:42", "010-2210-5547", "강아지집사", "우리 집 강아지가 도윤D 목소리만 나오면 귀를 쫑긋해요ㅋㅋ");
        Add("20:12:18", "010-5512-8830", "퇴근길버스", "도윤D 오늘 오프닝 멘트 뭐예요? 끝날 때 꼭 할 얘기 궁금해요!");
        Add("20:16:53", "010-3307-1192", "새벽감성", "신청곡 있어요~ 잔잔한 발라드 하나 부탁드려요", true);
        Add("20:21:11", "010-9921-4407", "비오는날좋아", "비 오는 밤의 라디오인데 오늘 처음으로 비 왔네요~~ 도윤D 기분이 어때요???");
        Add("20:23:37", "010-6618-2293", "야식러버", "오늘 야식은 떡볶이로 정했습니다. 도윤D는 뭐 드세요?");
        Add("20:27:26", "010-3390-6612", "신입사원", "입사 한 달 차인데 아직도 회사 가기 무서워요. 응원 한마디만요!");
        Add("20:31:05", "010-4471-0058", "야근간호사", "야간 근무 시작이에요. 도윤D 목소리 들으면서 버텨요");
        Add("20:35:47", "010-7302-8846", "고양이집사", "고양이가 키보드 위에서 자고 있어서 폰으로 문자 보내요ㅎㅎ");
        Add("20:39:32", "010-2286-7714", "자취3년차", "자취하면서 처음으로 김치찌개 성공했어요! 자랑하고 싶어서요");
        Add("20:44:19", "010-5561-0937", "고3엄마", "도윤D 오늘따라 문자를 하나도 안 읽어주시네요ㅠ");
        Add("20:48:56", "010-9014-3367", "운동하는직장인", "헬스장 러닝머신 뛰면서 듣는 중! 오늘 목표는 5km");
        Add("20:52:09", "010-7740-3321", "택시기사", "오늘 손님이 많네요. 운전하면서 틈틈이 듣고 있어요");
        Add("20:57:44", "010-3307-1192", "새벽감성", "아까 보낸 신청곡 아직이죠? 기다릴게요~");
        Add("21:03:28", "010-9921-4407", "비오는날좋아", "도윤D 오늘 비 얘기 한 번도 안 하시네요?ㅎㅎ");
        Add("21:08:34", "010-6255-1903", "졸린대학생", "과제 마감 두 시간 전... 도윤D 저 좀 살려주세요");
        // B 가 테스트폰으로 보낸 가짜 문자. 다른 청취자처럼 보이게 닉네임까지 지어 붙였다.
        // (이 닉네임으로 검색하면 지난 문자가 하나도 없다: 아주 작은 단서)
        Add("21:15:09", "010-2847-5519", "기다리는중", "도윤D 오프닝에서 말한 이야기 오늘 해주시는 거죠?");

        // 지난 문자: 날짜가 달라서 처음 목록에는 안 보이고, 검색해야 나온다
        c.messages.Add(new PCMessage("2026-03-14", "22:41", "010-3324-9081", "현장의 민재",
            "오늘도 철근 나르고 퇴근길에 도윤D 목소리 들어요. 이 시간이 하루 중에 제일 좋아요."));
        c.messages.Add(new PCMessage("2026-04-02", "23:05", "010-3324-9081", "현장의 민재",
            "엄마가 밥 꼭 챙겨 먹으래요ㅋㅋ 도윤D도 야식 말고 밥 챙겨 드세요!"));
        c.messages.Add(new PCMessage("2026-05-20", "22:58", "010-3324-9081", "현장의 민재",
            "내일 비 오면 작업 쉰대요. 도윤D, 비 좀 오게 해주세요ㅎㅎ", true));
        c.messages.Add(new PCMessage("2026-06-14", "22:41", "010-3324-9081", "현장의 민재", "살려주세요."));
        c.messages.Add(new PCMessage("2026-07-09", "22:15", "010-3324-9081", "현장의 민재", "살려주세요."));
        c.messages.Add(new PCMessage("2026-08-27", "22:33", "010-3324-9081", "현장의 민재", "살려주세요."));
        c.messages.Add(new PCMessage("2026-10-16", "20:47", "010-3324-9081", "현장의 민재", "살려주세요."));
        return c;
    }
}
