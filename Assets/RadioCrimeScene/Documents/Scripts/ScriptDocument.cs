using System;
using System.Collections.Generic;

// 방송 원고 서류 (JSON 으로 내용을 적는다). DocumentViewer 가 종이처럼 그린다.
// 예: Assets/Documents/Resources/DocumentData/Soheui_OriginalScript.json

[Serializable]
public class ScriptDocLine
{
    public string cue = "";      // 손글씨 메모 (음악 타이밍 등). 본문 위에 파란 펜으로
    public string struck = "";   // 지운 문장 (줄이 그어진 채로 남은 이전 문장)
    public string text = "";     // 본문 (인쇄된 글)
    public string note = "";     // 본문 옆 손글씨 (호흡 표시, 속도 등)
}

[Serializable]
public class ScriptDocument
{
    public string id = "";
    public string program = "";
    public string airDate = "";
    public string author = "";
    public string lastModified = "";
    public string section = "";
    public string page = "";
    public List<ScriptDocLine> lines = new List<ScriptDocLine>();
}
