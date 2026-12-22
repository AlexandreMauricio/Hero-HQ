using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HeroHQ.Screens
{
    /// <summary>
    /// The inked slider (01 Vision <i>Ink look</i>, step 5): a row with a label, a trough with a blue fill and a round thumb, and
    /// the number, 0–100. A touch anywhere on the trough's row moves the thumb there and starts the drag; the finger may then
    /// leave the row. The finger that started it is the only one that counts. The press methods are public so a test can drag.
    /// </summary>
    public sealed class VolumeSlider : MonoBehaviour, IPointerDownHandler, IInitializePotentialDragHandler, IDragHandler, IPointerUpHandler
    {
        /// <summary>From the panel's left edge (the row is as wide as the panel): the trough, and the thumb's centre at 0 and 100.</summary>
        public const float Height = 120, TroughX = 258, TroughWidth = 750, ThumbFrom = 302, ThumbTo = 964, ThumbSize = 84,
                           TouchPast = 20, NumberRight = 1094;
        static readonly Color OffGrey = new Color32(176, 176, 184, 255);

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

            slider.Label = SettingsPanel.SectionWord(row, label, Height / 2);
            SettingsPanel.Ink("Trough", row, "ink_slider_trough", TroughX + TroughWidth / 2, Height / 2, 766, 46, BattleView.Track);
            slider.Fill = SettingsPanel.Ink("Fill", row, "ink_slider_fill", TroughX + TroughWidth / 2, Height / 2, TroughWidth, 30, BattleView.Blue);
            slider.Fill.type = Image.Type.Filled;   // the picture never stretches: it is cut at the thumb's middle
            slider.Fill.fillMethod = Image.FillMethod.Horizontal;
            slider.Thumb = SettingsPanel.Ink("Thumb", row, "ink_knob", ThumbFrom, Height / 2, ThumbSize, ThumbSize, BattleView.Grey);
            slider.Number = BattleView.Label("Number", row, "", 54, BattleView.InkBone, TextAnchor.MiddleRight);
            SettingsPanel.Place(slider.Number.rectTransform, TroughX + TroughWidth, 0, NumberRight - TroughX - TroughWidth, Height);
            return slider;
        }

        /// <summary>Shows a value, 0–100. Tells nobody.</summary>
        public void Show(int value)
        {
            Value = value;
            var centre = Mathf.Lerp(ThumbFrom, ThumbTo, value / 100f);
            Thumb.rectTransform.anchoredPosition = new Vector2(centre, -Height / 2);
            Fill.fillAmount = (centre - TroughX) / TroughWidth;
            Fill.gameObject.SetActive(value > 0);
            BattleView.SetKit(Thumb, Dragging ? "ink_knob_held" : "ink_knob");
            Number.text = value == 0 ? "OFF" : value.ToString();
            Number.color = Dragging ? SettingsPanel.InkGold : value == 0 ? OffGrey : BattleView.InkBone;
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
