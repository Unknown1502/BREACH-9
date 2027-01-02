using System;
using System.Collections.Generic;
using Breach.Core;
using Breach.Gameplay;
using Breach.VFX;
using UnityEngine;
using UnityEngine.UI;

namespace Breach.Feedback
{
    [DisallowMultipleComponent]
    public sealed class FeedbackManager : MonoBehaviour, IFeelTuned
    {
        // The player's own sounds and the HUD's, then those that come from somewhere in the room.
        private const int OwnVoiceCount = 8;
        private const int VoiceCount = 16;
        private const int LongStreak = 5;
        private const float KillCoversHitSeconds = 0.03f;
        private const int DefaultBurstPoolSize = 6;

        [SerializeField] private DualDoorBreach breachController;
        [SerializeField] private GameManager gameManager;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip doorBreachClip;
        [SerializeField] private AudioClip slowMotionEnterClip;
        [SerializeField] private AudioClip slowMotionExitClip;
        [SerializeField] private AudioClip hostileNeutralizedClip;
        [SerializeField] private AudioClip penaltyClip;
        [SerializeField] private AudioClip objectiveSecuredClip;
        [SerializeField] private AudioClip fallbackClickClip;
        [SerializeField] private AudioClip fallbackChimeClip;
        [SerializeField, Range(0f, 0.1f)] private float hitStopSeconds = 0.03f;
        [SerializeField, Range(0f, 0.1f)] private float doorHitStopSeconds = 0.06f;
        [SerializeField] private BoothAudioSettings mix;
        [SerializeField, Range(0f, 1f)] private float missTickVolume = 0.6f;
        // From this many kills in a row the HUD lights the edge in gold; green on top of that makes mud.
        [SerializeField, Min(2)] private int streakFrom = 3;
        [SerializeField, Range(0.01f, 1f)] private float vignetteFadeSeconds = 0.22f;
        [SerializeField, Range(0f, 1f)] private float vignetteOpacity = 0.28f;
        [SerializeField] private ParticleSystem[] burstPool;
        // A referenced material is what gets the particle shader into a player build.
        [SerializeField] private Material particleSource;
        [SerializeField] private Image vignetteImage;

        private readonly List<AudioClip> _generatedClips = new List<AudioClip>();
        private readonly Voice[] _voices = new Voice[VoiceCount];
        private AudioClip[] _clips;
        // Two for each cue: the player's own, and out in the room.
        private float[] _lastPlayed;
        private float _lastKill = -1f;
        private int _lastStreak;
        private Duck _breachDuck;
        private Duck _comboDuck;
        private BoothAudioSettings _mix;
        private BoothAudioSettings _ownMix;
        private MasterLimiter _limiter;
        private GameObject _generatedVoiceRoot;
        private GameObject _generatedBurstRoot;
        private GameObject _generatedVignetteRoot;
        private Texture2D _vignetteTexture;
        private Sprite _vignetteSprite;
        private Sprite _originalVignetteSprite;
        private Color _originalVignetteColor;
        private Material _particleMaterial;
        private Color _vignetteColor;
        private float _vignetteRemaining;
        private float _vignetteDuration;
        private int _nextBurst;
        private bool _ownsAudioSource;

        private struct Voice
        {
            public AudioSource Source;
            public AudioCue Cue;
            public float Level;
            public float Started;
        }

        public BoothAudioSettings Mix { get { return mix; } }

        // Null brings back the values from the code.
        public void UseMix(BoothAudioSettings settings)
        {
            if (_mix != null)
            {
                _mix.OnChanged -= ApplyMix;
            }

            if (settings == null)
            {
                _ownMix = _ownMix != null ? _ownMix : ScriptableObject.CreateInstance<BoothAudioSettings>();
                settings = _ownMix;
            }

            settings.Clamp();
            _mix = settings;
            _mix.OnChanged += ApplyMix;
            _breachDuck.Clear();
            _comboDuck.Clear();
            ApplyMix();
        }

        private void ApplyMix()
        {
            if (_limiter != null)
            {
                _limiter.Configure(_mix.limiterCeiling, _mix.limiterReleaseSeconds);
            }

            SetVolumes();
        }

