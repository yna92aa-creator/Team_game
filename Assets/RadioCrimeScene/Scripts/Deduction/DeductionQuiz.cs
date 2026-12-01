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
            },
            new Question
            {
                Text = "3. 서도윤이 그날 방송국에 다시 들른 이유는 무엇인가?",
            },
            new Question
            {
                Text = "4. 그날 밤 라디오 방송에서 발견한 특이점은 무엇인가? 아는 대로 설명하라.",
            },
            new Question
            {
                Text = "5. 청취자 문자에서 발견한 특이점은 무엇인가? 아는 대로 설명하라.",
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
