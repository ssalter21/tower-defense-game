using System.Diagnostics;
using UnityEngine;

namespace View
{
    public enum MusicPhase
    {
        Build,
        Watch,
    }

    public sealed class SoundDirector : MonoBehaviour
    {
        public const int MatchVoices = 24;

        public const int InterfaceVoices = 8;

        public const int DefaultMaster = 80;

        public const int DefaultMusic = 60;

        public const int DefaultEffects = 80;

        private const float MusicLevel = 0.5f;

        private const float SeaLevel = 0.55f;

        private const float InterfaceLevel = 0.8f;

        private const float CrossfadeSeconds = 1.6f;

        private const float MusicFadeInSeconds = 4f;

        private static readonly MusicBed[] BedOrder = { MusicBed.Sea, MusicBed.Build, MusicBed.Watch };

        public static SoundDirector Instance { get; private set; }

        private readonly VoicePolicy _policy = new VoicePolicy();

        private AudioClip[][] _clips;

        private readonly AudioClip[] _beds = new AudioClip[3];

        private AudioSource[] _matchSources;

        private Sound[] _matchSounds;

        private float[] _matchEnds;

        private AudioSource[] _interfaceSources;

        private Sound[] _interfaceSounds;

        private float[] _interfaceEnds;

        private AudioSource _build;

        private AudioSource _watch;

        private AudioSource _sea;

        private bool _musicStarted;

        private float _musicFade;

        private float _watchMix;

        private int _nextClip;

        private MatchSounds _match;

        private int _matchGeneration;

        private bool _matchPaused;

        private float _pausedAt;

        private Camera _camera;

        private AudioListener _ownEar;

        private float _masterGain;

        private float _musicGain;

        private float _effectsGain;

        public MusicPhase Phase { get; set; }

        public int Master { get; private set; } = DefaultMaster;

        public int Music { get; private set; } = DefaultMusic;

        public int Effects { get; private set; } = DefaultEffects;

        public int ClipsReady { get; private set; }

        public int MatchVoicesStarted { get; private set; }

        public int MatchVoicesRefused { get; private set; }

        public long MainThreadMilliseconds { get; private set; }

        public VoicePolicy Policy => _policy;

        public float MusicVolume => _build == null ? 0f : _build.volume + _watch.volume;

        public float EffectsBusGain => _masterGain * _effectsGain;

        public float MusicBusGain => _masterGain * _musicGain;

        public int PlayingMatchVoices
        {
            get
            {
                int playing = 0;

                for (int index = 0; index < MatchVoices; index++)
                {
                    if (_matchSounds[index] != Sound.None)
                    {
                        playing++;
                    }
                }

                return playing;
            }
        }

        public static SoundDirector Ensure()
        {
            if (Instance != null)
            {
                return Instance;
            }

            var host = new GameObject("Sound");
            DontDestroyOnLoad(host);

            return host.AddComponent<SoundDirector>();
        }

        public static void Play(Sound sound)
        {
            if (Instance != null)
            {
                Instance.PlayInterface(sound);
            }
        }

        public static void Heard()
        {
            if (Instance != null)
            {
                Instance.FollowListener();
            }
        }

        public static void Attend(MatchSounds sounds)
        {
            if (Instance != null)
            {
                Instance.Follow(sounds);
            }
        }

        public static void Leave(MatchSounds sounds)
        {
            if (Instance != null && Instance._match == sounds)
            {
                Instance.Follow(null);
            }
        }

        public static void Score(MusicPhase phase)
        {
            if (Instance != null)
            {
                Instance.Phase = phase;
            }
        }

        public static float Loudness(int percent) =>
            percent <= 0 ? 0f : Mathf.Pow(10f, (Mathf.Min(percent, 100) - 100) * 0.3f / 20f);

        public void ApplyVolumes(int master, int music, int effects)
        {
            Master = Mathf.Clamp(master, 0, 100);
            Music = Mathf.Clamp(music, 0, 100);
            Effects = Mathf.Clamp(effects, 0, 100);
            _masterGain = Loudness(Master);
            _musicGain = Loudness(Music);
            _effectsGain = Loudness(Effects);
            MixMusic(0f);
        }

