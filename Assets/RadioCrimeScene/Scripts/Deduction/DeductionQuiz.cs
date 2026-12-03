using System.Linq;
using System.Text;

/// <summary>
/// 사건별 최종 추리 문항과 통과 기준.
/// </summary>
sealed class DeductionQuiz
{
    public sealed class Question
    {
        public string Text;
        public string[][] Keywords;   // 채점 서버가 꺼져 있을 때 쓰는 키워드 [묶음][대체 표현]
    }

    public string SuspectTitle;
    public string[] Suspects;
    public Question[] Questions;
    public int CulpritIndex = -1;   // 키워드 채점용 범인 번호 (-1 이면 키워드 채점 없음)
    public bool HasKeywords => CulpritIndex >= 0 && Questions.All(q => q.Keywords != null);

    // 모든 묶음에서 하나 이상의 키워드가 답안에 들어 있으면 정답. 띄어쓰기·문장부호는 무시.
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
    public bool UsesRadioGrading => this == RadioCase;
    public bool IsCafeCase => this == CafeCase;
    public string GradingCaseId => IsCafeCase ? "cafe_murder_01"
        : UsesRadioGrading ? "rainy_night_radio_01" : "professor_murder_03";

    public bool HasPassed(bool culpritCorrect, bool[] correct) =>
        culpritCorrect && (UsesRadioGrading
            ? correct[2] && correct[3] && (correct[0] || correct[1])
            : correct.All(ok => ok));

    public static DeductionQuiz ForScene(string scenePath)
    {
        if (scenePath == FirstPersonDetective.RadioScenePath) return RadioCase;
        if (scenePath == OpeningSequence.TeamGameScenePath) return ProfessorCase;
        if (scenePath == OpeningSequence.HotelGymScenePath) return CafeCase;
        return null;
    }

    static readonly DeductionQuiz CafeCase = new DeductionQuiz
    {
        SuspectTitle = "1. 범인은 누구인가요?",
        Suspects = new[] { "카페 사장", "트레이너", "매니저" },
        Questions = new[]
        {
            new Question { Text = "2. 피해자는 어떤 경위로 사망했나요?" },
            new Question { Text = "3. 사망 경위를 판단하는 데 가장 중요했던 증거는 무엇인가요? 그 증거를 어떻게 해석했나요?" },
            new Question { Text = "4. 지목한 사람이 사건에 관여했다고 판단한 근거는 무엇인가요?" },
        },
    };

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
                Keywords = new[] { new[] { "편집 결재서", "삭제를 기안", "삭제를 건의", "협찬사 관련 발언", "협찬사 청탁", "한결건설 관련 발언", "한결건설 대목", "정규직", "편집", "삭제" } },
            },
            new Question
            {
                Text = "3. 서도윤의 출입이 의미하는 바는?",
                Keywords = new[] { new[] { "20:44:04", "20:44", "스튜디오 층 입실", "스튜디오에 돌아", "스튜디오 층에 들어", "스튜디오 재입실", "20:38", "다시 들렀다", "다시 들르", "가지러 돌아", "돌아왔" } },
            },
            new Question
            {
                Text = "4. 청취자 문자에서 발견한 특이점은 무엇인가?",
                Keywords = new[] { new[] { "테스트폰", "테스트 폰", "공용 휴대폰", "공용 폰", "010-2847-5519", "19초", "21:14:50", "21:15:09", "멘트가 먼저", "대답이 먼저", "문자보다 먼저", "문자보다 앞서", "가짜 문자", "기다리는중" } },
            },
            new Question
            {
                Text = "5. 그날 밤 라디오 방송에서 발견한 특이점은 무엇인가?",
                Keywords = new[] { new[] { "사전 녹음", "미리 녹음", "녹음 방송", "녹음본", "생방송이 아니", "자동 송출", "예약 송출", "날씨 멘트", "비 소식", "비 얘기", "비가 왔는데", "20:21:11", "20:30:18" } },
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
                Keywords = new[]
                {
                    new[] { "푸른 바다의 비밀" },
                    new[] { "표절" },
                    new[] { "전국 문학상", "수상", "상을 받", "상 받" },
                },
            },
            new Question
            {
                Text = "3. 살해 도구의 정확한 명칭은 무엇인가?",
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
}
