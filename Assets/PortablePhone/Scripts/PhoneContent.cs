using System;
using System.Collections.Generic;
using UnityEngine;

namespace PortablePhone
{

[Serializable]
public class PhoneMessage
{
    public bool sent;                 // true = 내가 보낸 문자 (오른쪽), false = 받은 문자 (왼쪽)
    public string time;
    [TextArea(1, 5)] public string text;
    public bool hasEvidencePhoto;
    [Tooltip("yyyy-MM-dd. 비워 두면 날짜 구분선을 그리지 않는다 (time 에 날짜를 같이 적는 예전 방식)")]
    public string date = "";
    [Tooltip("보낸 사람 이름. 단톡방에서 말풍선 위에 표시된다")]
    public string sender = "";

    public PhoneMessage() { }
    public PhoneMessage(bool sent, string time, string text) { this.sent = sent; this.time = time; this.text = text; }
}

[Serializable]
public class PhoneChatParticipant
{
    public string name;
    public string profile;
}

[Serializable]
public class PhoneConversation
{
    public string title;
    [Tooltip("여러 사람이 있는 단톡방: 받은 문자 위에 보낸 사람 이름을 표시")]
    public bool group;
    public bool startAtFirstMessage;
    public int unread;
    // 상대 참가자만 기록한다. 단체 채팅 인원에는 휴대폰 주인도 포함한다.
    public List<PhoneChatParticipant> participants = new List<PhoneChatParticipant>();
    public List<PhoneMessage> messages = new List<PhoneMessage>();
}

// 휴대폰 한 대에 들어 있는 내용. 폰마다 다르게 채울 수 있다 (Inspector에서 수정 가능).
[Serializable]
public class PhoneContent
{
    public string carrier = "K+";
    public string clock = "23:40";
    public string date = "11월 24일 화요일";
    public bool useCalendarWeekdays;
    [Tooltip("켜면 메시지 앱을 '톡' 채팅 모양 대신 예전 문자(SMS) 모양으로 보여 준다 (03 교수 살인사건)")]
    public bool smsStyle;
    public string battery = "91%";
    public string myNumber = "010-0000-0000";
    [Tooltip("홈 화면 앱 (phone, message, internet, gallery, settings). 비워 두면 기본 네 개")]
    public List<string> apps = new List<string>();
    public List<PhoneConversation> conversations = new List<PhoneConversation>();
    [Tooltip("잠금 화면 알림 (한 줄에 하나). 비워 두면 알림 없음")]
    public List<string> lockNotifications = new List<string>();
    [Tooltip("켜면 잠금 화면을 눌러도 홈 화면으로 넘어가지 않음")]
    public bool lockOnly;

    // 인터넷 앱 데이터 (방문 기록·기사). 없으면 인터넷 앱은 "연결할 수 없습니다" 만 띄운다.
    [NonSerialized] public PhoneBrowserData browser;
    [NonSerialized] public Texture evidencePhoto;

}

}
