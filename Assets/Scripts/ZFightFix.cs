using UnityEngine;

/// <summary>
/// 두 면이 정확히 같은 자리에 겹쳐서 번쩍거리는 현상(Z-fighting)을 없앱니다.
/// 지정한 재질을 쓰는 면만 그 면의 뒤쪽으로 아주 조금(기본 1.5mm) 밀어 넣어,
/// 겹치는 곳에서는 앞쪽 면(예: 문틀)이 항상 보이게 합니다.
/// 게임이 시작될 때 메시 복사본에만 적용하므로 원본 모델 파일은 바뀌지 않고,
/// 맵 파일을 새로 바꿔 넣어도 그대로 동작합니다.
/// </summary>
public class ZFightFix : MonoBehaviour
{
    [Tooltip("뒤로 밀어 넣을 재질 이름 (앞부분만 같아도 됨)")]
    [SerializeField] string[] pushBackMaterials = { "Door_Reveal" };
    [Tooltip("밀어 넣을 거리 (m). 눈에 안 보일 만큼 작게")]
    [SerializeField] float distance = 0.0015f;

    void Awake()
    {
        foreach (var mr in GetComponentsInChildren<MeshRenderer>(true))
        {
            var mf = mr.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;

            var mats = mr.sharedMaterials;
            bool any = false;
            for (int s = 0; s < mats.Length; s++) if (Matches(mats[s])) any = true;
            if (!any) continue;

            var mesh = Instantiate(mf.sharedMesh);
            mesh.name = mf.sharedMesh.name + " (겹침 보정)";
            var verts = mesh.vertices;
            var normals = mesh.normals;
            var moved = new bool[verts.Length];
            // 물건 크기(예: 블렌더에서 100배)와 상관없이 실제 거리로 밀도록 로컬 단위로 바꿈
            var tr = mr.transform;
            int count = Mathf.Min(mats.Length, mesh.subMeshCount);
            for (int s = 0; s < count; s++)
            {
                if (!Matches(mats[s])) continue;
                foreach (int i in mesh.GetIndices(s))
                {
                    if (moved[i] || normals.Length <= i) continue;
                    Vector3 worldN = tr.TransformDirection(normals[i]);
                    Vector3 localPush = tr.InverseTransformVector(worldN * distance);
                    verts[i] -= localPush;   // 면 뒤쪽으로 (실제 거리 distance)
                    moved[i] = true;
                }
            }
            mesh.vertices = verts;
            mesh.RecalculateBounds();
            mf.sharedMesh = mesh;
        }
    }

    bool Matches(Material m)
    {
        if (m == null) return false;
        foreach (var n in pushBackMaterials) if (!string.IsNullOrEmpty(n) && m.name.StartsWith(n)) return true;
        return false;
    }
}
