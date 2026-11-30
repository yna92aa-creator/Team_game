using System.Linq;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

[TrackColor(.58f, .33f, .17f)]
[TrackClipType(typeof(OpeningBeatClip))]
[TrackBindingType(typeof(OpeningSequence))]
public sealed class OpeningTrack : TrackAsset
{
    public override Playable CreateTrackMixer(PlayableGraph graph, GameObject owner, int inputCount)
    {
        var playable = ScriptPlayable<OpeningMixer>.Create(graph, inputCount);
        playable.GetBehaviour().clips = GetClips().OrderBy(clip => clip.start).ToArray();
        return playable;
    }

    sealed class OpeningMixer : PlayableBehaviour
    {
        public TimelineClip[] clips;

        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            if (playerData is not OpeningSequence sequence || clips.Length == 0)
                return;

            double time = playable.GetGraph().GetRootPlayable(0).GetTime();
            TimelineClip active = clips[0];
            foreach (var clip in clips)
            {
                if (clip.start > time)
                    break;
                active = clip;
            }

            if (active.asset is OpeningBeatClip beat)
            {
                float progress = Mathf.Clamp01((float)((time - active.start) / active.duration));
                sequence.Apply(beat.stage, progress, time);
            }
        }
    }
}
