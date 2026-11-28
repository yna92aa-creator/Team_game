using UnityEngine;

static class GameFonts
{
    static Font korean;

    public static Font Korean => korean != null
        ? korean
        : korean = Resources.Load<Font>("Fonts/NotoSansKR-Regular");
}
