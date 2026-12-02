using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.SceneManagement;

// 출입문 옆 RFID 출입 리더기에 꽂힌 관리용 USB. 클릭(탭)하면 USB 를 챙긴다.
// 꽂은 USB 는 연결한 PC 작업 표시줄에 '이동식 디스크' 로 나타난다 (PCMessageUI.Usb.cs).
// Play 를 누르면 아래 표의 리더기 이름(Blender 오브젝트 이름)으로 찾아 자동으로 붙는다.
//  - 리더기 자식 중 이름에 USB 가 들어간 것이 있으면 그 부분만 클릭 대상 → 챙기면 숨긴다
//  - 없으면 리더기 전체가 클릭 대상 → 챙겨도 리더기는 그대로 두고 더 이상 클릭되지 않는다
// 클릭 처리는 FirstPersonDetective.Interact 가 한다.
public class RFIDUsbTarget : MonoBehaviour
{
    public class Reader
    {
        public readonly string objectName;   // 리더기 Blender 오브젝트 이름
        public readonly string place;        // 안내 문구에 쓰는 장소 이름
        public readonly string drive;        // PC 에서 보이는 드라이브 이름
        public readonly string fileName;     // 메모장 제목 막대에 보이는 파일 이름 (드라이브:\RFID\ 아래)
        public readonly string json;         // 출입 기록 JSON (Resources 기준 경로, 확장자 없이)

        public Reader(string objectName, string place, string drive, string fileName, string json)
        {
            this.objectName = objectName; this.place = place; this.drive = drive;
            this.fileName = fileName; this.json = json;
        }

        public string PickupMessage => $"{place} 출입 리더기의 USB 를 챙겼다.";
        public string DiskLabel => $"이동식 디스크 ({drive})";
        public string WindowTitle => $"{drive}\\RFID\\{fileName} - 메모장";
    }

    // 리더기 표. 리더기를 더 만들면 여기에 한 줄 추가한다. (작업 표시줄에는 이 표의 순서대로 나온다)
    public static readonly Reader[] Readers =
    {
        //          리더기 오브젝트 이름        장소        드라이브  파일 이름                    JSON (Assets/Documents/Resources/ 아래)
        new Reader("RFID_Reader_ROOT",        "작가실",   "E:",     "WRITERS_7F_20261124.csv", "DocumentData/RFID_Writers"),
        new Reader("RFID_Reader_ROOT.001", "라디오룸", "F:",     "STUDIO_20261124.csv",     "DocumentData/RFID_Studio"),
    };

    // 챙긴 USB는 한 PC에 연결돼 있거나 플레이어가 들고 있다.
    static readonly HashSet<int> taken = new HashSet<int>();
    static readonly Dictionary<int, PCClickTarget> plugged = new Dictionary<int, PCClickTarget>();
    static bool reported;

    public static bool IsTaken(int readerIndex) => taken.Contains(readerIndex);
    public static bool IsPluggedIn(int readerIndex, PCClickTarget computer) =>
        computer != null && plugged.TryGetValue(readerIndex, out var owner) && owner == computer;

    static bool IsCarried(int readerIndex) =>
        !plugged.TryGetValue(readerIndex, out var owner) || owner == null;

    public static bool HasCarriedUsb
    {
        get
        {
            foreach (int index in taken)
                if (IsCarried(index)) return true;
            return false;
        }
    }

    public static int PlugCarriedUsb(PCClickTarget computer)
    {
        int count = 0;
        foreach (int index in taken)
        {
            if (!IsCarried(index)) continue;
            plugged[index] = computer;
            count++;
        }
        return count;
    }

    public static bool Eject(int readerIndex, PCClickTarget computer) =>
        IsPluggedIn(readerIndex, computer) && plugged.Remove(readerIndex);

