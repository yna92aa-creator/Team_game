using System;
using System.Collections.Generic;
using UnityEngine;

// 휴대폰 인터넷 앱(가상 브라우저)에 들어가는 데이터. 실제 인터넷에는 접속하지 않는다.
// 모두 JSON 으로 읽는다 (PhoneDataLoader). JSON 을 고치면 코드를 바꾸지 않아도 내용이 바뀐다.

[Serializable]
public class BrowserHistoryEntry
{
    public string id;
    public string date;      // yyyy-MM-dd
    public string time;      // HH:mm
    public string title;     // 검색어 또는 페이지 제목
    public string type;      // "search" (검색어) 또는 "page" (방문한 페이지)
    public string url;
    public string pageId;    // 저장된 페이지(기사 등)와 연결될 때만. 비어 있으면 페이지를 불러올 수 없음

    public bool IsSearch => type == "search";
}

[Serializable]
public class BrowserHistory
{
    public string homeTitle = "누리";
    public string homeUrl = "m.nuri.kr";
    public string homeWeather = "";
    public List<string> homeHeadlines = new List<string>();
    public List<BrowserHistoryEntry> entries = new List<BrowserHistoryEntry>();
}

[Serializable]
public class NewsComment
{
    public string nickname;
    public string time;
    public string text;
    public int likes;
}

[Serializable]
public class NewsArticle
{
    public string id;
    public string url;
    public string press;
    public string category;
    public string title;
    public string reporter;
    public string publishedAt;
    public List<string> paragraphs = new List<string>();
    public int likes;
    public int commentCount;
    public List<NewsComment> comments = new List<NewsComment>();
}

[Serializable]
public class NewsArticleList
{
    public List<NewsArticle> articles = new List<NewsArticle>();
}

public class PhoneBrowserData
{
    public BrowserHistory history = new BrowserHistory();
    public List<NewsArticle> articles = new List<NewsArticle>();

    public NewsArticle FindArticle(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        foreach (var a in articles) if (a.id == id) return a;
        return null;
    }
}

// Resources 폴더의 JSON 으로 휴대폰 내용을 만든다.
// prefix 가 "PhoneData/Soheui" 면 Resources/PhoneData/ 의
//   Soheui_PhoneMessages.json (필수), Soheui_BrowserHistory.json, Soheui_NewsArticle.json (선택) 을 읽는다.
//   Soheui_PhoneMessages_Extra.json (선택) 이 있으면 그 문자들을 같은 제목의 대화에 시각 순서대로 끼워 넣는다.
//   (큰 문자 파일을 직접 고치지 않고 나중에 정한 문자만 따로 추가할 때 쓴다)
public static class PhoneDataLoader
{
    public static PhoneContent Load(string prefix)
    {
        var messages = Resources.Load<TextAsset>(prefix + "_PhoneMessages");
        if (messages == null)
        {
            Debug.LogError($"[PhoneData] Resources/{prefix}_PhoneMessages.json 을 찾을 수 없습니다.");
            return null;
        }

        PhoneContent content;
        try { content = JsonUtility.FromJson<PhoneContent>(messages.text); }
        catch (Exception e)
        {
            Debug.LogError($"[PhoneData] {prefix}_PhoneMessages.json 을 읽지 못했습니다: {e.Message}");
            return null;
        }

        MergeExtra(content, prefix);

        var history = Resources.Load<TextAsset>(prefix + "_BrowserHistory");
        if (history != null)
        {
            var browser = new PhoneBrowserData();
            try { browser.history = JsonUtility.FromJson<BrowserHistory>(history.text) ?? new BrowserHistory(); }
            catch (Exception e) { Debug.LogError($"[PhoneData] {prefix}_BrowserHistory.json 을 읽지 못했습니다: {e.Message}"); }

            var articles = Resources.Load<TextAsset>(prefix + "_NewsArticle");
            if (articles != null)
            {
                try { browser.articles = JsonUtility.FromJson<NewsArticleList>(articles.text)?.articles ?? new List<NewsArticle>(); }
                catch (Exception e) { Debug.LogError($"[PhoneData] {prefix}_NewsArticle.json 을 읽지 못했습니다: {e.Message}"); }
            }

            // 방문 기록이 가리키는 페이지가 실제로 있는지 확인 (오타로 기사가 안 열리는 일을 막는다)
            foreach (var e in browser.history.entries)
                if (!string.IsNullOrEmpty(e.pageId) && browser.FindArticle(e.pageId) == null)
                    Debug.LogWarning($"[PhoneData] 방문 기록 '{e.id}' 의 pageId '{e.pageId}' 에 해당하는 기사가 없습니다.");
            content.browser = browser;
        }

        int count = 0;
        foreach (var c in content.conversations) count += c.messages.Count;
        Debug.Log($"[PhoneData] '{prefix}' 불러옴: 대화 {content.conversations.Count}개, 문자 {count}개" +
                  (content.browser != null ? $", 방문 기록 {content.browser.history.entries.Count}개, 기사 {content.browser.articles.Count}개" : ""));
        return content;
    }

    // {prefix}_PhoneMessages_Extra.json 의 문자를 같은 제목의 대화에 날짜·시각 순서대로 끼워 넣는다.
    // 같은 제목의 대화가 없으면 새 대화로 만들지 않고 경고만 남긴다 (제목 오타를 바로 알 수 있게).
    static void MergeExtra(PhoneContent content, string prefix)
    {
        var extra = Resources.Load<TextAsset>(prefix + "_PhoneMessages_Extra");
        if (extra == null) return;

        PhoneContent add;
        try { add = JsonUtility.FromJson<PhoneContent>(extra.text); }
        catch (Exception e)
        {
            Debug.LogError($"[PhoneData] {prefix}_PhoneMessages_Extra.json 을 읽지 못했습니다: {e.Message}");
            return;
        }
        if (add == null || add.conversations == null) return;

        int added = 0;
        foreach (var ac in add.conversations)
        {
            PhoneConversation target = null;
            foreach (var c in content.conversations)
                if ((c.title ?? "").Trim() == (ac.title ?? "").Trim()) { target = c; break; }
            if (target == null)
            {
                var titles = new List<string>();
                foreach (var c in content.conversations) titles.Add(c.title);
                Debug.LogWarning($"[PhoneData] {prefix}_PhoneMessages_Extra.json 의 대화 '{ac.title}' 를 찾지 못했습니다. " +
                                 $"있는 대화: {string.Join(", ", titles)}");
                continue;
            }
            foreach (var m in ac.messages)
            {
                int at = target.messages.Count;
                for (int i = 0; i < target.messages.Count; i++)
                    if (Compare(target.messages[i], m) > 0) { at = i; break; }
                target.messages.Insert(at, m);
                added++;
            }
        }
        Debug.Log($"[PhoneData] '{prefix}' 추가 문자 {added}개를 끼워 넣었습니다.");
    }

    static int Compare(PhoneMessage a, PhoneMessage b)
    {
        int c = string.CompareOrdinal(a.date ?? "", b.date ?? "");
        return c != 0 ? c : string.CompareOrdinal(a.time ?? "", b.time ?? "");
    }
}
