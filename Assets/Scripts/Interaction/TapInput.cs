using System;
using UnityEngine;

/// <summary>
/// 화면을 "톡" 짧게 누른 것(탭)을 알려 주는 중앙 이벤트.
/// 조이스틱 영역과 시점 영역 모두 탭이면 여기로 보냅니다.
/// </summary>
public static class TapInput
{
    /// <summary>탭한 화면 좌표(픽셀)</summary>
    public static event Action<Vector2> Tapped;

    /// <summary>이 시간(초) 안에 손을 떼야 탭으로 인정</summary>
    public const float MaxDuration = 0.35f;
    /// <summary>화면 높이 1080 기준, 이 거리(픽셀) 이상 움직이면 드래그로 봄</summary>
    public const float MaxMove = 25f;

    public static bool IsTap(Vector2 downPos, Vector2 upPos, float downTime)
    {
        float moveLimit = MaxMove * Screen.height / 1080f;
        return Time.unscaledTime - downTime <= MaxDuration && (upPos - downPos).magnitude <= moveLimit;
    }

    public static void Raise(Vector2 screenPos) => Tapped?.Invoke(screenPos);
}