        public void ApplyVolumes(LaunchSettings settings) =>
            ApplyVolumes(settings.MasterVolume, settings.MusicVolume, settings.EffectsVolume);

        public void Follow(MatchSounds sounds)
        {
            StopMatchVoices();
            _match = sounds;
            _matchGeneration = sounds == null ? 0 : sounds.Generation;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);

                return;
            }

            Instance = this;
            _clips = new AudioClip[SoundRecipes.Count][];

            for (int sound = 0; sound < SoundRecipes.Count; sound++)
            {
                _clips[sound] = new AudioClip[SoundRecipes.VariantsOf((Sound)sound)];
            }

            _matchSources = Sources("Match", MatchVoices);
            _matchSounds = new Sound[MatchVoices];
            _matchEnds = new float[MatchVoices];
            _interfaceSources = Sources("Interface", InterfaceVoices);
            _interfaceSounds = new Sound[InterfaceVoices];
            _interfaceEnds = new float[InterfaceVoices];
            _build = Loop("Build");
            _watch = Loop("Watch");
            _sea = Loop("Sea");
            _ownEar = gameObject.AddComponent<AudioListener>();
            FollowListener();
            ApplyVolumes(Master, Music, Effects);
            SoundLibrary.Begin();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            foreach (AudioClip[] variants in _clips ?? new AudioClip[0][])
            {
                foreach (AudioClip clip in variants)
                {
                    if (clip != null)
                    {
                        Destroy(clip);
                    }
                }
            }

