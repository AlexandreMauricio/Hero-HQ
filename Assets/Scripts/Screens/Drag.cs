using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace HeroHQ.Screens
{
    /// <summary>
    /// Dragging a box with a finger (team select, 02 GDD 17.2, OWNER board grill Q16; 03 Architecture 8.3 C3). Unity's
    /// EventSystem already knows when a finger that went down on a box has moved far enough to be a drag (its built-in
    /// "drag threshold", 10 px by default) and tells this script through the three <c>I…DragHandler</c> interfaces; no
    /// package is needed. The script only passes the finger's screen point on: whoever builds the box decides what the drag
    /// means (<see cref="TeamSelectView"/> calls <see cref="TeamPicker.Drop"/> where the finger lifts).
    ///
    /// A drag is never also a tap or a hold: when it starts it cancels the hold that was counting (<see cref="Hold.Cancel"/>),
    /// and the click Unity may send when the finger lifts is swallowed through <see cref="ConsumeClick"/>, the same way
    /// <see cref="Hold"/> swallows the click after a hold. A drag that starts while a hold's card is open does nothing (the
    /// hold places nothing). <see cref="Begin"/>, <see cref="Move"/> and <see cref="End"/> are public so a test can drag
    /// without a mouse.
    /// </summary>
    public sealed class Drag : MonoBehaviour, IPointerDownHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        /// <summary>The drag started at this screen point. Return false to refuse it (nothing to drag there).</summary>
        public Func<Vector2, bool> Began;
        /// <summary>The finger moved to this screen point.</summary>
        public Action<Vector2> Moved;
        /// <summary>The finger lifted at this screen point.</summary>
        public Action<Vector2> Ended;

        /// <summary>A drag is under way.</summary>
        public bool Dragging { get; private set; }

        bool swallowClick;

        // A new press clears a click left over from a drag that Unity sent no click for.
        public void OnPointerDown(PointerEventData e) => Press();
        public void OnBeginDrag(PointerEventData e) => Begin(e.position);

        public void Press() => swallowClick = false;
        public void OnDrag(PointerEventData e) => Move(e.position);
        public void OnEndDrag(PointerEventData e) => End(e.position);

        public void Begin(Vector2 screen)
        {
            var hold = GetComponent<Hold>();
            if (hold != null && hold.Fired) return;   // the card is open: a hold places nothing
            if (hold != null) hold.Cancel();
            swallowClick = true;
            Dragging = Began == null || Began(screen);
        }

        public void Move(Vector2 screen)
        {
            if (Dragging) Moved?.Invoke(screen);
        }

        public void End(Vector2 screen)
        {
            if (!Dragging) return;
            Dragging = false;
            Ended?.Invoke(screen);
        }

        /// <summary>Asked by the box's click listener: true when this click is the end of a drag, so it must do nothing.</summary>
        public bool ConsumeClick()
        {
            var was = swallowClick;
            swallowClick = false;
            return was;
        }
    }
}
