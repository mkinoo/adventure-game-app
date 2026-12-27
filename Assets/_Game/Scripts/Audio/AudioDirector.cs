using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace VerdantRelics
{
    /// <summary>
    /// Headless-floor audio: no AudioMixer asset (mixer authoring needs the Editor UI), so every
    /// source multiplies through one static gain layer that the settings sliders bind to.
    /// Upgrade path: create a mixer (Master → Music, SFX, Ambient), expose MusicVol / SFXVol and
    /// route these sources into its groups.
    /// </summary>
    public static class AudioGain
    {
        const string MusicKey = "vr.music", SfxKey = "vr.sfx";
        public static float Music { get => PlayerPrefs.GetFloat(MusicKey, 0.8f); set => PlayerPrefs.SetFloat(MusicKey, Mathf.Clamp01(value)); }
        public static float Sfx { get => PlayerPrefs.GetFloat(SfxKey, 0.9f); set => PlayerPrefs.SetFloat(SfxKey, Mathf.Clamp01(value)); }
    }

    [AutoStaticsCleanup] // statics reset on entering Play mode, even without a domain reload
    public partial class AudioDirector : MonoBehaviour
    {
        public static AudioDirector Instance { get; private set; }

        [Header("Levels")]
        public float musicLevel = 0.42f;
        public float ambientLevel = 0.5f;
        public float sfxLevel = 0.9f;

        AudioSource _music, _ambient;
        AudioSource[] _sfx;
        int _next;
        float _duck = 1f, _musicFade;

        public AudioSource MusicSource => _music;

        public void Build()
        {
            Instance = this;
            _music = NewSource("Music", true);
            _music.clip = Synth.Music;
            _ambient = NewSource("Ambient", true);
            _ambient.clip = Synth.Ambient;
            _sfx = new AudioSource[10];
            for (int i = 0; i < _sfx.Length; i++) _sfx[i] = NewSource("Sfx" + i, false);
            _ambient.Play();
            _music.Play();
        }

        AudioSource NewSource(string n, bool loop)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.loop = loop;
            s.playOnAwake = false;
            s.spatialBlend = 0f; // 2D game: no spatialization
            s.ignoreListenerPause = true;
            return s;
        }

        public void Play(AudioClip clip, float volume = 1f, float pitchJitter = 0.06f)
        {
            if (clip == null) return;
            var s = _sfx[_next];
            _next = (_next + 1) % _sfx.Length;
            s.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            s.volume = volume * sfxLevel * AudioGain.Sfx;
            s.clip = clip;
            s.Play();
        }

        /// <summary>Pause ducks music by −6 dB.</summary>
        public void SetDucked(bool ducked) => _duck = ducked ? 0.5f : 1f;

        void Update()
        {
            _musicFade = Mathf.MoveTowards(_musicFade, 1f, Time.unscaledDeltaTime / 2f); // fade in on boot
            _music.volume = musicLevel * AudioGain.Music * _duck * _musicFade;
            _ambient.volume = ambientLevel * AudioGain.Sfx * _musicFade;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }
    }
}
