using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

public sealed class OpeningBeatClip : PlayableAsset, ITimelineClipAsset
{
    [Min(0)] public int stage;

    public ClipCaps clipCaps => ClipCaps.None;

    public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        => Playable.Create(graph);
}
