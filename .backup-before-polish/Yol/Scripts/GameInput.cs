using UnityEngine;
using UnityEngine.InputSystem;

namespace Yol.Game
{
    // One place that merges keyboard, mouse and the on-screen touch controls.
    public sealed class GameInput : MonoBehaviour
    {
        // Touch widgets write into these.
        public TouchStick Stick;
        public TouchButton Gas, Brake, Handbrake, Enter;
        public LookPad Look;

        public Vector2 Move { get; private set; }        // x: right, y: forward (-1..1)
        public Vector2 LookDelta { get; private set; }   // degrees this frame
        public float Throttle { get; private set; }      // +1 gas, -1 brake/reverse
        public bool HandbrakeHeld { get; private set; }
        public bool Run { get; private set; }
        public bool TogglePressed { get; private set; }
        public bool ToggleTouchPressed { get; private set; }

        void Update()
        {
            Vector2 move = Vector2.zero; Vector2 look = Vector2.zero;
            float gas = 0, brake = 0; bool hand = false, run = false, toggle = false;

            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) { move.y += 1; gas = 1; }
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) { move.y -= 1; brake = 1; }
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1;
                hand = kb.spaceKey.isPressed;
                run = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                toggle = kb.fKey.wasPressedThisFrame;
            }
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed) look += mouse.delta.ReadValue() * 0.18f;

            if (Stick != null && Stick.Value.sqrMagnitude > 0.0004f) { move += Stick.Value; if (Stick.Value.magnitude > 0.92f) run = true; }
            if (Look != null) look += Look.ConsumeDelta() * 0.22f;
            if (Gas != null && Gas.Held) gas = 1;
            if (Brake != null && Brake.Held) brake = 1;
            if (Handbrake != null && Handbrake.Held) hand = true;
            ToggleTouchPressed = Enter != null && Enter.ConsumePressed();
            if (ToggleTouchPressed) toggle = true;

            Move = Vector2.ClampMagnitude(move, 1f);
            LookDelta = look;
            Throttle = Mathf.Clamp(gas - brake, -1f, 1f);
            HandbrakeHeld = hand; Run = run; TogglePressed = toggle;
        }
    }
}
