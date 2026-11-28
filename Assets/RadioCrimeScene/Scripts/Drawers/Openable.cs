using UnityEngine;

/// <summary>
/// 클릭해서 열고 닫을 수 있는 모든 것(서랍, 여닫이 문)의 공통 부모.
/// FirstPersonDetective 는 조준점이 가리키는 Openable 을 Toggle 한다.
/// </summary>
public abstract class Openable : MonoBehaviour
{
    public bool isOpen;

    /// <summary>콘솔 로그/목록에 표시할 종류 이름 (예: "서랍", "여닫이 문")</summary>
    public abstract string KindName { get; }

    public abstract void Toggle();
}
