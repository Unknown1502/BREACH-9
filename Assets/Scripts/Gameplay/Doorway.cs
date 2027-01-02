using UnityEngine;

namespace Breach.Gameplay
{
    // A double door. DualDoorBreach opens it; this component remembers closed and swings it shut.
    // Local +Z points into the room the door leads to.
    [DisallowMultipleComponent]
    public sealed class Doorway : MonoBehaviour
    {
        [SerializeField] private Transform leftLeaf;
        [SerializeField] private Transform rightLeaf;

        private Quaternion _leftClosed;
        private Quaternion _rightClosed;
        private Vector3 _leftPosition;
        private Vector3 _rightPosition;
        private bool _cached;
        private bool _closing;

        public Transform LeftLeaf { get { return leftLeaf; } }
        public Transform RightLeaf { get { return rightLeaf; } }

        public bool IsClosed
        {
            get
            {
                Cache();
                return Quaternion.Angle(leftLeaf.localRotation, _leftClosed) < 0.5f &&
                       Quaternion.Angle(rightLeaf.localRotation, _rightClosed) < 0.5f;
            }
        }

        private void Awake()
        {
            Cache();
        }

        private void Update()
        {
            if (!_closing)
            {
                return;
            }

            float step = 320f * Time.unscaledDeltaTime;
            leftLeaf.localRotation = Quaternion.RotateTowards(leftLeaf.localRotation, _leftClosed, step);
            rightLeaf.localRotation = Quaternion.RotateTowards(rightLeaf.localRotation, _rightClosed, step);
            if (IsClosed)
            {
                SnapClosed();
            }
        }

        // Signed distance past the door plane, towards the destination room.
        public float DepthOf(Vector3 worldPosition)
        {
            return transform.InverseTransformPoint(worldPosition).z;
        }

        public void Close()
        {
            Cache();
            _closing = true;
        }

        public void SnapClosed()
        {
            Cache();
            _closing = false;
            leftLeaf.localRotation = _leftClosed;
            rightLeaf.localRotation = _rightClosed;
            leftLeaf.localPosition = _leftPosition;
            rightLeaf.localPosition = _rightPosition;
        }

        private void Cache()
        {
            if (_cached)
            {
                return;
            }

            _leftClosed = leftLeaf.localRotation;
            _rightClosed = rightLeaf.localRotation;
            _leftPosition = leftLeaf.localPosition;
            _rightPosition = rightLeaf.localPosition;
            _cached = true;
        }
    }
}
