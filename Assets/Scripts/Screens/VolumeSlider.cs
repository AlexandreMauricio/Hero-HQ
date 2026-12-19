using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HeroHQ.Screens
{
    /// <summary>
    /// The v3 slider (UI Kit <i>Settings panel with sound</i>): a row with a label, a trough with a blue fill and a round thumb, and
    /// the number, 0–100. A touch anywhere on the trough's row moves the thumb there and starts the drag; the finger may then
    /// leave the row. The finger that started it is the only one that counts. The press methods are public so a test can drag.
    /// </summary>
    public sealed class VolumeSlider : MonoBehaviour, IPointerDownHandler, IInitializePotentialDragHandler, IDragHandler, IPointerUpHandler
    {
        /// <summary>From the panel's left edge (the row is as wide as the panel): the trough, and the thumb's centre at 0 and 100.</summary>
        public const float Height = 120, TroughX = 258, TroughWidth = 750, TroughHeight = 40, ThumbFrom = 302, ThumbTo = 964, ThumbSize = 88,
                           TouchPast = 20, FillInset = 5, NumberRight = 1092;
        static readonly Color PaleSteel = new Color32(170, 182, 206, 255);

        /// <summary>The value moved, by the finger only.</summary>
        public Action<int> Changed;
        /// <summary>A drag passed a multiple of ten.</summary>
        public Action PassedTen;
        /// <summary>The finger lifted, or the panel closed under it.</summary>
        public Action<int> Released;

        public int Value { get; private set; }
        public bool Dragging => finger.HasValue;
        public Image Thumb { get; private set; }
        public Image Fill { get; private set; }
        public Text Label { get; private set; }
        public Text Number { get; private set; }
        public RectTransform Touch { get; private set; }

        int? finger;

        /// <summary>Builds the row in <paramref name="panel"/>, its top <paramref name="y"/> under the panel's.</summary>
        internal static VolumeSlider Build(RectTransform panel, string label, float y)
        {
            var row = BattleView.NewRect(label, panel);
            SettingsPanel.Place(row, 0, y, SettingsPanel.BoxWidth, Height);

            var touch = BattleView.Panel("Touch", row, Color.clear);
            touch.raycastTarget = true;
            SettingsPanel.Place(touch.rectTransform, TroughX - TouchPast, 0, TroughWidth + 2 * TouchPast, Height);
            var slider = touch.gameObject.AddComponent<VolumeSlider>();
            slider.Touch = touch.rectTransform;

            slider.Label = SettingsPanel.Tab(row, label, (Height - SettingsPanel.TabHeight) / 2);
            var trough = BattleView.NewRect("Trough", row);
            SettingsPanel.Place(trough, TroughX, (Height - TroughHeight) / 2, TroughWidth, TroughHeight);
            BattleView.Kit("Track", trough, "v3_slider_track", 6, BattleView.Track).raycastTarget = false;
            slider.Fill = BattleView.Kit("Fill", trough, "v3_slider_fill", 0, BattleView.Blue);
            slider.Fill.raycastTarget = false;
            var thumb = BattleView.NewRect("Thumb", row);
            SettingsPanel.Place(thumb, 0, (Height - ThumbSize) / 2, ThumbSize, ThumbSize);
            slider.Thumb = BattleView.Kit("Face", thumb, "v3_slider_thumb", 16, BattleView.Grey);
            slider.Thumb.raycastTarget = false;
            slider.Number = BattleView.Label("Number", row, "", 48, Color.white, TextAnchor.MiddleRight);
            SettingsPanel.Place(slider.Number.rectTransform, TroughX + TroughWidth, 0, NumberRight - TroughX - TroughWidth, Height);
            return slider;
        }

        /// <summary>Shows a value, 0–100. Tells nobody.</summary>
        public void Show(int value)
        {
            Value = value;
            var centre = Mathf.Lerp(ThumbFrom, ThumbTo, value / 100f);
            var thumb = (RectTransform)Thumb.transform.parent;
            thumb.anchoredPosition = new Vector2(centre - ThumbSize / 2, thumb.anchoredPosition.y);
            SettingsPanel.Place(Fill.rectTransform, FillInset, FillInset, centre - TroughX - FillInset, TroughHeight - 2 * FillInset);
            Fill.gameObject.SetActive(value > 0);
            BattleView.SetKit(Thumb, Dragging ? "v3_slider_thumb_on" : "v3_slider_thumb");
            Number.text = value == 0 ? "OFF" : value.ToString();
            Number.color = Dragging ? BattleView.SkillGold : value == 0 ? PaleSteel : Color.white;
        }

        public void OnPointerDown(PointerEventData e) => Press(e.pointerId, RowX(e));
        public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;   // the thumb follows from the first pixel
        public void OnDrag(PointerEventData e) => Move(e.pointerId, RowX(e));
        public void OnPointerUp(PointerEventData e) => Lift(e.pointerId);

        float RowX(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Touch, e.position, e.pressEventCamera, out var local);
            return local.x - Touch.rect.xMin + TroughX - TouchPast;
        }

        public void Press(int id, float rowX)
        {
            if (Dragging) return;
            finger = id;
            Set(ValueAt(rowX));
        }

        public void Move(int id, float rowX)
        {
            if (finger != id) return;
            var before = Value;
            Set(ValueAt(rowX));
            if (before / 10 != Value / 10) PassedTen?.Invoke();
        }

        public void Lift(int id)
        {
            if (finger != id) return;
            finger = null;
            Show(Value);
            Released?.Invoke(Value);
        }

        // The panel closed under the finger: the value is kept.
        void OnDisable() => OnPanelClosed();

        /// <summary>Public for the test: outside play mode Unity calls no OnDisable.</summary>
        public void OnPanelClosed()
        {
            if (finger.HasValue) Lift(finger.Value);
        }

        static int ValueAt(float rowX) => Mathf.RoundToInt(100 * Mathf.InverseLerp(ThumbFrom, ThumbTo, rowX));

        void Set(int value)
        {
            var moved = value != Value;
            Show(value);
            if (moved) Changed?.Invoke(value);
        }
    }
}
