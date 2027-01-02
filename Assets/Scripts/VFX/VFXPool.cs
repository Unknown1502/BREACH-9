using UnityEngine;

namespace Breach.VFX
{
    // Pooled tracers, debris chips and flash lights. Nothing is instantiated after Awake.
    [DisallowMultipleComponent]
    public sealed class VFXPool : MonoBehaviour
    {
        private const int TracerCount = 16;
        private const int ChipCount = 160;
        private const int FlashCount = 6;
        private const float TracerLife = 0.07f;
        private const float FlashLife = 0.06f;

        [SerializeField] private Material tracerMaterial;
        [SerializeField] private Material chipMaterial;
        [SerializeField] private Mesh chipMesh;

        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        private readonly LineRenderer[] _tracers = new LineRenderer[TracerCount];
        private readonly float[] _tracerTime = new float[TracerCount];
        private readonly Transform[] _chips = new Transform[ChipCount];
        private readonly Renderer[] _chipRenderers = new Renderer[ChipCount];
        private readonly Vector3[] _chipVelocity = new Vector3[ChipCount];
        private readonly float[] _chipTime = new float[ChipCount];
        private readonly Light[] _flashes = new Light[FlashCount];
        private readonly float[] _flashTime = new float[FlashCount];
        private MaterialPropertyBlock _block;
        private int _nextTracer;
        private int _nextChip;
        private int _nextFlash;

        public static VFXPool Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
            _block = new MaterialPropertyBlock();
            for (int i = 0; i < TracerCount; i++)
            {
                LineRenderer line = new GameObject("Tracer").AddComponent<LineRenderer>();
                line.transform.SetParent(transform, false);
                line.sharedMaterial = tracerMaterial;
                line.positionCount = 2;
                line.startWidth = 0.004f;
                line.endWidth = 0.011f;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.enabled = false;
                _tracers[i] = line;
            }

            for (int i = 0; i < ChipCount; i++)
            {
                GameObject chip = new GameObject("Chip", typeof(MeshFilter), typeof(MeshRenderer));
                chip.transform.SetParent(transform, false);
                chip.GetComponent<MeshFilter>().sharedMesh = chipMesh;
                _chipRenderers[i] = chip.GetComponent<Renderer>();
                _chipRenderers[i].sharedMaterial = chipMaterial;
                _chipRenderers[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                chip.SetActive(false);
                _chips[i] = chip.transform;
            }

            for (int i = 0; i < FlashCount; i++)
            {
                Light flash = new GameObject("Flash").AddComponent<Light>();
                flash.transform.SetParent(transform, false);
                flash.type = LightType.Point;
                flash.enabled = false;
                _flashes[i] = flash;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void Tracer(Vector3 from, Vector3 to)
        {
            LineRenderer line = _tracers[_nextTracer];
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            line.enabled = true;
            _tracerTime[_nextTracer] = TracerLife;
            _nextTracer = (_nextTracer + 1) % TracerCount;
        }

        // A stretch above 1 makes splinters of the chips.
        public void Burst(Vector3 position, Vector3 normal, Color color, int count, float speed, float size,
            float stretch = 1f)
        {
            for (int i = 0; i < count; i++)
            {
                int slot = _nextChip;
                _nextChip = (_nextChip + 1) % ChipCount;
                Transform chip = _chips[slot];
                chip.position = position;
                chip.rotation = Random.rotation;
                float width = size * Random.Range(0.5f, 1.4f);
                chip.localScale = new Vector3(width, width, width * stretch);
                _chipVelocity[slot] = (normal + Random.insideUnitSphere * 0.9f) * (speed * Random.Range(0.4f, 1.2f));
                _chipTime[slot] = Random.Range(0.35f, 0.8f);
                _chipRenderers[slot].GetPropertyBlock(_block);
                _block.SetColor(ColorId, color);
                _block.SetColor(EmissionId, color * 0.25f);
                _chipRenderers[slot].SetPropertyBlock(_block);
                chip.gameObject.SetActive(true);
            }
        }

        public void Flash(Vector3 position, Color color, float range)
        {
            Light flash = _flashes[_nextFlash];
            flash.transform.position = position;
            flash.color = color;
            flash.range = range;
            flash.intensity = 1.7f;
            flash.enabled = true;
            _flashTime[_nextFlash] = FlashLife;
            _nextFlash = (_nextFlash + 1) % FlashCount;
        }

        public void Clear()
        {
            for (int i = 0; i < TracerCount; i++)
            {
                _tracerTime[i] = 0f;
                _tracers[i].enabled = false;
            }

            for (int i = 0; i < ChipCount; i++)
            {
                _chipTime[i] = 0f;
                _chips[i].gameObject.SetActive(false);
            }

            for (int i = 0; i < FlashCount; i++)
            {
                _flashTime[i] = 0f;
                _flashes[i].enabled = false;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < TracerCount; i++)
            {
                if (_tracerTime[i] > 0f && (_tracerTime[i] -= Time.unscaledDeltaTime) <= 0f)
                {
                    _tracers[i].enabled = false;
                }
            }

            for (int i = 0; i < ChipCount; i++)
            {
                if (_chipTime[i] <= 0f)
                {
                    continue;
                }

                _chipTime[i] -= dt;
                if (_chipTime[i] <= 0f)
                {
                    _chips[i].gameObject.SetActive(false);
                    continue;
                }

                _chipVelocity[i].y -= 9.8f * dt;
                Vector3 position = _chips[i].position + _chipVelocity[i] * dt;
                if (position.y < 0.02f)
                {
                    position.y = 0.02f;
                    _chipVelocity[i] = Vector3.zero;
                }

                _chips[i].position = position;
            }

            for (int i = 0; i < FlashCount; i++)
            {
                if (_flashTime[i] > 0f && (_flashTime[i] -= Time.unscaledDeltaTime) <= 0f)
                {
                    _flashes[i].enabled = false;
                }
            }
        }
    }
}
