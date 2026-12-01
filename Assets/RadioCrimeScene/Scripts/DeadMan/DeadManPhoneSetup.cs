using System.Collections;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 피해자 서도윤의 휴대폰(Blender 오브젝트 deadmanphone)에 휴대폰 화면 기능을 붙인다. 씬에 따로 놓을 것은 없다.
/// 누르면 기존 휴대폰 화면(PhoneUI)이 Resources/PhoneData/DeadMan_PhoneMessages.json 내용으로 열린다.
/// 이름은 대소문자·띄어쓰기·'.001' 을 무시하고 찾는다 (deadmanphone, DeadManPhone, deadmanphone.001 모두 됨).
/// 오브젝트의 위치·크기·회전·재질은 바꾸지 않는다.
/// </summary>
public class DeadManPhoneSetup : MonoBehaviour
{
    public const string ObjectName = "deadmanphone";
    public const string PhoneData = "PhoneData/DeadMan";   // Resources/PhoneData/DeadMan_PhoneMessages.json
    internal static PhoneClickTarget Target { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        var go = new GameObject("[DeadManPhoneSetup]");
        DontDestroyOnLoad(go);
        go.AddComponent<DeadManPhoneSetup>();
    }

    Coroutine routine;

    void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
    void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;
    void Start() => Restart();
    void OnSceneLoaded(Scene s, LoadSceneMode m) => Restart();

    // Start 와 sceneLoaded 가 겹쳐도 한 번만 돌게
    void Restart()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
        Target = null;
        if (!SceneManager.GetSceneByPath(FirstPersonDetective.RadioScenePath).isLoaded) return;
        routine = StartCoroutine(SetupWhenReady());
    }

    // DrawerAutoSetup(서랍)과 FirstPersonDetective(콜라이더)가 먼저 세팅되도록 몇 프레임 기다린다
    IEnumerator SetupWhenReady()
    {
        for (int i = 0; i < 3; i++) yield return null;
        routine = null;
        Setup();
    }

    static readonly Regex Spaces = new Regex(@"\s+");

    // 비교용 이름: 한글 조합 통일, 공백 제거, 소문자, 끝의 .001 제거
    static string Key(string s)
    {
        s = Spaces.Replace(s.Normalize(NormalizationForm.FormC), "").ToLowerInvariant();
        int dot = s.LastIndexOf('.');
        if (dot > 0 && int.TryParse(s.Substring(dot + 1), out _)) s = s.Substring(0, dot);
        return s;
    }

    static void Setup()
    {
        Target = null;
        int count = 0;
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded || scene.path != FirstPersonDetective.RadioScenePath) continue;
            foreach (var root in scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                string key = Key(t.name);
                if (key != ObjectName) continue;
                if (t.parent != null && Key(t.parent.name) == key) continue;

                var target = t.GetComponent<PhoneClickTarget>();
                if (target == null) target = t.gameObject.AddComponent<PhoneClickTarget>();
                target.UseContentResource(PhoneData);
                Target = target;
                AddPhoneHitboxes(t);

                // 서랍 안이면 서랍이 열렸을 때만 눌리게
                if (t.parent != null && t.parent.GetComponentInParent<Openable>() != null &&
                    t.GetComponent<ClickableWhenOpen>() == null)
                    t.gameObject.AddComponent<ClickableWhenOpen>();

                count++;
                Debug.Log($"[Phone] 휴대폰 '{t.name}' 준비 완료 (내용: Resources/{PhoneData}_PhoneMessages.json)", t);
            }
        }
        if (count == 0)
            Debug.LogWarning("[Phone] 조사할 휴대폰 오브젝트를 찾지 못했습니다.");
    }

    static void AddPhoneHitboxes(Transform phone)
    {
        const float minimumThickness = .025f;
        var meshes = phone.GetComponentsInChildren<MeshFilter>(true);
        foreach (var filter in meshes)
        {
            if (!filter.sharedMesh || filter.GetComponent<BoxCollider>() != null)
                continue;

            // The imported phone mesh is nearly flat, so give its click target a little depth.
            Bounds bounds = filter.sharedMesh.bounds;
            Vector3 scale = filter.transform.lossyScale;
            var box = filter.gameObject.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = Vector3.Max(bounds.size, new Vector3(
                minimumThickness / Mathf.Max(Mathf.Abs(scale.x), .0001f),
                minimumThickness / Mathf.Max(Mathf.Abs(scale.y), .0001f),
                minimumThickness / Mathf.Max(Mathf.Abs(scale.z), .0001f)));
        }
    }
}
