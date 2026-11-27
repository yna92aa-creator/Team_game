/// <summary>
/// 화면을 탭해서 상호작용할 수 있는 물건(서랍, 문 등)이 구현합니다.
/// 콜라이더가 있는 오브젝트 또는 그 부모에 붙이면 됩니다.
/// </summary>
public interface IInteractable
{
    void Interact();
}
