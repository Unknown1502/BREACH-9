using System.Collections.Generic;
using UnityEngine;

namespace Breach.Core
{
    public interface IBreachInput
    {
        bool GetKey(KeyCode key);
        bool GetKeyDown(KeyCode key);
        bool GetMouseButton(int button);
        bool GetMouseButtonDown(int button);
        float GetAxisRaw(string axis);
        bool AnyInput { get; }
    }

    public sealed class UnityBreachInput : IBreachInput
    {
        public bool GetKey(KeyCode key) { return Input.GetKey(key); }
        public bool GetKeyDown(KeyCode key) { return Input.GetKeyDown(key); }
        public bool GetMouseButton(int button) { return Input.GetMouseButton(button); }
        public bool GetMouseButtonDown(int button) { return Input.GetMouseButtonDown(button); }
        public float GetAxisRaw(string axis) { return Input.GetAxisRaw(axis); }

        public bool AnyInput
        {
            get
            {
                return Input.anyKeyDown || Input.GetAxisRaw("Mouse X") != 0f || Input.GetAxisRaw("Mouse Y") != 0f;
            }
        }
    }

    // Deterministic input for PlayMode tests and screenshot capture. A press lasts one frame.
    public sealed class ScriptedInput : IBreachInput
    {
        private readonly HashSet<KeyCode> _held = new HashSet<KeyCode>();
        private readonly Dictionary<KeyCode, int> _pressed = new Dictionary<KeyCode, int>();
        private int _mouseDownFrame = -1;

        public Vector2 MouseDelta;

        public void Hold(KeyCode key) { _held.Add(key); }
        public void Release(KeyCode key) { _held.Remove(key); }
        public void ReleaseAll() { _held.Clear(); _pressed.Clear(); MouseDelta = Vector2.zero; }
        // Applies on the next frame so every script sees it regardless of execution order.
        public void Press(KeyCode key) { _pressed[key] = Time.frameCount + 1; }
        public void Click() { _mouseDownFrame = Time.frameCount + 1; }

        public bool GetKey(KeyCode key) { return _held.Contains(key); }

        public bool GetKeyDown(KeyCode key)
        {
            int frame;
            return _pressed.TryGetValue(key, out frame) && frame == Time.frameCount;
        }

        public bool GetMouseButton(int button) { return button == 0 && _mouseDownFrame == Time.frameCount; }
        public bool GetMouseButtonDown(int button) { return GetMouseButton(button); }

        public float GetAxisRaw(string axis)
        {
            return axis == "Mouse X" ? MouseDelta.x : axis == "Mouse Y" ? MouseDelta.y : 0f;
        }

        public bool AnyInput
        {
            get { return MouseDelta != Vector2.zero || _mouseDownFrame == Time.frameCount; }
        }
    }

    public static class BreachInput
    {
        private static IBreachInput _current;

        public static IBreachInput Current
        {
            get { return _current ?? (_current = new UnityBreachInput()); }
            set { _current = value; }
        }
    }

    public static class GameLayers
    {
        public const int Level = 8;
        public const int Prop = 9;
        public const int Actor = 10;
        // Full-size trigger volumes that bullets test against; CharacterController queries run about 20% small.
        public const int Hitbox = 11;
        // Ragdolled bodies: solid against the room, ignored by bullets and by the living.
        public const int Corpse = 12;
        // Unity's "Ignore Raycast" layer, used by the player and the first-person arms.
        public const int Player = 2;
        // Walls, floors and furniture: what enemies path around.
        public const int LevelMask = 1 << Level;
        // What blocks sight and attacks: the level plus closed doors (Default layer).
        public const int SightMask = (1 << Level) | 1;
    }
}
