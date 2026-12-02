using System.Linq;

/// <summary>
/// 사건별 최종 추리 문항과 통과 기준.
/// </summary>
sealed class DeductionQuiz
{
    public sealed class Question
    {
        public string Text;
    }

    public string SuspectTitle;
    public string[] Suspects;
    public Question[] Questions;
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
        Questions = new[]
        {
            new Question
            {
                Text = "2. 범인의 동기는 무엇이었나?",
            },
            new Question
            {
                Text = "3. 서도윤의 출입이 의미하는 바는?",
            },
            new Question
            {
                Text = "4. 청취자 문자에서 발견한 특이점은 무엇인가?",
            },
            new Question
            {
                Text = "5. 그날 밤 라디오 방송에서 발견한 특이점은 무엇인가?",
            },
        },
    };

    static readonly DeductionQuiz ProfessorCase = new DeductionQuiz
    {
        SuspectTitle = "1. 범인 지목",
        Suspects = new[] { "윤서하", "한도현", "박지환" },
        Questions = new[]
        {
            new Question
            {
                Text = "2. 범인이 피해자를 살해한 동기는?",
            },
            new Question
            {
                Text = "3. 살해 도구의 정확한 명칭은 무엇인가?",
            },
            new Question
            {
                Text = "4. 피해자가 살해당한 시간은 정확히 몇시 이후인가?",
            },
            new Question
            {
                Text = "5. 범인은 어떻게 3층까지 올라와서 범행 장소로 들어왔나?",
            },
        },
    };
}
