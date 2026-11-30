using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

public static class AICausalEvaluator
{
    public static UnityWebRequest Create(string endpoint, PlayerAnswer answer, CaseAnswerData data, int timeout)
    {
        var payload = JObject.FromObject(answer);
        payload["rubric"] = JObject.FromObject(new { criteria = data.criteria, keywords = data.keywords });
        var request = new UnityWebRequest(endpoint, UnityWebRequest.kHttpVerbPOST);
        request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(payload.ToString(Formatting.None)));
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/json");
        request.timeout = timeout;
        return request;
    }

    public static CausalEvaluationResult Parse(string json)
    {
        var root = JObject.Parse(json, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
        if (root["criteria"] is not JArray criteria || root["contradictions"] is not JArray contradictions
            || root["feedback"]?.Type != JTokenType.String || contradictions.Any(x => x.Type != JTokenType.String)
            || criteria.Any(x => x is not JObject item || item["id"]?.Type != JTokenType.String
                || item["score"]?.Type != JTokenType.Integer || item["reason"]?.Type != JTokenType.String))
            return null;
        return root.ToObject<CausalEvaluationResult>();
    }

    public static string SafeFeedback(string feedback) => feedback switch
    {
        "증거와 결론을 연결해서 설명했습니다." or "좋아. 증거가 어떻게 결론으로 이어지는지 제대로 짚었군."
            => "좋아. 증거가 어떻게 결론으로 이어지는지 제대로 짚었군.",
        "관찰한 시각과 실제 사건 시각을 구분해 근거를 설명해 보세요." or "목격한 시각과 사건이 벌어진 시각을 나눠 보게. 둘을 이어 주는 근거가 필요하네."
            => "목격한 시각과 사건이 벌어진 시각을 나눠 보게. 둘을 이어 주는 근거가 필요하네.",
        "증거가 만들어진 순서와 그 목적을 함께 설명해 보세요." or "단서가 남겨진 순서부터 살펴보게. 누가 왜 그 흔적을 남겼는지도 중요하네."
            => "단서가 남겨진 순서부터 살펴보게. 누가 왜 그 흔적을 남겼는지도 중요하네.",
        "각 용의자를 제외할 근거와 남은 용의자의 행적을 비교해 보세요." or "용의자를 한 명씩 대조해 보게. 누구를 제외할 수 있는지부터 증거로 확인하게."
            => "용의자를 한 명씩 대조해 보게. 누구를 제외할 수 있는지부터 증거로 확인하게.",
        "예상한 손실이 어떤 행동으로 이어졌는지 설명해 보세요." or "그 사람이 무엇을 잃을까 두려워했는지 생각해 보게. 그게 어떤 행동으로 이어졌지?"
            => "그 사람이 무엇을 잃을까 두려워했는지 생각해 보게. 그게 어떤 행동으로 이어졌지?",
        "앞뒤 사건을 시간 순서로 연결하고 각 행동의 이유를 설명해 보세요." or "시간 순서대로 다시 짚어 보게. 그때 왜 그런 행동을 했는지까지 설명할 수 있어야 하네."
            => "시간 순서대로 다시 짚어 보게. 그때 왜 그런 행동을 했는지까지 설명할 수 있어야 하네.",
        _ => "놓친 증거가 없는지, 결론까지 이어지는 순서를 다시 살펴보게."
    };

    public static string ErrorMessage(UnityWebRequest request)
    {
        if (request.responseCode == 429) return "요청 한도에 도달했습니다. 잠시 후 다시 제출하세요.";
        if (request.responseCode == 409) return "같은 답안을 채점 중입니다. 잠시 후 다시 제출하세요.";
        if (request.responseCode == 502) return "채점 응답을 확인할 수 없습니다. 다시 제출하세요.";
        if (request.responseCode == 504) return "채점 시간이 초과됐습니다. 다시 제출하세요.";
        if (request.responseCode == 503) return "채점 서버 또는 API 설정을 확인한 뒤 다시 제출하세요.";
        if (request.responseCode == 413 || request.responseCode == 422)
            return "채점 서버에서 답안이나 사건 설정을 확인할 수 없습니다.";
        return "채점 서버에 연결할 수 없습니다. 잠시 후 다시 제출하세요.";
    }
}
