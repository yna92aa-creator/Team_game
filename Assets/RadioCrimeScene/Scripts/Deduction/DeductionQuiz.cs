using System.Collections.Generic;
using System.Linq;
using System.Text;

/// <summary>
/// 사건별 문제형 최종 추리.
/// 키워드 채점에서는 모든 묶음에서 하나 이상의 키워드가 답안에 들어 있으면 정답.
/// 띄어쓰기·따옴표·문장부호는 무시하므로 문장이 조금 달라도 키워드만 있으면 인정된다.
/// </summary>
sealed class DeductionQuiz
{
    public sealed class Question
    {
        public string Text;
        public string[][] Keywords;   // [묶음][대체 표현]
        public string[] AcceptedAnswers;
    }

    public string SuspectTitle;
    public string[] Suspects;
    public int CulpritIndex;
    public Question[] Questions;
    public bool UsesRadioGrading => this == RadioCase;

    public bool HasPassed(bool culpritCorrect, bool[] correct) =>
        culpritCorrect && (UsesRadioGrading
            ? correct[2] && correct[3] && (correct[0] || correct[1])
            : correct.All(ok => ok));

    public static DeductionQuiz ForScene(string scenePath)
    {
        if (scenePath == FirstPersonDetective.RadioScenePath) return RadioCase;
        if (scenePath == OpeningSequence.TeamGameScenePath) return ProfessorCase;
        return null;
    }

    static readonly DeductionQuiz RadioCase = new DeductionQuiz
    {
        SuspectTitle = "1. 범인 지목",
        Suspects = new[] { "양명진", "문소희", "강유찬", "오승재" },
        CulpritIndex = 0,
        Questions = new[]
        {
            new Question
            {
                Text = "2. 범인의 동기는 무엇이었나?",
                AcceptedAnswers = new[]
                {
                    "명진은 협찬사 관련 발언을 빼자고 했고, 원본이 방송되면 자신의 개입이 드러날까 봐 막으려 했다.",
                    "한결건설 대목을 삭제하자고 건의한 사람이 명진이라, 원본 공개로 그 사실이 들통날 것을 막으려 했다.",
                    "후원 업체에 불리한 내용을 자르자고 한 게 명진이었다. 편집 전 음성이 나가면 자신이 관여한 일이 드러날 수 있어서 막으려 했다.",
                    "명진이 유족 인터뷰에서 협찬사 이야기를 빼도록 요청했고, 그 편집에 관여한 사실이 밝혀질까 봐 무삭제 방송을 막으려 했다.",
                },
            },
            new Question
            {
                Text = "3. 서도윤이 그날 방송국에 다시 들른 이유는 무엇인가?",
                AcceptedAnswers = new[]
                {
                    "편집 전 인터뷰 음원",
                    "유족 인터뷰 무삭제 원본",
                    "두고 온 무삭제 인터뷰 원본을 가지러 왔다.",
                    "편집 전 인터뷰 음원을 챙기러 돌아왔다.",
                    "정선희 인터뷰 원본이 담긴 USB를 가지러 왔다.",
                    "유족 인터뷰 전체가 담긴 저장장치를 챙기러 돌아왔다.",
                    "정선희 인터뷰 무삭제 원본을 회수하려고 돌아왔다.",
                    "두고 온 유족 인터뷰의 잘라내기 전 녹음 파일을 챙기려고 돌아왔다.",
                },
            },
            new Question
            {
                Text = "4. 그날 밤 라디오 방송에서 발견한 특이점은 무엇인가?",
                AcceptedAnswers = new[]
                {
                    "청취자가 비가 온다고 문자를 보냈는데 뒤이어 나온 날씨 멘트에는 비 소식이 없었다. 미리 녹음한 방송이었다.",
                    "이미 비가 내린다는 청취자 문자가 들어왔는데 DJ는 별다른 날씨 소식이 없다고 했다. 앞서 녹음해 둔 방송이 나간 것이다.",
                    "비를 알리는 문자가 먼저 왔는데 이후 방송에서는 날씨에 별다른 소식이 없다고 했다. 그 멘트는 미리 만들어 둔 음성이었다.",
                    "날씨 멘트가 이미 비가 내리고 있다는 청취자 문자와 맞지 않았다. 생방송이었다면 반영할 수 있었으므로 사전 녹음으로 봤다.",
                },
            },
            new Question
            {
                Text = "5. 청취자 문자에서 발견한 특이점은 무엇인가?",
                AcceptedAnswers = new[]
                {
                    "테스트폰에서 전화했을 때 뜬 번호가 문자 발신번호와 같았다. 멘트가 문자보다 먼저 나갔으니 실시간 답변일 수 없다.",
                    "작가실 공용 전화기의 번호와 청취자 문자 발신번호가 같았다. DJ 발언이 나간 뒤 질문이 접수됐으므로 실제 답장이 아니다.",
                    "소희의 폰에 표시된 테스트폰 번호가 ‘기다리는중’의 발신번호와 일치했다. 문자가 도착하기 전에 방송 멘트가 이미 나갔다.",
                    "작가들이 함께 쓰는 전화로 걸었을 때 표시된 번호가 문자 기록과 같았다. 질문이 오기 전에 진행자가 이미 말했으니 대화처럼 보이게 꾸민 것이다.",
                    "공용 휴대폰 번호가 문자 보낸 번호와 일치했다. 멘트는 21시 14분 50초에 나갔고 문자는 21시 15분 9초에 접수됐다.",
                },
            },
        },
    };

