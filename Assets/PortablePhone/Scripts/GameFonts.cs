using UnityEngine;

namespace PortablePhone
{

static class GameFonts
{
    static Font korean;

    public static Font Korean => korean != null
        ? korean
        : korean = Resources.Load<Font>("PortablePhoneFonts/NotoSansKR-Regular");
}

}
