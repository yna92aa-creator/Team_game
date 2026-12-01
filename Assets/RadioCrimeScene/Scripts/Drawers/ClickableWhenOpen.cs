using UnityEngine;

/// <summary>
/// 서랍 속 물건(예: 휴대폰)에 붙인다. 부모 서랍이 충분히 열렸을 때만 이 물건의 콜라이더를 켠다.
/// 서랍이 닫혀 있을 때 서랍 앞판을 눌렀는데 안쪽 물건이 대신 클릭되는 것을 막는다.
/// </summary>
public class ClickableWhenOpen : MonoBehaviour
{
    Openable _owner;
    Collider[] _colliders;
    Vector3 _closedLocalPos;

    [Tooltip("서랍이 열림 거리의 이 비율 이상 빠져나왔을 때부터 클릭 가능")]
    public float openFraction = 0.6f;

    public void Bind(Openable owner)
    {
        _owner = owner;
        _colliders = GetComponentsInChildren<Collider>();
        _closedLocalPos = owner.transform.localPosition;
        Apply();
    }

    void Start()
    {
        if (_owner == null && transform.parent != null)
            _owner = transform.parent.GetComponentInParent<Openable>();
        if (_colliders == null || _colliders.Length == 0)
            _colliders = GetComponents<Collider>();
        if (_owner != null) _closedLocalPos = _owner.transform.localPosition;
        Apply();
    }

    void LateUpdate() => Apply();

    void Apply()
    {
        bool on = _owner == null || IsOpenEnough();
        foreach (var c in _colliders)
            if (c != null && c.enabled != on) c.enabled = on;
    }

    bool IsOpenEnough()
    {
        if (!_owner.isOpen) return false;
        if (_owner is DrawerToggle drawer)
        {
            float moved = Vector3.Distance(_owner.transform.localPosition, _closedLocalPos);
            float full = drawer.transform.parent != null
                ? drawer.transform.parent.InverseTransformVector(drawer.openDirection.normalized * drawer.openDistance).magnitude
                : drawer.openDistance;
            return moved >= full * openFraction;
        }
        return true;
    }
}