            foreach (AudioClip bed in _beds)
            {
                if (bed != null)
                {
                    Destroy(bed);
                }
            }
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!Application.isBatchMode)
            {
                AudioListener.volume = focused ? 1f : 0f;
            }
        }

        private AudioSource[] Sources(string name, int count)
        {
            var sources = new AudioSource[count];

            for (int index = 0; index < count; index++)
            {
                var host = new GameObject(name + index);
                host.transform.SetParent(transform, false);
                sources[index] = host.AddComponent<AudioSource>();
                sources[index].playOnAwake = false;
                sources[index].spatialBlend = 0f;
            }

            return sources;
        }

        private AudioSource Loop(string name)
        {
            var host = new GameObject(name);
            host.transform.SetParent(transform, false);
            var source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = 0f;

            return source;
        }

        private void Update()
        {
            ArriveClips();
            StartMusic();
            MixMusic(Time.unscaledDeltaTime);
            Tick(Time.unscaledTime);
        }

        public void Tick(float now)
        {
            Reclaim(now);
            HearMatch(now);
        }

        private void ArriveClips()
        {
            if (_nextClip == int.MaxValue)
            {
                return;
            }

            var clock = Stopwatch.StartNew();

            while (clock.ElapsedMilliseconds < 4)
            {
                if (!ArriveOne())
                {
                    break;
                }
            }

            MainThreadMilliseconds += clock.ElapsedMilliseconds;
        }

        private bool ArriveOne()
        {
            int index = _nextClip;
            int sound = 1 + (index / SoundRecipes.MatchVariants);

            if (sound < SoundRecipes.Count)
            {
                int variant = index % SoundRecipes.MatchVariants;

                if (variant >= _clips[sound].Length)
                {
                    _nextClip++;

                    return true;
                }

                float[] data = SoundLibrary.Effect((Sound)sound, variant);

                if (data == null)
                {
                    return Skip();
                }

                _clips[sound][variant] = Clip(((Sound)sound) + "-" + variant, data);
                _nextClip++;

                return true;
            }

            int bed = index - ((SoundRecipes.Count - 1) * SoundRecipes.MatchVariants);
            MusicBed[] order = BedOrder;

            if (bed >= order.Length)
            {
                _nextClip = int.MaxValue;
                UnityEngine.Debug.Log(
                    "[audio] synthesised " + ClipsReady + " clips in " + SoundLibrary.RenderMilliseconds
                    + " ms on a worker thread and uploaded them in " + MainThreadMilliseconds + " ms of frames"
                    + (SoundLibrary.Fault == null ? string.Empty : "; synthesis failed: " + SoundLibrary.Fault));

                return false;
            }

            float[] loop = SoundLibrary.Bed(order[bed]);

            if (loop == null)
            {
                return Skip();
            }

            _beds[(int)order[bed]] = Clip("Music-" + order[bed], loop);
            _nextClip++;

            return false;
        }

        private bool Skip()
        {
            if (!SoundLibrary.IsComplete)
            {
                return false;
            }

            _nextClip++;

            return true;
        }

        private AudioClip Clip(string name, float[] data)
        {
            AudioClip clip = AudioClip.Create(name, data.Length, 1, Dsp.Rate, false);
            clip.SetData(data, 0);
            ClipsReady++;

            return clip;
        }

        private void StartMusic()
        {
            if (_sea.clip == null && _beds[(int)MusicBed.Sea] != null)
            {
                _sea.clip = _beds[(int)MusicBed.Sea];
                _sea.Play();
            }

            if (!_musicStarted && _beds[(int)MusicBed.Build] != null)
            {
                _musicStarted = true;
                _build.clip = _beds[(int)MusicBed.Build];
                _build.Play();
            }

            if (_musicStarted && _watch.clip == null && _beds[(int)MusicBed.Watch] != null)
            {
                _watch.clip = _beds[(int)MusicBed.Watch];
                _watch.timeSamples = _build.timeSamples;
                _watch.Play();
            }
        }

        private void MixMusic(float deltaSeconds)
        {
            if (_build == null)
            {
                return;
            }

            if (_musicStarted)
            {
                _musicFade = Mathf.Min(1f, _musicFade + (deltaSeconds / MusicFadeInSeconds));
                float target = Phase == MusicPhase.Watch && _watch.clip != null ? 1f : 0f;
                _watchMix = Mathf.MoveTowards(_watchMix, target, deltaSeconds / CrossfadeSeconds);
            }

            float music = _masterGain * _musicGain * MusicLevel * _musicFade;
            _build.volume = music * Mathf.Cos(_watchMix * Mathf.PI * 0.5f);
            _watch.volume = music * Mathf.Sin(_watchMix * Mathf.PI * 0.5f);
            _sea.volume = _masterGain * _effectsGain * SeaLevel * Mathf.Min(1f, _musicFade + 0.5f);
        }

        private void Reclaim(float now)
        {
            if (!_matchPaused)
            {
                for (int index = 0; index < MatchVoices; index++)
                {
                    if (_matchSounds[index] != Sound.None && now >= _matchEnds[index])
                    {
                        _policy.Ended(_matchSounds[index]);
                        _matchSounds[index] = Sound.None;
                    }
                }
            }

            for (int index = 0; index < InterfaceVoices; index++)
            {
                if (_interfaceSounds[index] != Sound.None && now >= _interfaceEnds[index])
                {
                    _policy.Ended(_interfaceSounds[index]);
                    _interfaceSounds[index] = Sound.None;
                }
            }
        }

        private void HearMatch(float now)
        {
            _policy.BeginFrame();

            if (_match == null)
            {
                SetMatchPaused(false, now);

                return;
            }

            if (_match.Generation != _matchGeneration)
            {
                StopMatchVoices();
                _matchGeneration = _match.Generation;
            }

            SetMatchPaused(_match.Halted, now);

            if (!_match.Halted)
            {

                for (int priority = 0; priority <= 2; priority++)
                {
                    for (int index = 0; index < _match.Count; index++)
                    {
                        SoundCue cue = _match[index];

                        if (VoicePolicy.Priority(cue.Sound) == priority)
                        {
                            PlayCue(cue, now, _match.Speed);
                        }
                    }
                }
            }

            _match.Consume();
        }

        private void PlayCue(SoundCue cue, float now, float speed)
        {
            if (!_policy.Admit(cue.Sound, now, speed))
            {
                MatchVoicesRefused++;

                return;
            }

            AudioClip clip = ClipFor(cue.Sound, cue.Variant);
            Place(cue, out float pan, out float distance);
            float bus = SoundRecipes.BusOf(cue.Sound) == SoundBus.Interface ? InterfaceLevel : 1f;
            float gain = cue.Volume * distance * _policy.Gain(cue.Sound);

            if (gain < VoicePolicy.QuietestGain)
            {
                MatchVoicesRefused++;

                return;
            }

            int slot = FreeSlot(_matchSounds);

            if (slot < 0)
            {
                MatchVoicesRefused++;

                return;
            }

            _policy.Started(cue.Sound, now);
            MatchVoicesStarted++;
            _matchSounds[slot] = cue.Sound;
            _matchEnds[slot] = now + (clip == null ? 0.25f : clip.length / cue.Pitch) + 0.05f;

            if (clip != null)
            {
                AudioSource source = _matchSources[slot];
                source.clip = clip;
                source.pitch = cue.Pitch;
                source.panStereo = pan;
                source.volume = gain * bus * _masterGain * _effectsGain;
                source.Play();
            }
        }

        public void PlayInterface(Sound sound)
        {
            float now = Time.unscaledTime;

            if (sound == Sound.None || !_policy.Admit(sound, now, 1f))
            {
                return;
            }

            int slot = FreeSlot(_interfaceSounds);

            if (slot < 0)
            {
                return;
            }

            AudioClip clip = ClipFor(sound, 0);
            _policy.Started(sound, now);
            _interfaceSounds[slot] = sound;
            _interfaceEnds[slot] = now + (clip == null ? 0.1f : clip.length) + 0.05f;

            if (clip != null)
            {
                AudioSource source = _interfaceSources[slot];
                source.clip = clip;
                source.pitch = 1f;
                source.panStereo = 0f;
                source.volume = _policy.Gain(sound) * InterfaceLevel * _masterGain * _effectsGain;
                source.Play();
            }
        }

        private AudioClip ClipFor(Sound sound, int variant)
        {
            AudioClip[] variants = _clips[(int)sound];

            return variants.Length == 0 ? null : variants[Mathf.Clamp(variant, 0, variants.Length - 1)];
        }

        private static int FreeSlot(Sound[] playing)
        {
            for (int index = 0; index < playing.Length; index++)
            {
                if (playing[index] == Sound.None)
                {
                    return index;
                }
            }

            return -1;
        }

        private void SetMatchPaused(bool paused, float now)
        {
            if (paused == _matchPaused)
            {
                return;
            }

            _matchPaused = paused;

            if (paused)
            {
                _pausedAt = now;
            }

            for (int index = 0; index < MatchVoices; index++)
            {
                if (_matchSounds[index] == Sound.None)
                {
                    continue;
                }

                if (paused)
                {
                    _matchSources[index].Pause();
                }
                else
                {
                    _matchEnds[index] += now - _pausedAt;
                    _matchSources[index].UnPause();
                }
            }
        }

        private void StopMatchVoices()
        {
            if (_matchSources == null)
            {
                return;
            }

            for (int index = 0; index < MatchVoices; index++)
            {
                if (_matchSounds[index] != Sound.None)
                {
                    _policy.Ended(_matchSounds[index]);
                    _matchSounds[index] = Sound.None;
                }

                _matchSources[index].Stop();
            }

            _matchPaused = false;
        }

        private void FollowListener()
        {
            ListeningCamera ear = ListeningCamera.Current;
            _camera = ear == null ? null : ear.Camera;

            if (_ownEar != null)
            {
                _ownEar.enabled = ear == null;
            }
        }

        private void Place(SoundCue cue, out float pan, out float gain)
        {
            pan = 0f;
            gain = 1f;

            if (!cue.Placed || _camera == null)
            {
                return;
            }

            Transform eye = _camera.transform;
            Vector3 view = _camera.WorldToViewportPoint(cue.At);
            pan = Mathf.Clamp((view.x - 0.5f) * 1.5f, -0.8f, 0.8f);
            float reference = eye.parent == null ? Mathf.Max(0.1f, view.z) : Vector3.Distance(eye.position, eye.parent.position);
            gain = Mathf.Clamp(Mathf.Pow(reference / Mathf.Max(0.1f, view.z), 0.6f), 0.35f, 1.15f);

            if (view.z < 0f || view.x < -0.1f || view.x > 1.1f || view.y < -0.1f || view.y > 1.1f)
            {
                gain *= 0.4f;
            }
        }
    }
}
