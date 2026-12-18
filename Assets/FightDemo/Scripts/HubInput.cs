using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace RhythmHunter.FightDemo
{
    // A standalone HID Joy-Con may be a Joystick rather than a Gamepad.
    internal static class HubInput
    {
        public static Vector2 Stick(bool joystickOnly=false)
        {
            Vector2 strongest = Vector2.zero;
            void Read(Vector2 v) { if (v.sqrMagnitude>strongest.sqrMagnitude) strongest=v; }
            if (!joystickOnly)
                foreach (var pad in Gamepad.all)
                {
                    Read(pad.leftStick.ReadValue());
                    Read(pad.rightStick.ReadValue());
                    Read(pad.dpad.ReadValue());
                }
            foreach (var joy in Joystick.all)
            {
                if (joy.stick!=null) Read(joy.stick.ReadValue());
                foreach (var child in joy.children)
                    if (child is DpadControl hat) Read(hat.ReadValue());
            }
            return strongest;
        }

        static ButtonControl Button(Joystick joy,int n)
        {
            if (n==0 && joy.trigger!=null) return joy.trigger;
            int index=joy.trigger!=null ? 1 : 0;
            foreach (var child in joy.children)
                if (child is ButtonControl b && b!=joy.trigger && !b.synthetic && index++==n) return b;
            return null;
        }

        public static bool Press(int index,bool held=false)
        {
            foreach (var joy in Joystick.all)
            {
                var button = Button(joy,index);
                if (button!=null && (held ? button.isPressed : button.wasPressedThisFrame)) return true;
            }
            return false;
        }

        public static bool SpacePressed => Keyboard.current?.spaceKey.wasPressedThisFrame==true;
        public static bool Confirm => SpacePressed || Press(0) || Gamepad.current?.buttonSouth.wasPressedThisFrame==true;
        public static bool Back => Press(1) || Gamepad.current?.buttonEast.wasPressedThisFrame==true ||
            Keyboard.current?.escapeKey.wasPressedThisFrame==true;
        public static bool Pause => Press(2) || Gamepad.current?.startButton.wasPressedThisFrame==true;

        public static Vector2Int Direction(Vector2 v)
        {
            if (v.sqrMagnitude<.30f) return default;
            return Mathf.Abs(v.x)>Mathf.Abs(v.y) ? new Vector2Int(v.x>0 ? 1 : -1,0)
                : new Vector2Int(0,v.y>0 ? 1 : -1);
        }

        public static Vector2Int Step(Vector2 v,ref bool held)
        {
            if (v.sqrMagnitude<.09f) held=false;
            if (held) return default;
            var direction=Direction(v);
            held=direction!=default;
            return direction;
        }
    }
}