        public void ApplyFeel(GameFeelSettings settings)
        {
            hitStopSeconds = settings.killHitStopSeconds;
            doorHitStopSeconds = settings.doorHitStopSeconds;
            missTickVolume = settings.missTickVolume;
            vignetteFadeSeconds = settings.flashSeconds;
            vignetteOpacity = settings.flashOpacity;
            streakFrom = settings.comboEscalation && settings.comboPulseStrength > 0f ? settings.comboWarm : int.MaxValue;
        }

        private void Awake()
        {
            if (breachController == null)
            {
                breachController = GetComponent<DualDoorBreach>();
            }

            if (gameManager == null)
            {
                gameManager = GetComponent<GameManager>();
                if (gameManager == null)
                {
                    gameManager = FindObjectOfType<GameManager>();
                }
            }

            InitializeAudio();
            InitializeBurstPool();
            InitializeVignette();
        }

        private void OnEnable()
        {
            Sfx.Requested += HandleCueRequested;
            if (breachController != null)
            {
                breachController.OnBreachStarted += HandleBreachStarted;
                breachController.OnDoorKicked += HandleDoorKicked;
                breachController.OnSlowMotionEntered += HandleSlowMotionEntered;
                breachController.OnSlowMotionExited += HandleSlowMotionExited;
                breachController.OnBreachReset += HandleBreachReset;
            }

            if (gameManager != null)
            {
                gameManager.OnAcceptedTargetImpact += HandleAcceptedTargetImpact;
                gameManager.OnTimeFeedback += HandleTimeFeedback;
                gameManager.OnRoomObjectiveCompleted += HandleRoomObjectiveCompleted;
            }
        }

        private void OnDisable()
        {
            Sfx.Requested -= HandleCueRequested;
            if (breachController != null)
            {
                breachController.OnBreachStarted -= HandleBreachStarted;
                breachController.OnDoorKicked -= HandleDoorKicked;
                breachController.OnSlowMotionEntered -= HandleSlowMotionEntered;
                breachController.OnSlowMotionExited -= HandleSlowMotionExited;
                breachController.OnBreachReset -= HandleBreachReset;
                breachController.CancelHitStop();
            }

            if (gameManager != null)
            {
                gameManager.OnAcceptedTargetImpact -= HandleAcceptedTargetImpact;
                gameManager.OnTimeFeedback -= HandleTimeFeedback;
                gameManager.OnRoomObjectiveCompleted -= HandleRoomObjectiveCompleted;
            }

            ClearTransientFeedback();
        }

        private void Update()
        {
            _breachDuck.Tick(Time.unscaledDeltaTime);
            _comboDuck.Tick(Time.unscaledDeltaTime);
            SetVolumes();
            if (_vignetteRemaining <= 0f || vignetteImage == null)
            {
                return;
            }

            _vignetteRemaining = Mathf.Max(0f, _vignetteRemaining - Time.unscaledDeltaTime);
            float fade = _vignetteDuration <= 0f ? 0f : _vignetteRemaining / _vignetteDuration;
            vignetteImage.color = new Color(_vignetteColor.r, _vignetteColor.g, _vignetteColor.b, vignetteOpacity * fade);
        }

        private void OnDestroy()
        {
            if (_mix != null)
            {
                _mix.OnChanged -= ApplyMix;
            }

            if (_ownMix != null)
            {
                Destroy(_ownMix);
            }

            if (_generatedVignetteRoot == null && vignetteImage != null)
            {
                vignetteImage.sprite = _originalVignetteSprite;
                vignetteImage.color = _originalVignetteColor;
            }
            for (int i = 0; i < _generatedClips.Count; i++)
            {
                Destroy(_generatedClips[i]);
            }

            if (_vignetteSprite != null)
            {
                Destroy(_vignetteSprite);
            }

            if (_vignetteTexture != null)
            {
                Destroy(_vignetteTexture);
            }

            if (_particleMaterial != null)
            {
                Destroy(_particleMaterial);
            }

            if (_generatedVoiceRoot != null)
            {
                Destroy(_generatedVoiceRoot);
            }

            if (_generatedBurstRoot != null)
            {
                Destroy(_generatedBurstRoot);
            }

            if (_generatedVignetteRoot != null)
            {
                Destroy(_generatedVignetteRoot);
            }

            if (_ownsAudioSource && audioSource != null)
            {
                Destroy(audioSource);
            }
        }

