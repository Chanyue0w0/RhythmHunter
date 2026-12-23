using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace RhythmHunter.FightDemo
{
    // Keep pointer and submit in Unity, but consume each directional input only once.
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class FightMenuNavigation : MonoBehaviour
    {
        public bool Ready { get; set; } = true;
        public bool Armed { get; private set; }
        public Button InitialFocus { get; set; }
        // For short menus: use only Link targets, one step per press or stick deflection.
        public bool SingleStepLinks { get; set; }
        System.Collections.Generic.Dictionary<(Button,Vector2),Button> links;
        public void Link(Button from,Vector2 direction,Button to)
        {
            links ??= new();
            links[(from,direction)] = to;
        }
        public void Line(Vector2 direction, params Button[] items)
        {
            for (int i=1; i<items.Length; i++)
            {
                Link(items[i-1],direction,items[i]);
                Link(items[i],-direction,items[i-1]);
            }
        }
        CanvasGroup group;
        Button[] buttons;
        bool stickHeld;
        int releasedFrame = -1;
        public static bool ConfirmHeld => (Gamepad.current?.buttonSouth.isPressed ?? false) ||
            (Keyboard.current?.enterKey.isPressed ?? false) || (Keyboard.current?.spaceKey.isPressed ?? false);
        void EnsureGroup()
        {
            // Unity's missing/destroyed objects must use its overloaded null check, not ??.
            if (!group) group = GetComponent<CanvasGroup>();
            if (!group) group = gameObject.AddComponent<CanvasGroup>();
        }
        void OnEnable()
        {
            EnsureGroup();
            stickHeld = HubInput.Direction(HubInput.Stick()) != default;
            Armed = false;
            releasedFrame = -1;
            group.interactable = false;
            group.blocksRaycasts = true;
        }
        void Update()
        {
            EnsureGroup();
            AdvanceConfirmation(ConfirmHeld || HubInput.Press(0,true), Time.frameCount);
            group.interactable = Armed;
            group.blocksRaycasts = true; // Never click through a locked menu.
            var events = EventSystem.current;
            if (!events) return;
            if (!Armed)
            {
                if (events.currentSelectedGameObject && events.currentSelectedGameObject.transform.IsChildOf(transform))
                    events.SetSelectedGameObject(null);
                return;
            }
            buttons ??= GetComponentsInChildren<Button>(true);
            Button first = Eligible(InitialFocus) ? InitialFocus : null;
            foreach (var button in buttons)
            {
                if (!Eligible(button)) continue;
                if (!first) first = button;
                // Empty explicit links prevent the UI module from repeating a move on the next frame.
                button.navigation = new Navigation { mode = Navigation.Mode.Explicit };
            }
            var selected = events.currentSelectedGameObject;
            if (first && (!selected || !selected.transform.IsChildOf(transform) || !Eligible(selected.GetComponent<Button>())))
                events.SetSelectedGameObject(first.gameObject);
            var focus = events.currentSelectedGameObject;
            if (!focus || !focus.transform.IsChildOf(transform)) return;
            var current = focus.GetComponent<Button>();
            if (!Eligible(current)) return;
            var step = HubInput.Step(HubInput.Stick(),ref stickHeld);
            var kb = Keyboard.current;
            if (kb!=null)
            {
                if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) step=Vector2Int.up;
                else if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) step=Vector2Int.down;
                else if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) step=Vector2Int.left;
                else if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) step=Vector2Int.right;
            }
            if (step!=Vector2Int.zero)
            {
                var next = Nearest(current,step);
                if (next) events.SetSelectedGameObject(next.gameObject);
            }
            else if (HubInput.Press(0) || HubInput.SpacePressed)
            {
                // The UI module submits later in this frame when its action already handled the key.
                if (events.currentInputModule is InputSystemUIInputModule module &&
                    module.submit?.action?.WasPerformedThisFrame() == true) return;
                if (current.IsInteractable()) current.OnSubmit(new BaseEventData(events));
            }
        }
        private void AdvanceConfirmation(bool held, int frame)
        {
            if (!Ready) { Armed = false; releasedFrame = -1; }
            else if (!Armed)
            {
                if (held) releasedFrame = -1;
                else if (releasedFrame < 0) releasedFrame = frame;
                else if (frame > releasedFrame) Armed = true;
            }
        }
        bool Eligible(Button button) => button && button.gameObject.activeInHierarchy && button.interactable;
        Button Nearest(Button source, Vector2 direction)
        {
            if (links!=null && links.TryGetValue((source,direction),out var target) && Eligible(target))
                return target;
            if (SingleStepLinks) return null;
            Button nearest = null; float best = float.PositiveInfinity;
            foreach (var candidate in buttons)
            {
                if (candidate == source || !Eligible(candidate)) continue;
                Vector2 delta = transform.InverseTransformPoint(candidate.transform.position) - transform.InverseTransformPoint(source.transform.position);
                float forward = Vector2.Dot(delta, direction);
                if (forward <= .01f) continue;
                float perpendicular = Mathf.Abs(delta.x * direction.y - delta.y * direction.x);
                float score = delta.sqrMagnitude / forward + perpendicular * 2;
                if (score < best) { best = score; nearest = candidate; }
            }
            return nearest;
        }
        void OnDisable()
        {
            Armed = false; releasedFrame = -1;
            var events = EventSystem.current;
            if (events && events.currentSelectedGameObject && events.currentSelectedGameObject.transform.IsChildOf(transform))
                events.SetSelectedGameObject(null);
        }
    }
}
