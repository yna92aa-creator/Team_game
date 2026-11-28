using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class PhoneMessage
{
    public bool sent;                 // true = 내가 보낸 문자 (오른쪽), false = 받은 문자 (왼쪽)
    public string time;
    [TextArea(1, 5)] public string text;
    [Tooltip("yyyy-MM-dd. 비워 두면 날짜 구분선을 그리지 않는다 (time 에 날짜를 같이 적는 예전 방식)")]
    public string date = "";
    [Tooltip("보낸 사람 이름. 단톡방에서 말풍선 위에 표시된다")]
    public string sender = "";

    public PhoneMessage() { }
    public PhoneMessage(bool sent, string time, string text) { this.sent = sent; this.time = time; this.text = text; }
}

[Serializable]
public class PhoneConversation
{
    public string title;
    [Tooltip("여러 사람이 있는 단톡방: 받은 문자 위에 보낸 사람 이름을 표시")]
    public bool group;
    public List<PhoneMessage> messages = new List<PhoneMessage>();
}

// 휴대폰 한 대에 들어 있는 내용. 폰마다 다르게 채울 수 있다 (Inspector에서 수정 가능).
[Serializable]
public class PhoneContent
{
    public string carrier = "K+";
    public string clock = "23:40";
    public string date = "11월 24일 화요일";
    public string battery = "91%";
    public string myNumber = "010-2847-5519";
    [Tooltip("홈 화면 앱 (phone, message, internet, gallery, settings). 비워 두면 기본 네 개")]
    public List<string> apps = new List<string>();
    public List<PhoneConversation> conversations = new List<PhoneConversation>();

    // 인터넷 앱 데이터 (방문 기록·기사). 없으면 인터넷 앱은 "연결할 수 없습니다" 만 띄운다.
    [NonSerialized] public PhoneBrowserData browser;

    // 작가실 공용 서랍의 테스트폰 기본 내용 (기획서 7번 증거)
    public static PhoneContent TestPhone()
    {
        var c = new PhoneContent();

        var system = new PhoneConversation { title = "문자 시스템 #7700" };
        system.messages.Add(new PhoneMessage(true, "11/20 19:55", "테스트"));
        system.messages.Add(new PhoneMessage(true, "11/21 19:55", "테스트"));
        system.messages.Add(new PhoneMessage(true, "11/22 19:55", "테스트"));
        system.messages.Add(new PhoneMessage(true, "11/23 19:56", "테스트"));
        system.messages.Add(new PhoneMessage(true, "11/24 19:55", "테스트"));
        // 11/24 21:15 발신은 B가 지워서 없다. 통신사 기록으로만 드러난다.

        var team = new PhoneConversation { title = "제작팀" };
        team.messages.Add(new PhoneMessage(false, "11/03 10:12",
            "[제작팀] 이 폰은 문자 시스템 테스트 전용입니다. 개인 연락은 개인 휴대폰으로 해주세요. 사용 후 공용 책상 서랍에 반납 바랍니다."));

        c.conversations.Add(system);
        c.conversations.Add(team);
        return c;
    }
}
