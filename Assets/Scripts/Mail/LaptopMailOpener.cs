using UnityEngine;

/// <summary>
/// 노트북을 탭하면 메일관리시스템 화면을 엽니다.
/// 노트북(콜라이더가 있는 오브젝트)에 붙여 주세요.
/// </summary>
public class LaptopMailOpener : MonoBehaviour, IInteractable
{
    [Tooltip("비워 두면 씬에 있는 MailApp을 자동으로 찾습니다")]
    [SerializeField] MailApp mailApp;
    internal MailApp App => mailApp != null ? mailApp : MailApp.Instance;

    public void Interact()
    {
        var app = App;
        if (app != null) app.Open();
    }
}