    static readonly DeductionQuiz ProfessorCase = new DeductionQuiz
    {
        SuspectTitle = "1. 범인 지목",
        Suspects = new[] { "윤서하", "한도현", "박지환" },
        CulpritIndex = 0,
        Questions = new[]
        {
            new Question
            {
                Text = "2. 범인이 피해자를 살해한 동기는?",
                // 푸른 바다의 비밀 + 표절 필수, 상을 받은 내용은 셋 중 하나면 인정
                // ("상을 받" 은 받아서/받았다/받았기 때문에 등을 모두 포함)
                Keywords = new[]
                {
                    new[] { "푸른 바다의 비밀" },
                    new[] { "표절" },
                    new[] { "전국 문학상", "수상", "상을 받", "상 받" },
                },
            },
            new Question
            {
                Text = "3. 살해도구의 정확한 명칭은?",
                Keywords = new[] { new[] { "전국문학상" }, new[] { "대상" } },
            },
            new Question
            {
                Text = "4. 피해자가 살해당한 시간은 정확히 몇시 이후인가?",
                Keywords = new[] { new[] { "22시 13분", "10시 13분", "22:13", "10:13" } },
            },
            new Question
            {
                Text = "5. 범인은 어떻게 3층까지 올라와서 범행 장소로 들어왔나?",
                Keywords = new[] { new[] { "비상구" } },
            },
        },
    };

    public Dictionary<int, string> ResolveRadioAnswers(string[] answers, out bool[] correct)
    {
        correct = new bool[Questions.Length];
        var unresolved = new Dictionary<int, string>();
        for (int i = 0; i < Questions.Length; i++)
        {
            string answer = answers[i];
            if (string.IsNullOrWhiteSpace(answer)) continue;

            string normalized = NormalizeRadioAnswer(answer);
            correct[i] = Questions[i].AcceptedAnswers.Any(accepted => NormalizeRadioAnswer(accepted) == normalized);
            if (!correct[i]) unresolved.Add(i + 2, answer);
        }
        return unresolved;
    }

    static string NormalizeRadioAnswer(string value)
    {
        const string punctuation = ".,!?;:…·。．，、！？；：“”‘’\"'«»「」『』()（）[]［］";
        var builder = new StringBuilder(value.Length);
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            if (char.IsWhiteSpace(c)) continue;
            bool betweenDigits = i > 0 && i + 1 < value.Length
                && char.IsDigit(value[i - 1]) && char.IsDigit(value[i + 1]);
            if (punctuation.IndexOf(c) >= 0 && !betweenDigits) continue;
            builder.Append(char.ToLowerInvariant(c));
        }
        return builder.ToString();
    }

    public bool IsCorrect(int question, string answer)
    {
        string text = Normalize(answer);
        if (text.Length == 0) return false;
        return Questions[question].Keywords.All(group => group.Any(keyword => text.Contains(Normalize(keyword))));
    }

    static string Normalize(string value)
    {
        var builder = new StringBuilder();
        foreach (char c in value ?? "")
            if (char.IsLetterOrDigit(c) || c == ':')
                builder.Append(char.ToLowerInvariant(c));
        return builder.ToString();
    }
}
