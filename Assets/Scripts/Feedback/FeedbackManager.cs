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
        private const int AudioVoiceCount = 6;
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
        [SerializeField, Range(0f, 1f)] private float audioVolume = 0.7f;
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
        private AudioSource[] _audioSources;
        private readonly Dictionary<AudioCue, AudioClip> _extraClips = new Dictionary<AudioCue, AudioClip>();
        private readonly Dictionary<AudioCue, float> _lastPlayed = new Dictionary<AudioCue, float>();
        private readonly AudioSource[] _spatialVoices = new AudioSource[SpatialVoiceCount];
        private int _nextSpatialVoice;
        private const int SpatialVoiceCount = 10;
        // The same sound stacked twice in a few frames only gets louder, not clearer.
        private const float CueRepeatSeconds = 0.045f;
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
        private int _nextAudioSource;
        private int _nextBurst;
        private bool _ownsAudioSource;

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
            if (listener != null && listener.GetComponent<MasterLimiter>() == null)
            {
                listener.gameObject.AddComponent<MasterLimiter>();
            }

            ConfigureAudioSource(audioSource);
            _audioSources = new AudioSource[AudioVoiceCount];
            _audioSources[0] = audioSource;
            _generatedVoiceRoot = new GameObject("BREACH-9 Audio Voices");
            _generatedVoiceRoot.transform.SetParent(transform, false);

            for (int i = 1; i < _audioSources.Length; i++)
            {
                GameObject voiceObject = new GameObject("Voice " + i);
                voiceObject.transform.SetParent(_generatedVoiceRoot.transform, false);
                AudioSource voice = voiceObject.AddComponent<AudioSource>();
                ConfigureAudioSource(voice);
                _audioSources[i] = voice;
            }

            for (int i = 0; i < SpatialVoiceCount; i++)
            {
                GameObject voiceObject = new GameObject("World Voice " + i);
                voiceObject.transform.SetParent(_generatedVoiceRoot.transform, false);
                AudioSource voice = voiceObject.AddComponent<AudioSource>();
                ConfigureAudioSource(voice);
                voice.spatialBlend = 1f;
                voice.rolloffMode = AudioRolloffMode.Linear;
                voice.minDistance = 2.5f;
                voice.maxDistance = 32f;
                _spatialVoices[i] = voice;
            }

            doorBreachClip = EnsureClip(doorBreachClip, AudioCue.DoorBreach, null);
            slowMotionEnterClip = EnsureClip(slowMotionEnterClip, AudioCue.SlowMotionEnter, fallbackClickClip);
            slowMotionExitClip = EnsureClip(slowMotionExitClip, AudioCue.SlowMotionExit, fallbackClickClip);
            hostileNeutralizedClip = EnsureClip(hostileNeutralizedClip, AudioCue.HostileNeutralized, fallbackClickClip);
            penaltyClip = EnsureClip(penaltyClip, AudioCue.Penalty, fallbackClickClip);
            objectiveSecuredClip = EnsureClip(objectiveSecuredClip, AudioCue.ObjectiveSecured, fallbackChimeClip);
            // Made now rather than when first heard, which would be in the middle of a fight.
            foreach (AudioCue cue in Enum.GetValues(typeof(AudioCue)))
            {
                if (cue > AudioCue.ObjectiveSecured && !_extraClips.ContainsKey(cue))
                {
                    _extraClips.Add(cue, EnsureClip(null, cue, null));
                }
            }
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
            PlayCue(AudioCue.DoorBreach);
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

        private void PlayCue(AudioCue cue, int combo = 1)
        {
            AudioClip clip;
            switch (cue)
            {
                case AudioCue.DoorBreach: clip = doorBreachClip; break;
                case AudioCue.SlowMotionEnter: clip = slowMotionEnterClip; break;
                case AudioCue.SlowMotionExit: clip = slowMotionExitClip; break;
                case AudioCue.HostileNeutralized: clip = hostileNeutralizedClip; break;
                case AudioCue.Penalty: clip = penaltyClip; break;
                case AudioCue.ObjectiveSecured: clip = objectiveSecuredClip; break;
                default:
                    if (!_extraClips.TryGetValue(cue, out clip))
                    {
                        clip = EnsureClip(null, cue, null);
                        _extraClips.Add(cue, clip);
                    }

                    break;
            }

            float now = Time.realtimeSinceStartup;
            if (_lastPlayed.TryGetValue(cue, out float last) && now - last < CueRepeatSeconds)
            {
                return;
            }

            _lastPlayed[cue] = now;
            if (Sfx.Position.HasValue)
            {
                // Positional sounds tell the player where an attack or hit is.
                AudioSource world = _spatialVoices[_nextSpatialVoice];
                _nextSpatialVoice = (_nextSpatialVoice + 1) % SpatialVoiceCount;
                if (world != null && clip != null)
                {
                    world.transform.position = Sfx.Position.Value;
                    world.pitch = UnityEngine.Random.Range(0.92f, 1.08f);
                    world.PlayOneShot(clip, audioVolume * Loudness(cue));
                }

                return;
            }

            AudioSource voice = GetAvailableAudioSource();
            if (voice == null || clip == null)
            {
                return;
            }

            voice.pitch = cue == AudioCue.HostileNeutralized
                ? Mathf.Clamp(0.9f + Mathf.Max(0, combo - 1) * 0.065f, 0.8f, 1.8f)
                : (cue == AudioCue.Footstep || cue == AudioCue.Gunshot ? UnityEngine.Random.Range(0.94f, 1.06f) : 1f);
            voice.PlayOneShot(clip, audioVolume * Loudness(cue));
        }

        private AudioSource GetAvailableAudioSource()
        {
            if (_audioSources == null || _audioSources.Length == 0)
            {
                return null;
            }

            for (int i = 0; i < _audioSources.Length; i++)
            {
                int index = (_nextAudioSource + i) % _audioSources.Length;
                if (_audioSources[index] != null && !_audioSources[index].isPlaying)
                {
                    _nextAudioSource = (index + 1) % _audioSources.Length;
                    return _audioSources[index];
                }
            }

            AudioSource fallbackVoice = _audioSources[_nextAudioSource];
            _nextAudioSource = (_nextAudioSource + 1) % _audioSources.Length;
            fallbackVoice.Stop();
            return fallbackVoice;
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

            if (_audioSources != null)
            {
                for (int i = 0; i < _audioSources.Length; i++)
                {
                    if (_audioSources[i] != null)
                    {
                        _audioSources[i].Stop();
                    }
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