using System;
using System.Collections.Generic;
using UnityEngine;

public enum MailFolder { Inbox, Sent, Spam }

[Serializable]
public class MailItem
{
    public MailFolder folder = MailFolder.Inbox;
    [Tooltip("목록에 보이는 이름 (받은 메일: 보낸사람 / 보낸 메일: 받는사람)")]
    public string listName;
    [Tooltip("내용 칸의 '보낸사람' (받은 메일) 또는 '받는사람' (보낸 메일) 이름")]
    public string personName;
    public string personAddress;
    [Tooltip("형식: 2026-09-28 10:24  (내용 칸에는 '2026년 9월 28일 (월) 10:24'로 자동 표시)")]
    public string date;
    public string subject;
    [Tooltip("<b>굵게</b> 처럼 굵은 글씨를 쓸 수 있습니다")]
    [TextArea(6, 20)] public string body;
    [Tooltip("★ 중요 표시 (중요 메일함에도 보입니다)")]
    public bool important;
    [Tooltip("첨부파일 표시")]
    public bool hasAttachment;
    public string attachmentName;
    public Texture2D attachmentPreview;
    [Tooltip("처음에 안 읽은 상태로 시작 (굵은 글씨)")]
    public bool unread;
}

/// <summary>
/// 노트북 메일함에 들어갈 메일 목록. 인스펙터에서 자유롭게 고칠 수 있습니다.
/// (Assets/Mail/MailDatabase.asset) 목록 순서 = 화면에 보이는 순서입니다.
/// </summary>
[CreateAssetMenu(fileName = "MailDatabase", menuName = "Game/Mail Database")]
public class MailDatabase : ScriptableObject
{
    public string windowTitle = "메일관리시스템 v1.4";
    public string serverText = "서버: mail.univmail.kr 연결됨";
    [Tooltip("오른쪽 아래 시계에 표시할 시각")]
    public string clockText = "11:20";
    public List<MailItem> mails = new List<MailItem>();

    /// <summary>받은 메일함 / 중요 메일함의 별빛출판사 메일 본문</summary>
    public const string StarlightBody =
        "안녕하세요. 별빛출판사 계약 담당자입니다.\n\n" +
        "이전에 말씀드린 계약 관련 서류 중,\n" +
        "추가적으로 확인 및 서명이 필요한 부분이 있어 안내드립니다.\n" +
        "가능하시다면 내일(9월 29일) 저희와 직접 뵙고 서류에 날인 및 수정을 진행하고자 합니다.\n\n" +
        "편하신 시간대를 알려주시면 일정 조율 후 다시 연락드리겠습니다.\n" +
        "감사합니다.\n\n" +
        "별빛출판사 담당자 드림.";