        private void InitializeAudio()
        {
            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
                if (audioSource == null)
                {
                    audioSource = gameObject.AddComponent<AudioSource>();
                    _ownsAudioSource = true;
                }
            }

            AudioListener listener = FindObjectOfType<AudioListener>();
            if (listener != null)
            {
                _limiter = listener.GetComponent<MasterLimiter>();
                if (_limiter == null)
                {
                    _limiter = listener.gameObject.AddComponent<MasterLimiter>();
                }
            }

            ConfigureAudioSource(audioSource);
            _voices[0].Source = audioSource;
            _generatedVoiceRoot = new GameObject("BREACH-9 Audio Voices");
            _generatedVoiceRoot.transform.SetParent(transform, false);

            for (int i = 1; i < VoiceCount; i++)
            {
                GameObject voiceObject = new GameObject((i < OwnVoiceCount ? "Voice " : "World Voice ") + i);
                voiceObject.transform.SetParent(_generatedVoiceRoot.transform, false);
                AudioSource voice = voiceObject.AddComponent<AudioSource>();
                ConfigureAudioSource(voice);
                if (i >= OwnVoiceCount)
                {
                    voice.spatialBlend = 1f;
                    voice.rolloffMode = AudioRolloffMode.Linear;
                    voice.minDistance = 2.5f;
                    voice.maxDistance = 32f;
                }

                _voices[i].Source = voice;
            }

            doorBreachClip = EnsureClip(doorBreachClip, AudioCue.DoorBreach, null);
            slowMotionEnterClip = EnsureClip(slowMotionEnterClip, AudioCue.SlowMotionEnter, fallbackClickClip);
            slowMotionExitClip = EnsureClip(slowMotionExitClip, AudioCue.SlowMotionExit, fallbackClickClip);
            hostileNeutralizedClip = EnsureClip(hostileNeutralizedClip, AudioCue.HostileNeutralized, fallbackClickClip);
            penaltyClip = EnsureClip(penaltyClip, AudioCue.Penalty, fallbackClickClip);
            objectiveSecuredClip = EnsureClip(objectiveSecuredClip, AudioCue.ObjectiveSecured, fallbackChimeClip);
            // Made now rather than when first heard, which would be in the middle of a fight.
            Array cues = Enum.GetValues(typeof(AudioCue));
            _clips = new AudioClip[cues.Length];
            _lastPlayed = new float[cues.Length * 2];
            foreach (AudioCue cue in cues)
            {
                _lastPlayed[(int)cue * 2] = _lastPlayed[(int)cue * 2 + 1] = -1f;
                switch (cue)
                {
                    case AudioCue.DoorBreach: _clips[(int)cue] = doorBreachClip; break;
                    case AudioCue.SlowMotionEnter: _clips[(int)cue] = slowMotionEnterClip; break;
                    case AudioCue.SlowMotionExit: _clips[(int)cue] = slowMotionExitClip; break;
                    case AudioCue.HostileNeutralized: _clips[(int)cue] = hostileNeutralizedClip; break;
                    case AudioCue.Penalty: _clips[(int)cue] = penaltyClip; break;
                    case AudioCue.ObjectiveSecured: _clips[(int)cue] = objectiveSecuredClip; break;
                    default: _clips[(int)cue] = EnsureClip(null, cue, null); break;
                }
            }

            UseMix(mix);
        }

