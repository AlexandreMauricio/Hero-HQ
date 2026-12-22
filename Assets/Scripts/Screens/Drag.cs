using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HeroHQ.Screens
{
    /// <summary>
    /// Dragging a box with a finger (team select, 02 GDD 17.2, OWNER board grill Q16; 03 Architecture 8.3 C3). Unity's
    /// EventSystem already knows when a finger that went down on a box has moved far enough to be a drag (its built-in
    /// "drag threshold", 10 px by default) and tells this script through the three <c>I…DragHandler</c> interfaces; no
    /// package is needed. The script only passes the finger's screen point on: whoever builds the box decides what the drag
    /// means (<see cref="TeamSelectView"/> calls <see cref="TeamPicker.Drop"/> where the finger lifts).
    ///
    /// In a list that scrolls (<see cref="Scroller"/>: team select's roster, card 137) the first move decides: mostly up or
    /// down scrolls the list, a pull to the left picks the hero up. A finger that scrolls and then leaves the list on its
    /// left also picks the hero up. A list with nothing to scroll picks up in every direction.
    ///
    /// A drag is never also a tap or a hold: when it starts it cancels the hold that was counting (<see cref="Hold.Cancel"/>),
    /// and the click Unity may send when the finger lifts is swallowed through <see cref="ConsumeClick"/>, the same way
    /// <see cref="Hold"/> swallows the click after a hold. A drag that starts while a hold's card is open does nothing (the
    /// hold places nothing). <see cref="Begin"/>, <see cref="Move"/> and <see cref="End"/> are public so a test can drag
    /// without a mouse.
    /// </summary>
    public sealed class Drag : MonoBehaviour, IPointerDownHandler, IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        /// <summary>The drag started at this screen point. Return false to refuse it (nothing to drag there).</summary>
        public Func<Vector2, bool> Began;
        /// <summary>The finger moved to this screen point.</summary>
        public Action<Vector2> Moved;
        /// <summary>The finger lifted at this screen point.</summary>
        public Action<Vector2> Ended;

        /// <summary>The list this box stands in, if it can scroll.</summary>
        public ScrollRect Scroller;
        /// <summary>The finger is scrolling the list.</summary>
        public bool Scrolling { get; private set; }

        /// <summary>A drag is under way.</summary>
        public bool Dragging { get; private set; }

        bool swallowClick;

        // A new press clears a click left over from a drag that Unity sent no click for.
        public void OnPointerDown(PointerEventData e) => Press();
        // A finger on a list that is still rolling stops it.
        public void OnInitializePotentialDrag(PointerEventData e)
        {
            if (Scroller == null) return;
            if (Mathf.Abs(Scroller.velocity.y) > StillRolling) swallowClick = true;   // that tap only stopped the list
            Scroller.OnInitializePotentialDrag(e);
        }

        const float StillRolling = 60;

        public void OnBeginDrag(PointerEventData e)
        {
            var hold = GetComponent<Hold>();
            var moved = e.position - e.pressPosition;
            var pulledLeft = -moved.x > Mathf.Abs(moved.y);
            if (Scroller == null || !Scroller.vertical || pulledLeft || (hold != null && hold.Fired))
            {
                Begin(e.position);
                return;
            }
            if (hold != null) hold.Cancel();
            swallowClick = Scrolling = true;
            Scroller.OnBeginDrag(e);
        }

        public void Press() => swallowClick = false;
        public void OnDrag(PointerEventData e)
        {
            if (Scrolling && LeftTheList(e))
            {
                StopScrolling(e);
                Begin(e.position);
            }
            if (Scrolling) Scroller.OnDrag(e);
            else Move(e.position);
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (Scrolling) StopScrolling(e);
            else End(e.position);
        }

        bool LeftTheList(PointerEventData e)
        {
            var list = Scroller.viewport;
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(list, e.position, e.pressEventCamera, out var at) && at.x < list.rect.xMin;
        }

        void StopScrolling(PointerEventData e)
        {
            Scrolling = false;
            Scroller.OnEndDrag(e);
        }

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
