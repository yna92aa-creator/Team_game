using UnityEngine;

namespace PortablePhone
{

// 새 Input System / 예전 Input Manager 어느 쪽이 켜져 있어도 동작하도록 감싼 입력 도우미
public static class PhoneInput
{
    // 마우스 왼쪽 클릭 또는 화면 터치 (휴대폰)
    public static bool ClickDown()
    {
#if ENABLE_INPUT_SYSTEM
        var touch = UnityEngine.InputSystem.Touchscreen.current;
        if (touch != null && touch.primaryTouch.press.wasPressedThisFrame) return true;
        var mouse = UnityEngine.InputSystem.Mouse.current;
        if (mouse != null) return mouse.leftButton.wasPressedThisFrame;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetMouseButtonDown(0);
#else
        return false;
#endif
    }

    public static bool EscDown()
    {
#if ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null) return kb.escapeKey.wasPressedThisFrame;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.Escape);
#else
        return false;
#endif
    }
}

}
