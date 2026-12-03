using System.Runtime.InteropServices;
using UnityEngine;

namespace PetGirlClub
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource))]
    public sealed class AmbientSound : MonoBehaviour
    {
        [SerializeField] string interactionId;
        [Tooltip("Assign a looping clip only after the user approves it.")]
        [SerializeField] AudioClip approvedClip;
        [Tooltip("Optional separate loop for the high setting.")]
        [SerializeField] AudioClip approvedLoudClip;
        [Tooltip("Stereo balance. Negative values favour the left channel.")]
        [SerializeField, Range(-1, 1)] float stereoPan;
        [Tooltip("The approved loops already contain this balance. Leave playback centered to preserve it.")]
        [SerializeField] bool stereoPanBakedIntoClips;
        [Range(0, 1)] public float quiet = .18f;
        [Range(0, 1)] public float loud = .42f;
        [Min(.03f)] public float fadeSeconds = .38f;

        public int Level { get; private set; }
        internal uint OffRevision { get; private set; }
        public float Blend { get; private set; }
        public string InteractionId => interactionId;

        AudioSource voice;
        AudioSource loudVoice;
        float currentVolume;
        float quietMix;
        float loudMix;
        float feedbackUntil;
        Vector2 feedbackPosition;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        static extern void MuxueDispatchLevel(string id, int level);

        [DllImport("__Internal")]
        static extern int MuxueNativeAudioActive();
#endif

        void Awake()
        {
            voice = GetComponent<AudioSource>();
            ConfigureVoice(voice, approvedClip);
            if (approvedLoudClip && approvedLoudClip != approvedClip)
            {
                loudVoice = gameObject.AddComponent<AudioSource>();
                loudVoice.outputAudioMixerGroup = voice.outputAudioMixerGroup;
                loudVoice.dopplerLevel = 0;
                ConfigureVoice(loudVoice, approvedLoudClip);
            }
        }

        public void Cycle(Vector2 screenPosition)
        {
            feedbackPosition = screenPosition;
            feedbackUntil = Time.unscaledTime + 1.4f;
            Cycle();
        }

        public void Cycle()
        {
            if (!isActiveAndEnabled) return;
            Level = (Level + 1) % 3;
            if (Level == 0) OffRevision++;
#if UNITY_WEBGL && !UNITY_EDITOR
            MuxueDispatchLevel(interactionId, Level);
#endif
        }

        void Update()
        {
            float target = Level == 2 ? loud : Level == 1 ? quiet : 0;
            float step = Time.unscaledDeltaTime / Mathf.Max(.03f, fadeSeconds);
            currentVolume = Mathf.MoveTowards(currentVolume, target, Mathf.Max(.01f, loud) * step);
            Blend = loud > 0 ? Mathf.Clamp01(currentVolume / loud) : 0;

#if UNITY_WEBGL && !UNITY_EDITOR
            if (MuxueNativeAudioActive() != 0)
            {
                StopVoice(voice);
                if (loudVoice) StopVoice(loudVoice);
                return;
            }
#endif
            if (loudVoice)
            {
                quietMix = Mathf.MoveTowards(quietMix, Level == 1 ? 1 : 0, step);
                loudMix = Mathf.MoveTowards(loudMix, Level == 2 ? 1 : 0, step);
                UpdateVoice(voice, approvedClip, quiet * Mathf.SmoothStep(0, 1, quietMix));
                UpdateVoice(loudVoice, approvedLoudClip, loud * Mathf.SmoothStep(0, 1, loudMix));
            }
            else
            {
                UpdateVoice(voice, approvedClip, currentVolume);
            }
        }

        void ConfigureVoice(AudioSource source, AudioClip clip)
        {
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0;
            source.panStereo = stereoPanBakedIntoClips ? 0 : stereoPan;
            StopVoice(source);
            source.clip = clip;
        }

        static void UpdateVoice(AudioSource source, AudioClip clip, float volume)
        {
            if (source.clip != clip)
            {
                StopVoice(source);
                source.clip = clip;
            }
            if (!clip || volume <= 0)
            {
                StopVoice(source);
                return;
            }
            source.volume = volume;
            if (!source.isPlaying) source.Play();
        }

        static void StopVoice(AudioSource source)
        {
            source.volume = 0;
            if (source.isPlaying) source.Stop();
        }

        void OnDisable()
        {
            if (voice) StopVoice(voice);
            if (loudVoice) StopVoice(loudVoice);
            if (Level != 0) OffRevision++;
            Level = 0;
            Blend = 0;
            currentVolume = 0;
            quietMix = 0;
            loudMix = 0;
            feedbackUntil = 0;
        }

        void OnGUI()
        {
            if (Time.unscaledTime >= feedbackUntil) return;

            float x = Mathf.Clamp(feedbackPosition.x - 17, 5, Screen.width - 42);
            float y = Mathf.Clamp(Screen.height - feedbackPosition.y - 25, 5, Screen.height - 14);
            Color previous = GUI.color;
            GUI.color = new Color(.10f, .08f, .07f, .88f);
            GUI.DrawTexture(new Rect(x - 5, y - 4, 44, 14), Texture2D.whiteTexture);
            for (int i = 0; i < 3; i++)
            {
                GUI.color = i == Level ? new Color(1, .85f, .64f) : new Color(.44f, .40f, .36f);
                GUI.DrawTexture(new Rect(x + 12 * i, y, 9, 5), Texture2D.whiteTexture);
            }
            GUI.color = previous;
        }
    }
}
