using System.Collections.Generic;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

public static class AICausalEvaluator
{
    public static UnityWebRequest Create(string endpoint, PlayerAnswer answer, int timeout) =>
        CreateJsonRequest(endpoint, JObject.FromObject(answer), timeout);

    public static UnityWebRequest CreateQuiz(string endpoint, string caseId, IReadOnlyDictionary<int, string> answers, int timeout)
    {
        var items = new JArray();
        foreach (var answer in answers)
            items.Add(new JObject { ["id"] = answer.Key, ["answer"] = answer.Value });
        return CreateJsonRequest(endpoint, new JObject
        {
            ["caseId"] = caseId,
            ["mode"] = "quiz",
            ["answers"] = items,
        }, timeout);
    }

    static UnityWebRequest CreateJsonRequest(string endpoint, JObject payload, int timeout)
    {
        var request = new UnityWebRequest(endpoint, UnityWebRequest.kHttpVerbPOST);
        request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(payload.ToString(Formatting.None)));
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/json");
        request.timeout = timeout;
        return request;
    }

    public static Dictionary<int, bool> ParseQuiz(string json, IReadOnlyDictionary<int, string> requested,
        bool allowRadioPartialCredit, out bool radioPartialCredit)
    {
        var root = JObject.Parse(json, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
        radioPartialCredit = false;
        if (root.Count != 1 || root["verdicts"] is not JArray verdicts || verdicts.Count != requested.Count)
            return null;

        var correct = new Dictionary<int, bool>();
        foreach (var verdict in verdicts)
        {
            if (verdict is not JObject item
                || item["id"]?.Type != JTokenType.Integer
                || !int.TryParse(item["id"].ToString(), out int id) || !requested.ContainsKey(id)
                || correct.ContainsKey(id) || item["correct"]?.Type != JTokenType.Boolean)
                return null;
            bool isCorrect = (bool)item["correct"];
            var partial = item["partial"];
            if (item.Count != (partial == null ? 2 : 3)
                || (partial != null && (!allowRadioPartialCredit || id != DeductionQuiz.RadioListenerQuestionIndex + 2
                    || isCorrect || partial.Type != JTokenType.Boolean || !(bool)partial)))
                return null;
            radioPartialCredit |= partial != null;
            correct.Add(id, isCorrect);
        }
        return correct;
    }

    public static CausalEvaluationResult Parse(string json)
    {
        var root = JObject.Parse(json, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
        if (root["criteria"] is not JArray criteria
            || criteria.Any(x => x is not JObject item || item["id"]?.Type != JTokenType.String
                || item["score"]?.Type != JTokenType.Integer))
            return null;
        return root.ToObject<CausalEvaluationResult>();
    }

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