    // Domain Reload 가 꺼진 프로젝트라 Play 시작마다 static 값을 초기화한다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        taken.Clear();
        plugged.Clear();
        reported = false;
    }

    [Tooltip("Readers 표의 순번")]
    public int readerIndex;
    [Tooltip("true 면 USB 부분만 따로 있는 것 → 챙기면 숨긴다. false 면 리더기 전체가 클릭 대상")]
    public bool isUsbPart;

    static readonly Regex Spaces = new Regex(@"\s+");
    static string Clean(string s) => Spaces.Replace(s.Normalize(NormalizationForm.FormC), " ").Trim();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        AutoAttach();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => AutoAttach();

    static void AutoAttach()
    {
        var found = new List<string>();
        var matched = new HashSet<int>();
        bool allLoaded = true;
        for (int s = 0; s < SceneManager.sceneCount; s++)
        {
            var scene = SceneManager.GetSceneAt(s);
            if (!scene.isLoaded) { allLoaded = false; continue; }
            foreach (var root in scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                // 이름이 정확히 같은 것만 (작가실 리더기를 복사한 'RFID_Reader_ROOT.001' 을 작가실 것으로 잘못 잡지 않도록)
                int index = System.Array.FindIndex(Readers, r => r.objectName == Clean(t.name));
                if (index < 0 || IsTaken(index)) continue;

                Transform usb = FindUsbPart(t);
                var targetTf = usb != null ? usb : t;
                var target = targetTf.GetComponent<RFIDUsbTarget>();
                if (target == null) target = targetTf.gameObject.AddComponent<RFIDUsbTarget>();
                target.readerIndex = index;
                target.isUsbPart = usb != null;
                found.Add(usb != null ? $"{t.name}/{usb.name}" : $"{t.name} (USB 부분 없음 → 리더기 전체)");
                matched.Add(index);
            }
        }
        if (reported || (!allLoaded && matched.Count < Readers.Length)) return;
        reported = true;
        var missing = new List<string>();
        for (int i = 0; i < Readers.Length; i++)
            if (!matched.Contains(i)) missing.Add(Readers[i].objectName);
        if (missing.Count == 0)
            Debug.Log($"[RFID] 리더기 USB {found.Count}개를 연결했습니다: {string.Join(", ", found)}");
        else
            Debug.LogWarning($"[RFID] 씬에서 리더기를 찾지 못했습니다: {string.Join(", ", missing)}. " +
                             (found.Count > 0 ? $"연결된 것: {string.Join(", ", found)}" : "연결된 리더기 없음"));
    }

    // 리더기 아래에서 이름에 USB 가 들어간 부분 (가장 위쪽 것)
    static Transform FindUsbPart(Transform reader)
    {
        foreach (var c in reader.GetComponentsInChildren<Transform>(true))
            if (c != reader && c.name.IndexOf("USB", System.StringComparison.OrdinalIgnoreCase) >= 0) return c;
        return null;
    }

    void Start()
    {
        // 조준(레이캐스트)에 맞도록 콜라이더가 없는 메시에 붙인다 (FirstPersonDetective 가 이미 붙였으면 그대로)
        foreach (var mr in GetComponentsInChildren<MeshRenderer>(true))
            if (mr.GetComponent<Collider>() == null) mr.gameObject.AddComponent<BoxCollider>();
    }

    public Reader Info => Readers[readerIndex];

    // USB 를 챙긴다 (마우스 클릭·터치 탭 모두 FirstPersonDetective.Interact 가 부름)
    public void PickUp()
    {
        if (IsTaken(readerIndex)) return;
        FirstPersonDetective.PlayInteractionSound("ItemPickup");
        taken.Add(readerIndex);
        DetectiveNotebook.Record("rfid:" + readerIndex, $"{Info.place} 출입 기록 USB",
            $"{Info.place} 출입 리더기에서 회수한 USB.\n파일 이름  {Info.fileName}");
        RFIDUsbNotice.Show(Info.PickupMessage);
        if (isUsbPart) gameObject.SetActive(false);   // 리더기에서 USB 가 사라진다
        else Destroy(this);                           // USB 부분이 따로 없으면 리더기는 두고 클릭만 막는다
    }
}
