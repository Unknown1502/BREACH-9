using System;
using UnityEngine;

namespace Breach.Feedback
{
    // Lets gameplay request a cue without holding a FeedbackManager reference.
    public static class Sfx
    {
        public static event Action<AudioCue> Requested;

        // Where the cue being raised comes from; null for sounds the player makes or the UI.
        public static Vector3? Position { get; private set; }

        public static void Play(AudioCue cue)
        {
            Action<AudioCue> handler = Requested;
            if (handler != null)
            {
                handler(cue);
            }
        }

        public static void PlayAt(AudioCue cue, Vector3 position)
        {
            Position = position;
            Play(cue);
            Position = null;
        }
    }
}
