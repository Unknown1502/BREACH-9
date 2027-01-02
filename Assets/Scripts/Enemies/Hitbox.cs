using UnityEngine;

namespace Breach.Enemies
{
    // Marks a bullet volume on one body part, so hits follow crouching, leaning and knockdowns.
    public sealed class Hitbox : MonoBehaviour
    {
        [SerializeField] private bool head;

        public bool IsHead { get { return head; } }
    }
}
