using System;
using TMPro;
using UnityEngine.EventSystems;

// TMP 입력칸이 한글 조합 중 지우기·선택 덮어쓰기에서 글자 정보가 안 맞아 예외를 내는 문제 방지
public class SafeInputField : TMP_InputField
{
    public override void OnUpdateSelected(BaseEventData eventData)
    {
        if (textComponent != null) textComponent.ForceMeshUpdate();
        try { base.OnUpdateSelected(eventData); }
        catch (ArgumentOutOfRangeException) { if (textComponent != null) textComponent.ForceMeshUpdate(); }
    }
}
