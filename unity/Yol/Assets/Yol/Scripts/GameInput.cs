using UnityEngine;
using UnityEngine.InputSystem;

namespace Yol.Game
{
    // One place that merges keyboard, mouse and the on-screen touch controls.
    public sealed class GameInput : MonoBehaviour
    {
        // Touch widgets write into these.
        public TouchStick Stick;
        public TouchButton Gas, Brake, Handbrake, Enter, View, Gear, Horn, Punch, Kick, Shop;
        public bool PunchPressed, KickPressed, ShopPressed;
        public bool Reverse;                              // gear lever: D (false) or R (true)
        public SteeringWheel Wheel;
        public LookPad Look;

        public Vector2 Move { get; private set; }        // x: right, y: forward (-1..1)
        public Vector2 LookDelta { get; private set; }   // degrees this frame
        public float Throttle { get; private set; }      // +1 gas, -1 brake/reverse
        public bool HandbrakeHeld { get; private set; }
        public bool Run { get; private set; }
        public bool TogglePressed { get; private set; }
        public bool ToggleTouchPressed { get; private set; }
        public float Steer { get; private set; }         // -1 left .. +1 right, for the car
        public bool ViewPressed { get; private set; }    // switch between the outside and cabin cameras

        // Steering by turning the phone like a wheel (Settings.Tilt). Only on a phone that has an accelerometer.
        public bool TiltOn => Settings.Tilt && Accelerometer.current != null;
        float _neutral, _tilt;
        public float TiltValue => _tilt;
        const float FullLockDegrees = 28f;      // turn the phone this far for full lock

        void OnEnable() { Settings.Changed += ApplyTilt; ApplyTilt(); }
        void OnDisable() { Settings.Changed -= ApplyTilt; }

        void ApplyTilt()
        {
            if (Accelerometer.current == null) return;
            if (Settings.Tilt) { InputSystem.EnableDevice(Accelerometer.current); Calibrate(); }
            else InputSystem.DisableDevice(Accelerometer.current);
        }

        // Which way gravity pulls, across the screen: 0 = phone level, + = turned clockwise (to the right).
        // Phones disagree about the sign of the accelerometer, so the sign is read from gravity itself.
        static float Roll()
        {
            Vector3 a = Accelerometer.current.acceleration.ReadValue();
            Vector3 down = a.y > 0f ? -a : a;                  // make 'down' point the same way on every phone
            return Mathf.Asin(Mathf.Clamp(down.x / Mathf.Max(0.5f, down.magnitude), -1f, 1f)) * Mathf.Rad2Deg;
        }

        public void Calibrate() { if (Accelerometer.current != null) _neutral = Roll(); }

        public static float TiltToSteer(float rollDegrees, float neutral)
        {
            float d = rollDegrees - neutral;
            if (Mathf.Abs(d) < 1.5f) return 0f;                 // a little rest around the middle
            return Mathf.Clamp(Mathf.Sign(d) * (Mathf.Abs(d) - 1.5f) / (FullLockDegrees - 1.5f), -1f, 1f);
        }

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

            float steer = move.x;
            bool tilt = TiltOn;
            if (tilt) _tilt = Mathf.Lerp(_tilt, TiltToSteer(Roll(), _neutral), 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime)); else _tilt = 0f;
            if (Wheel != null) Wheel.External = tilt;
            if (tilt) { steer += _tilt; if (Wheel != null) Wheel.Show(_tilt * SteeringWheel.MaxAngle); }
            else if (Wheel != null && Wheel.isActiveAndEnabled) steer += Wheel.Value;
            Steer = Mathf.Clamp(steer, -1f, 1f);
            ViewPressed = (View != null && View.ConsumePressed()) || (kb != null && kb.vKey.wasPressedThisFrame);

            Move = Vector2.ClampMagnitude(move, 1f);
            LookDelta = look;
            if (Gear != null && Gear.ConsumePressed()) Reverse = !Reverse;
            if (Horn != null && Horn.ConsumePressed()) EngineSound.Horn();
            PunchPressed = (Punch != null && Punch.ConsumePressed()) || (kb != null && kb.jKey.wasPressedThisFrame);
            KickPressed = (Kick != null && Kick.ConsumePressed()) || (kb != null && kb.kKey.wasPressedThisFrame);
            ShopPressed = (Shop != null && Shop.ConsumePressed()) || (kb != null && kb.eKey.wasPressedThisFrame);
            Throttle = Mathf.Clamp(Reverse ? brake - gas : gas - brake, -1f, 1f);
            HandbrakeHeld = hand; Run = run; TogglePressed = toggle;
        }
    }
}