        private void InitializeBurstPool()
        {
            if (burstPool != null && burstPool.Length > 0)
            {
                for (int i = 0; i < burstPool.Length; i++)
                {
                    ConfigureParticleSystem(burstPool[i]);
                }

                return;
            }

            _generatedBurstRoot = new GameObject("BREACH-9 Impact Burst Pool");
            _generatedBurstRoot.transform.SetParent(transform, false);
            burstPool = new ParticleSystem[DefaultBurstPoolSize];
            for (int i = 0; i < burstPool.Length; i++)
            {
                GameObject burstObject = new GameObject("Impact Burst " + i);
                burstObject.transform.SetParent(_generatedBurstRoot.transform, false);
                ParticleSystem particleSystem = burstObject.AddComponent<ParticleSystem>();
                ConfigureParticleSystem(particleSystem);
                burstPool[i] = particleSystem;
            }

            Shader particleShader = particleSource != null ? particleSource.shader : Shader.Find("Particles/Standard Unlit");
            if (particleShader != null)
            {
                _particleMaterial = particleSource != null ? new Material(particleSource) : new Material(particleShader);
                for (int i = 0; i < burstPool.Length; i++)
                {
                    ParticleSystemRenderer particleRenderer = burstPool[i].GetComponent<ParticleSystemRenderer>();
                    if (particleRenderer != null)
                    {
                        particleRenderer.sharedMaterial = _particleMaterial;
                    }
                }
            }
        }

        private void InitializeVignette()
        {
            if (vignetteImage == null)
            {
                _generatedVignetteRoot = new GameObject("BREACH-9 Feedback Overlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                _generatedVignetteRoot.transform.SetParent(transform, false);
                Canvas canvas = _generatedVignetteRoot.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 5000;

                GameObject imageObject = new GameObject("Vignette", typeof(RectTransform), typeof(Image));
                imageObject.transform.SetParent(_generatedVignetteRoot.transform, false);
                vignetteImage = imageObject.GetComponent<Image>();
                RectTransform imageTransform = imageObject.GetComponent<RectTransform>();
                imageTransform.anchorMin = Vector2.zero;
                imageTransform.anchorMax = Vector2.one;
                imageTransform.offsetMin = Vector2.zero;
                imageTransform.offsetMax = Vector2.zero;
            }

            _originalVignetteSprite = vignetteImage.sprite;
            _originalVignetteColor = vignetteImage.color;
            vignetteImage.raycastTarget = false;
            _vignetteTexture = CreateVignetteTexture(128);
            _vignetteSprite = Sprite.Create(
                _vignetteTexture,
                new Rect(0f, 0f, _vignetteTexture.width, _vignetteTexture.height),
                new Vector2(0.5f, 0.5f));
            vignetteImage.sprite = _vignetteSprite;
            vignetteImage.color = new Color(1f, 1f, 1f, 0f);
        }

        private AudioClip EnsureClip(AudioClip clip, AudioCue cue, AudioClip optionalFallback)
        {
            if (clip != null)
            {
                return clip;
            }

            if (optionalFallback != null)
            {
                return optionalFallback;
            }

            float[] samples = ProceduralAudioSynth.CreateSamples(cue);
            AudioClip generatedClip = AudioClip.Create(
                "BREACH-9 " + cue,
                samples.Length,
                1,
                ProceduralAudioSynth.DefaultSampleRate,
                false);
            generatedClip.SetData(samples, 0);
            _generatedClips.Add(generatedClip);
            return generatedClip;
        }

        private static void ConfigureAudioSource(AudioSource source)
        {
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            source.dopplerLevel = 0f;
        }

        private void ConfigureParticleSystem(ParticleSystem particleSystem)
        {
            if (particleSystem == null)
            {
                return;
            }

            particleSystem.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = particleSystem.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.6f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.42f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.085f);
            main.maxParticles = 24;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule emission = particleSystem.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = particleSystem.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.04f;
        }