    /// <summary>사진 속 메일들을 기본 데이터로 채웁니다.</summary>
    public void FillWithSampleData()
    {
        windowTitle = "메일관리시스템 v1.4";
        serverText = "서버: mail.univmail.kr 연결됨";
        clockText = "11:20";
        mails.Clear();

        // ── 받은 메일함 (5) ──
        mails.Add(new MailItem {
            folder = MailFolder.Inbox, listName = "별빛출판사", personName = "별빛출판사", personAddress = "contract@starlightpub.co.kr",
            date = "2026-09-28 10:24", subject = "계약 관련 서류 추가 확인 및 서명 일정 안내", important = true,
            body = StarlightBody
        });
        mails.Add(new MailItem {
            folder = MailFolder.Inbox, listName = "대한대학교", personName = "대한대학교", personAddress = "notice@daehan.ac.kr",
            date = "2026-09-22 14:17", subject = "[대한대학교] 2026학년도 2학기 수강신청 안내",
            body = "안녕하세요, 한지석님.\n대한대학교 학사운영팀입니다.\n\n2026학년도 2학기 수강신청 정정 일정을 안내드립니다.\n\n- 수강신청 정정 기간 : 10월 20일(화) ~ 10월 22일(목)\n- 신청 방법 : 학교 포털 > 학사서비스 > 수강신청\n\n자세한 내용은 학교 홈페이지의 학사공지에서 확인하실 수 있습니다.\n감사합니다.\n\n대한대학교 학사운영팀 드림"
        });
        mails.Add(new MailItem {
            folder = MailFolder.Inbox, listName = "행복홈쇼핑", personName = "행복홈쇼핑", personAddress = "event@happyhome.co.kr",
            date = "2026-09-20 09:00", subject = "[광고] 단 하루동안 특가! 인기 상품 최대 70% 할인!",
            body = "지금 바로 행복홈쇼핑에서 만나보세요!\n단 하루만 진행되는 특별한 할인 혜택!\n\n■ 인기 가전 최대 70% 할인!\n■ 생활용품 1+1 특가!\n■ 회원 전용 추가 쿠폰 지급!\n\n놓치지 마세요!\n지금 행복홈쇼핑에서 확인하세요!"
        });
        mails.Add(new MailItem {
            folder = MailFolder.Inbox, listName = "이선호 변호사", personName = "이선호 변호사", personAddress = "shlee@leelaw.co.kr",
            date = "2026-09-15 16:32", subject = "유언장 공증 완료 안내", important = true,
            body = "안녕하세요, 한지석 교수님.\n이선호 변호사입니다.\n\n요청하신 유언장 공증 절차가 완료되었습니다.\n공증된 유언장 원본은 저희 사무소에서 보관하고 있습니다.\n확인하실 수 있도록 공증된 유언장 사본을 첨부해 드립니다.\n\n이선호 드림",
            hasAttachment = true, attachmentName = "유언장_사본.PDF",
            attachmentPreview = Resources.Load<Texture2D>("WillAttachmentPreview")
        });
        mails.Add(new MailItem {
            folder = MailFolder.Inbox, listName = "대한대학교 도서관", personName = "대한대학교 도서관", personAddress = "library@daehan.ac.kr",
            date = "2026-09-11 11:08", subject = "[도서관] 반납 도서 연체 안내",
            body = "안녕하세요, 대한대학교 도서관입니다.\n\n대출하신 도서의 반납 기한이 지나 안내드립니다.\n\n대출 도서 : 「근대 유럽의 공연문화」 외 1권\n반납 기한 : 2026년 9월 10일(목)\n\n연체 기간 동안에는 도서 대출이 제한됩니다.\n빠른 시일 내에 반납해 주시기 바랍니다.\n\n감사합니다.\n대한대학교 도서관 드림"
        });

        // ── 보낸 메일함 (1) ──
        mails.Add(new MailItem {
            folder = MailFolder.Sent, listName = "별빛출판사", personName = "별빛출판사", personAddress = "contract@starlightpub.co.kr",
            date = "2026-09-28 21:07", subject = "[답신] 계약 관련 서류 추가 확인 및 서명 일정 안내",
            body = "안녕하세요.\n한지석입니다.\n\n말씀해 주신 일정 확인했습니다.\n9월 29일(월) 저녁 7시까지 연구실로 방문 부탁드립니다.\n\n감사합니다.\n\n한지석 드림."
        });

        // ── 스팸 메일함 (1) ──
        mails.Add(new MailItem {
            folder = MailFolder.Spam, listName = "행복홈쇼핑", personName = "행복홈쇼핑", personAddress = "event@happyhome.co.kr",
            date = "2026-09-20 11:35", subject = "[광고] 단 하루동안 특가!",
            body = "지금 바로 행복홈쇼핑에서 만나보세요!\n단 하루만 진행되는 특별한 할인 혜택!\n\n■ 인기 가전 최대 70% 할인!\n■ 생활용품 1+1 특가!\n■ 회원 전용 추가 쿠폰 지급!\n\n놓치지 마세요!\n지금 행복홈쇼핑에서 확인하세요!"
        });
    }
}
