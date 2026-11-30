using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Radio Crime Scene/Whiteboard Layout")]
public sealed class WritersWhiteboardLayout : ScriptableObject
{
    public enum Paper { LooseSheet, Notebook, StickyNote }
    public enum Fastener { Tape, Pin }

    [Serializable]
    public struct Note
    {
        [Tooltip("Top-left position on the board, normalized from 0 to 1.")]
        public Vector2 position;
        [Tooltip("Width and height as fractions of the board.")]
        public Vector2 size;
        public float rotation;
        public Paper paper;
        public Fastener fastener;
        public Color color;
    }

    [SerializeField] Note[] notes;

    internal const float BoardWidth = 980f;
    internal const float BoardHeight = 650f;
    internal Note[] Notes => notes;
    internal static WritersWhiteboardLayout Load() =>
        Resources.Load<WritersWhiteboardLayout>("DocumentData/WritersWhiteboardLayout");
    internal static Font Handwriting =>
        Resources.Load<Font>("Fonts/April16Promise") ?? GameFonts.Korean;
}
