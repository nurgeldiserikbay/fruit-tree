using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace FruitTree
{
    /// <summary>
    /// The game's own background music: a quiet piano that the game composes as
    /// it plays (see <see cref="PianoComposer"/>). Keys are rendered once, off
    /// the main thread; notes are then placed on the audio clock a moment ahead,
    /// so the timing never depends on the frame rate. Evening and night make it
    /// lower and sparser, rain a little sparser, and each tree has its own mood.
    /// </summary>
    public sealed class PianoMusic : MonoBehaviour
    {
        private const int VoiceCount = 16;
        private const double ScheduleAhead = .25, ComposeAhead = 1.0, StartDelay = .4;
        private const float Loudness = .85f, FadeSeconds = .8f;
        private const int ClipsPerFrame = 4;

        private struct Queued
        {
            public double Time;
            public PianoNote Note;
        }

        private readonly Dictionary<int, AudioClip> clips = new Dictionary<int, AudioClip>();
        private readonly List<PianoNote> bar = new List<PianoNote>();
        private readonly List<Queued> queue = new List<Queued>();
        private AudioSource[] voices;
        private double[] voiceStart, voiceEnd;
        private float[] voiceVelocity;
        private Task<float[][]> rendering;
        private float[][] rendered;
        private int clipsMade;
        private PianoComposer composer;
        private WeatherController weather;
        private float nextWorldLook;
        private double composedUntil = -1;
        private float fade;
        private float softness = 1f;
        private readonly System.Random random = new System.Random();

        /// <summary>True once every key is rendered and the piano can play.</summary>
        public bool Ready => voices != null && clipsMade == PianoComposer.AllNotes.Length;
        /// <summary>Whether the piano should be heard (music on, no recorded track playing).</summary>
        public bool Playing { get; set; } = true;
        /// <summary>The player's music level.</summary>
        public float Level { get; set; } = 1f;
        public int Mood => composer.Mood;
        public int NotesStarted { get; private set; }

        private void Awake()
        {
            composer = new PianoComposer(Environment.TickCount);
            voices = new AudioSource[VoiceCount];
            voiceStart = new double[VoiceCount];
            voiceEnd = new double[VoiceCount];
            voiceVelocity = new float[VoiceCount];
            for (int i = 0; i < VoiceCount; i++)
            {
                AudioSource voice = gameObject.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.loop = false;
                voice.spatialBlend = 0f;
                voice.priority = 160; // the game's own sounds come first
                voices[i] = voice;
            }
            int[] keys = PianoComposer.AllNotes;
            rendering = Task.Run(() =>
            {
                var sounds = new float[keys.Length][];
                for (int i = 0; i < keys.Length; i++) sounds[i] = PianoVoice.Render(keys[i]);
                return sounds;
            });
        }

        /// <summary>Each tree has its own chords and pace; changes at the next chord.</summary>
        public void SetMood(int tree) => composer.SetMood(tree);

        private void Update()
        {
            if (!Ready && !FinishKeys()) return;
            double now = AudioSettings.dspTime;
            fade = Mathf.MoveTowards(fade, Playing ? 1f : 0f, Time.unscaledDeltaTime / FadeSeconds);
            LookAtWorld();
            ApplyVolumes();

            if (AudioListener.pause)
            {
                // Paused: ringing notes wait with everything else; nothing new starts.
                CancelUnstarted(now);
                queue.Clear();
                composedUntil = -1;
                return;
            }
            if (!Playing)
            {
                if (fade <= 0f) StopAll();
                queue.Clear();
                composedUntil = -1;
                return;
            }
            // First start, or back after a pause or a long hitch: pick up from now.
            if (composedUntil < now)
            {
                queue.Clear();
                composedUntil = now + StartDelay;
            }
            while (composedUntil < now + ComposeAhead) ComposeBar();
            ScheduleDue(now);
        }

        private bool FinishKeys()
        {
            if (rendered == null)
            {
                if (rendering == null || !rendering.IsCompleted) return false;
                if (rendering.IsFaulted || rendering.IsCanceled)
                {
                    Debug.LogWarning("Fruit Tree piano could not be prepared: " + rendering.Exception);
                    enabled = false;
                    return false;
                }
                rendered = rendering.Result;
                rendering = null;
            }
            // A few keys a frame, so preparing them never shows as a stutter.
            int[] keys = PianoComposer.AllNotes;
            for (int made = 0; made < ClipsPerFrame && clipsMade < keys.Length; made++, clipsMade++)
            {
                float[] data = rendered[clipsMade];
                AudioClip clip = AudioClip.Create("Piano " + keys[clipsMade], data.Length, 1,
                    PianoVoice.SampleRate, false);
                clip.SetData(data, 0);
                clips[keys[clipsMade]] = clip;
                rendered[clipsMade] = null;
            }
            if (clipsMade < keys.Length) return false;
            rendered = null;
            return true;
        }

        private void LookAtWorld()
        {
            if (Time.unscaledTime < nextWorldLook) return;
            nextWorldLook = Time.unscaledTime + 2f;
            if (weather == null) weather = FindAnyObjectByType<WeatherController>();
            bool rain = weather != null &&
                (weather.Current == WeatherKind.Rain || weather.Current == WeatherKind.Storm);
            float night = PianoComposer.NightFor(DayCycle.NowHour);
            composer.Night = night;
            composer.Rain = rain;
            softness = (1f - .15f * night) * (rain ? .85f : 1f);
        }

        private void ComposeBar()
        {
            double secondsPerBeat = composer.NextBar(bar);
            foreach (PianoNote note in bar)
                queue.Add(new Queued { Time = composedUntil + note.Beat * secondsPerBeat, Note = note });
            composedUntil += PianoComposer.BeatsPerBar * secondsPerBeat;
        }

        private void ScheduleDue(double now)
        {
            int due = 0;
            while (due < queue.Count && queue[due].Time <= now + ScheduleAhead)
            {
                Queued next = queue[due++];
                // A note missed by a long stall is skipped rather than played late.
                if (next.Time < now - .1) continue;
                Play(next.Note, Math.Max(next.Time, now + .02), now);
            }
            if (due > 0) queue.RemoveRange(0, due);
        }

        private void Play(PianoNote note, double at, double now)
        {
            if (!clips.TryGetValue(note.Midi, out AudioClip clip)) return;
            int voice = FreeVoice(now);
            AudioSource source = voices[voice];
            source.Stop();
            source.clip = clip;
            // As if sitting at the keyboard: low keys a little left, high a little right.
            float pan = Mathf.Clamp((note.Midi - 62) / 30f, -.35f, .35f) +
                ((float)random.NextDouble() - .5f) * .1f;
            source.panStereo = pan;
            voiceVelocity[voice] = note.Velocity;
            voiceStart[voice] = at;
            voiceEnd[voice] = at + clip.length;
            source.volume = Volume(voice);
            source.PlayScheduled(at);
            NotesStarted++;
        }

        private int FreeVoice(double now)
        {
            int oldest = 0;
            for (int i = 0; i < VoiceCount; i++)
            {
                if (voiceEnd[i] <= now) return i;
                if (voiceEnd[i] < voiceEnd[oldest]) oldest = i;
            }
            return oldest; // all ringing: the one nearest its end makes way
        }

        private float Volume(int voice) => voiceVelocity[voice] * Loudness * Level * fade * softness;

        private void ApplyVolumes()
        {
            for (int i = 0; i < VoiceCount; i++)
                if (voiceEnd[i] > 0) voices[i].volume = Volume(i);
        }

        private void CancelUnstarted(double now)
        {
            for (int i = 0; i < VoiceCount; i++)
                if (voiceStart[i] > now)
                {
                    voices[i].Stop();
                    voiceStart[i] = voiceEnd[i] = 0;
                }
        }

        private void StopAll()
        {
            for (int i = 0; i < VoiceCount; i++)
                if (voiceEnd[i] > 0)
                {
                    voices[i].Stop();
                    voiceStart[i] = voiceEnd[i] = 0;
                }
        }

        private void OnDestroy()
        {
            foreach (AudioClip clip in clips.Values)
            {
                if (clip == null) continue;
                if (Application.isPlaying) Destroy(clip);
                else DestroyImmediate(clip);
            }
            clips.Clear();
        }
    }
}
