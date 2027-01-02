using UnityEngine;

namespace Breach.VFX
{
    // Bloom for neon and lamps, warm grade, vignette and a little film grain.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class CameraGrade : MonoBehaviour
    {
        [SerializeField] private Material material;
        [SerializeField, Min(0f)] private float threshold = 0.85f;
        [SerializeField, Min(0f)] private float intensity = 0.8f;

        private readonly RenderTexture[] _levels = new RenderTexture[4];

        private void Awake()
        {
            QualitySettings.shadowDistance = 45f;
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.pixelLightCount = 12;
            // Six of these are drawn per shadow-casting lamp, every frame.
            QualitySettings.shadowResolution = ShadowResolution.Medium;
            // Deferred shading cannot use it; it would only make the screen buffer bigger.
            QualitySettings.antiAliasing = 0;
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (material == null)
            {
                Graphics.Blit(source, destination);
                return;
            }

            material.SetFloat("_Threshold", threshold);
            material.SetFloat("_Intensity", intensity);
            RenderTexture current = source;
            for (int i = 0; i < _levels.Length; i++)
            {
                _levels[i] = RenderTexture.GetTemporary(
                    Mathf.Max(1, source.width >> (i + 1)), Mathf.Max(1, source.height >> (i + 1)), 0, source.format);
                Graphics.Blit(current, _levels[i], material, i == 0 ? 0 : 1);
                current = _levels[i];
            }

            for (int i = _levels.Length - 2; i >= 0; i--)
            {
                _levels[i + 1].filterMode = FilterMode.Bilinear;
                Graphics.Blit(_levels[i + 1], _levels[i], material, 1);
            }

            material.SetTexture("_BloomTex", _levels[0]);
            Graphics.Blit(source, destination, material, 2);
            for (int i = 0; i < _levels.Length; i++)
            {
                RenderTexture.ReleaseTemporary(_levels[i]);
            }
        }
    }
}
