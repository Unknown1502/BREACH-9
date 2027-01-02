using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Breach.VFX
{
    // Draws every shadowless point light together instead of one full-screen pass each. The lights stay
    // ordinary Light components: anything may still move, recolour or switch them.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class LampPass : MonoBehaviour
    {
        public const int MostLamps = 32;

        private static readonly int PositionId = Shader.PropertyToID("_LampPosition");
        private static readonly int ColourId = Shader.PropertyToID("_LampColour");
        private static readonly int CountId = Shader.PropertyToID("_LampCount");
        private static readonly int ClipToWorldId = Shader.PropertyToID("_LampClipToWorld");

        [SerializeField] private Material material;

        private readonly List<Light> _lamps = new List<Light>(96);
        private readonly List<int> _masks = new List<int>(96);
        private readonly Vector4[] _positions = new Vector4[MostLamps];
        private readonly Vector4[] _colours = new Vector4[MostLamps];
        private readonly Plane[] _planes = new Plane[6];
        private Camera _camera;
        private CommandBuffer _draw;
        private bool _started;

        // Lamps drawn in the last frame.
        public int Drawn { get; private set; }

        private void Start()
        {
            _started = true;
            Take();
        }

        private void OnEnable()
        {
            if (_started)
            {
                Take();
            }
        }

        private void OnDisable()
        {
            if (_draw == null)
            {
                return;
            }

            // Hand the lamps back to Unity.
            _camera.RemoveCommandBuffer(CameraEvent.AfterLighting, _draw);
            _draw.Release();
            _draw = null;
            for (int i = 0; i < _lamps.Count; i++)
            {
                if (_lamps[i] != null)
                {
                    _lamps[i].cullingMask = _masks[i];
                }
            }
        }

        private void Take()
        {
            if (material == null || !material.shader.isSupported || _draw != null)
            {
                return;
            }

            _camera = GetComponent<Camera>();
            _lamps.Clear();
            _masks.Clear();
            foreach (Light lamp in FindObjectsOfType<Light>(true))
            {
                if (lamp.type == LightType.Point && lamp.shadows == LightShadows.None)
                {
                    _lamps.Add(lamp);
                    _masks.Add(lamp.cullingMask);
                    // Lights nothing, so Unity leaves it to this pass.
                    lamp.cullingMask = 0;
                }
            }

            _draw = new CommandBuffer { name = "Breach lamps" };
            _draw.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
            _draw.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3);
            _camera.AddCommandBuffer(CameraEvent.AfterLighting, _draw);
        }

        private void OnPreRender()
        {
            if (_draw == null)
            {
                return;
            }

            GeometryUtility.CalculateFrustumPlanes(_camera, _planes);
            int count = 0;
            for (int i = 0; i < _lamps.Count && count < MostLamps; i++)
            {
                Light lamp = _lamps[i];
                if (lamp == null || !lamp.isActiveAndEnabled || lamp.intensity <= 0f)
                {
                    continue;
                }

                Vector3 at = lamp.transform.position;
                float range = lamp.range;
                if (!Reaches(at, range))
                {
                    continue;
                }

                _positions[count] = new Vector4(at.x, at.y, at.z, 1f / (range * range));
                _colours[count] = (Vector4)(lamp.color.linear * Mathf.GammaToLinearSpace(lamp.intensity));
                count++;
            }

            Drawn = count;
            material.SetInt(CountId, count);
            material.SetVectorArray(PositionId, _positions);
            material.SetVectorArray(ColourId, _colours);
            Matrix4x4 clip = GL.GetGPUProjectionMatrix(_camera.projectionMatrix, true) * _camera.worldToCameraMatrix;
            material.SetMatrix(ClipToWorldId, clip.inverse);
        }

        private bool Reaches(Vector3 at, float range)
        {
            for (int i = 0; i < _planes.Length; i++)
            {
                if (_planes[i].GetDistanceToPoint(at) < -range)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