        private static Texture2D CreateVignetteTexture(int size)
        {
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
            texture.name = "BREACH-9 Procedural Vignette";
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float vertical = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float horizontal = (x / (float)(size - 1)) * 2f - 1f;
                    float radius = Mathf.Sqrt(horizontal * horizontal + vertical * vertical) * 0.7071f;
                    byte alpha = (byte)(Mathf.Clamp01((radius - 0.42f) / 0.48f) * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private void HandleCueRequested(AudioCue cue)
        {
            PlayCue(cue);
        }

        private float Loudness(AudioCue cue)
        {
            switch (cue)
            {
                case AudioCue.Footstep: return 0.45f;
                // Above the rest, which is turned down for it.
                case AudioCue.DoorKick: return 1.25f;
                case AudioCue.HitTick: return 0.7f;
                case AudioCue.ShellDrop: return 0.6f;
                case AudioCue.Ricochet: return 0.7f;
                case AudioCue.MissTick: return missTickVolume;
                // Under the enemies' own warnings, which the player needs to hear.
                case AudioCue.Siren: return 0.32f;
                case AudioCue.CountdownTick: return 0.6f;
                default: return 1f;
            }
        }

        private void HandleBreachStarted(EntryType entryType)
        {
            // A kicked door stays shut, and silent, until the boot lands.
            if (entryType == EntryType.SafeEntry)
            {
                PlayCue(AudioCue.DoorBreach);
                FlashVignette(Color.cyan, vignetteFadeSeconds, vignetteOpacity);
            }
        }

        private void HandleDoorKicked()
        {
            // The leaves swinging open are only the background to the boot.
            PlayCue(AudioCue.DoorBreach, 1, 0.3f);
            Sfx.Play(AudioCue.DoorKick);
            FlashVignette(Color.cyan, vignetteFadeSeconds, vignetteOpacity);
            breachController.RequestHitStop(doorHitStopSeconds);

            Doorway door = gameManager == null || gameManager.Rooms == null ? null : gameManager.Rooms.ArmedDoor;
            if (door == null || VFXPool.Instance == null)
            {
                return;
            }

            // Splinters off both leaves and brass off the lock between them: on the player's side of the
            // door, where they are seen at once, and below the eye, where they hide nobody.
            Vector3 into = door.transform.forward;
            Vector3 boot = (door.LeftLeaf.position + door.RightLeaf.position) * 0.5f + Vector3.up * 1.2f - into * 0.1f;
            var pale = new Color(0.9f, 0.68f, 0.42f);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 leaf = boot + door.transform.right * (side * 0.5f);
                VFXPool.Instance.Burst(leaf + Vector3.up * 0.2f, into, pale, 8, 4f, 0.045f, 6f);
                VFXPool.Instance.Burst(leaf - Vector3.up * 0.5f, into, new Color(0.5f, 0.24f, 0.12f), 8, 4f, 0.05f, 5f);
            }

            VFXPool.Instance.Burst(boot, into, pale, 10, 5f, 0.035f, 5f);
            VFXPool.Instance.Burst(boot, into, new Color(1f, 0.74f, 0.28f), 6, 5f, 0.03f);
            VFXPool.Instance.Flash(boot, new Color(1f, 0.82f, 0.55f), 6f);
        }

        private void HandleSlowMotionEntered()
        {
            PlayCue(AudioCue.SlowMotionEnter);
        }

        private void HandleSlowMotionExited()
        {
            PlayCue(AudioCue.SlowMotionExit);
        }

        private void HandleAcceptedTargetImpact(
            TargetType targetType,
            bool isValidHit,
            long reactionMs,
            Vector3 impactPosition,
            int combo)
        {
            EmitBurst(impactPosition, GetImpactColor(targetType));

            switch (targetType)
            {
                case TargetType.HostileDrone:
                    PlayCue(AudioCue.HostileNeutralized, combo);
                    if (breachController != null)
                    {
                        breachController.RequestHitStop(hitStopSeconds);
                    }
                    break;
                case TargetType.FriendlyUnit:
                case TargetType.HoloDecoy:
                    PlayCue(AudioCue.Penalty);
                    FlashVignette(Color.red, vignetteFadeSeconds, vignetteOpacity);
                    break;
                case TargetType.DataCore:
                    FlashVignette(Color.cyan, vignetteFadeSeconds, vignetteOpacity);
                    break;
            }
        }

        private void HandleTimeFeedback(float seconds)
        {
            if (seconds >= 0f && gameManager.CurrentRun.Chain >= streakFrom)
            {
                return;
            }

            FlashVignette(seconds >= 0f ? Color.green : Color.red, vignetteFadeSeconds, vignetteOpacity);
        }

        private void HandleRoomObjectiveCompleted()
        {
            PlayCue(AudioCue.ObjectiveSecured);
        }

        private void HandleBreachReset()
        {
            ClearTransientFeedback();
        }

        private void PlayCue(AudioCue cue, int combo = 1, float level = 1f)
        {
            AudioClip clip = _clips[(int)cue];
            bool world = Sfx.Position.HasValue;
            int heard = (int)cue * 2 + (world ? 1 : 0);
            float now = Time.realtimeSinceStartup;
            if (clip == null || now - _lastPlayed[heard] < AudioMix.Cooldown(cue))
            {
                return;
            }

            _lastPlayed[heard] = now;
            if (cue == AudioCue.DoorKick || cue == AudioCue.Knockout)
            {
                _breachDuck.Trigger(_mix.breachDuck, _mix.duckHoldSeconds, _mix.duckReleaseSeconds);
            }
            else if (cue == AudioCue.HostileNeutralized)
            {
                _lastKill = now;
                // The combo is what the next kill is worth: one more than the kills so far.
                _lastStreak = combo - 1;
                if (_lastStreak >= LongStreak)
                {
                    _comboDuck.Trigger(_mix.comboDuck, _mix.duckHoldSeconds, _mix.duckReleaseSeconds);
                }
            }
            else if ((cue == AudioCue.Headshot || cue == AudioCue.HitTick) && now - _lastKill < KillCoversHitSeconds)
            {
                // The kill was announced a moment ago, by the same bullet.
                level *= HitLevel(_lastStreak);
            }

            int index = TakeVoice(world ? OwnVoiceCount : 0, world ? VoiceCount : OwnVoiceCount, AudioMix.Priority(cue));
            if (index >= 0)
            {
                _voices[index].Cue = cue;
                _voices[index].Level = level * Loudness(cue);
                _voices[index].Started = now;
                AudioSource voice = _voices[index].Source;
                voice.clip = clip;
                voice.pitch = cue == AudioCue.HostileNeutralized
                    ? KillPitch(combo - 1, _mix.comboPitchMax)
                    : (cue == AudioCue.Footstep || cue == AudioCue.Gunshot ? UnityEngine.Random.Range(0.94f, 1.06f) : 1f);
                if (world)
                {
                    // Positional sounds tell the player where an attack or hit is.
                    voice.transform.position = Sfx.Position.Value;
                    voice.pitch = UnityEngine.Random.Range(0.92f, 1.08f);
                }

                voice.volume = Volume(index);
                voice.Play();
            }

            SetVolumes();
        }

        // A kill is pitched higher the longer the streak, up to a point: beyond it the sound only gets sharper.
        public static float KillPitch(int streak, float highest)
        {
            return Mathf.Min(0.9f + Mathf.Max(0, streak) * 0.065f, highest);
        }

        // In a streak the kill does the talking. Its hit, which rings far higher, steps back.
        public static float HitLevel(int streak)
        {
            return streak >= LongStreak ? 0.7f : 1f;
        }

        public float BusGain(AudioBus bus)
        {
            float gain = BusLevel(bus);
            if (bus != AudioBus.BreachBass)
            {
                gain *= _breachDuck.Gain;
            }

            if (bus == AudioBus.Sfx || bus == AudioBus.Ambient)
            {
                gain *= _comboDuck.Gain;
            }

            return gain;
        }

        private float BusLevel(AudioBus bus)
        {
            switch (bus)
            {
                case AudioBus.Weapons: return _mix.weaponsLevel;
                case AudioBus.BreachBass: return _mix.breachBassLevel;
                case AudioBus.Combo: return _mix.comboLevel;
                case AudioBus.Ambient: return _mix.ambientLevel;
                default: return _mix.sfxLevel;
            }
        }

        private float Volume(int index)
        {
            AudioCue cue = _voices[index].Cue;
            AudioBus bus = AudioMix.BusOf(cue);
            return _mix.masterLevel * _voices[index].Level * (AudioMix.IsWarning(cue) ? BusLevel(bus) : BusGain(bus));
        }

        private void SetVolumes()
        {
            for (int i = 0; i < VoiceCount; i++)
            {
                if (_voices[i].Source.isPlaying)
                {
                    _voices[i].Source.volume = Volume(i);
                }
            }
        }

        public int ActiveVoices
        {
            get
            {
                int count = 0;
                for (int i = 0; i < VoiceCount; i++)
                {
                    count += _voices[i].Source.isPlaying ? 1 : 0;
                }

                return count;
            }
        }

        public int VoicesOf(AudioCue cue)
        {
            int count = 0;
            for (int i = 0; i < VoiceCount; i++)
            {
                count += _voices[i].Cue == cue && _voices[i].Source.isPlaying ? 1 : 0;
            }

            return count;
        }

        // A free voice between two places in the pool. With none free, or too many in use, the least important
        // sound makes way, the oldest of them first. -1 when everything playing matters more than the new one.
        private int TakeVoice(int from, int to, int priority)
        {
            int free = -1;
            int active = 0;
            int least = -1;
            int leastHere = -1;
            for (int i = 0; i < VoiceCount; i++)
            {
                bool here = i >= from && i < to;
                if (!_voices[i].Source.isPlaying)
                {
                    free = here && free < 0 ? i : free;
                    continue;
                }

                active++;
                least = Lesser(least, i);
                leastHere = here ? Lesser(leastHere, i) : leastHere;
            }

            if (free >= 0 && active < _mix.maxVoices)
            {
                return free;
            }

            int loser = free >= 0 ? least : leastHere;
            if (loser < 0 || AudioMix.Priority(_voices[loser].Cue) > priority)
            {
                return -1;
            }

            _voices[loser].Source.Stop();
            return free >= 0 ? free : loser;
        }

        private int Lesser(int a, int b)
        {
            if (a < 0)
            {
                return b;
            }

            int difference = AudioMix.Priority(_voices[a].Cue) - AudioMix.Priority(_voices[b].Cue);
            return difference < 0 || (difference == 0 && _voices[a].Started <= _voices[b].Started) ? a : b;
        }

        private void EmitBurst(Vector3 position, Color color)
        {
            if (burstPool == null || burstPool.Length == 0)
            {
                return;
            }

            for (int i = 0; i < burstPool.Length; i++)
            {
                int index = (_nextBurst + i) % burstPool.Length;
                ParticleSystem particleSystem = burstPool[index];
                if (particleSystem == null)
                {
                    continue;
                }

                _nextBurst = (index + 1) % burstPool.Length;
                particleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                particleSystem.transform.position = position;
                ParticleSystem.MainModule main = particleSystem.main;
                main.startColor = color;
                particleSystem.Emit(12);
                particleSystem.Play();
                return;
            }
        }

        private void FlashVignette(Color color, float duration, float opacity)
        {
            if (vignetteImage == null)
            {
                return;
            }

            _vignetteColor = color;
            _vignetteDuration = Mathf.Max(0.01f, duration);
            _vignetteRemaining = _vignetteDuration;
            vignetteImage.color = new Color(color.r, color.g, color.b, Mathf.Clamp01(opacity));
        }

        private void ClearTransientFeedback()
        {
            _vignetteRemaining = 0f;
            if (vignetteImage != null)
            {
                vignetteImage.color = new Color(1f, 1f, 1f, 0f);
            }

            _breachDuck.Clear();
            _comboDuck.Clear();
            for (int i = 0; i < VoiceCount; i++)
            {
                if (_voices[i].Source != null)
                {
                    _voices[i].Source.Stop();
                }
            }

            if (burstPool != null)
            {
                for (int i = 0; i < burstPool.Length; i++)
                {
                    if (burstPool[i] != null)
                    {
                        burstPool[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    }
                }
            }
        }

        private static Color GetImpactColor(TargetType targetType)
        {
            switch (targetType)
            {
                case TargetType.HostileDrone: return new Color(1f, 0.15f, 0.08f, 1f);
                case TargetType.FriendlyUnit: return Color.red;
                case TargetType.HoloDecoy: return new Color(1f, 0.64f, 0.05f, 1f);
                case TargetType.DataCore: return Color.cyan;
                default: return Color.white;
            }
        }
    }
}