using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HeroHQ.Screens
{
    /// <summary>
    /// TAGS on team select (01 Vision <i>How search and tags work</i>, OWNER 2026-12-22; 03 Architecture 14.3): SHOW HEROES
    /// WITH, one group of plates for each kind of tag, four to a line. The groups come from <see cref="RosterFilter.Groups"/>:
    /// a new tag adds a plate, and when they don't all fit the middle scrolls while the title and the two buttons stay. A tap
    /// on a plate changes the roster beside it at once; SHOW, the cross, the dark around it and Android's back button close it.
    /// Built when the roster is, in team select's 1920 x 1080 frame.
    /// </summary>
    public sealed class TagsPanel
    {
        public static readonly Rect Place = new Rect(60, 30, 1334, 1034), Middle = new Rect(60, 142, 1334, 750);
        public const float PlateWidth = 256, PlateHeight = 120, PlateX = 232, PlateStep = 270;
        public const int PlatesInALine = 4;

        /// <summary>One tag's plate.</summary>
        public sealed class Plate
        {
            public RosterFilter.Tag Tag;
            public RectTransform Rect;
            public UnityEngine.UI.Button Button;
            public Image Back, Icon;
            public Text Name;
        }

        readonly RosterFilter filter;
        readonly List<Plate> plates = new List<Plate>();

        public RectTransform Root { get; }
        public IReadOnlyList<Plate> Plates => plates;
        public ScrollRect Scroll { get; }
        public UnityEngine.UI.Button Shade { get; }
        public UnityEngine.UI.Button Cross { get; }
        public UnityEngine.UI.Button ClearButton { get; }
        public UnityEngine.UI.Button ShowButton { get; }
        public Text ShowText { get; }

        /// <summary><paramref name="changed"/>: a tag was tapped or all were cleared; <paramref name="close"/>: put the panel away.</summary>
        public TagsPanel(Transform frame, RosterFilter filter, Action changed, Action close)
        {
            this.filter = filter;
            Root = BattleView.NewRect("Tags panel", frame);
            Root.Inset(0);
            var shade = BattleView.Panel("Shade", Root, new Color(0.047f, 0.047f, 0.07f, BattleView.FromStill(0.78f)));
            shade.rectTransform.Band(-TeamSelectView.FrameHeight, 2 * TeamSelectView.FrameHeight, -TeamSelectView.FrameWidth, -TeamSelectView.FrameWidth);
            shade.raycastTarget = true;
            Shade = TeamSelectView.MakeButton(shade.gameObject, shade);
            Shade.onClick.AddListener(() => close());

            var cloth = TeamSelectView.Art("Cloth", Root, "ink_panel", Place.x, Place.y, Place.width, Place.height, 24, TeamSelectView.Cloth);
            cloth.raycastTarget = true;   // a tap between two plates does nothing
            TeamSelectView.Label(Root, Place.x + 20, Place.y + 16, 330, "SHOW HEROES WITH");
            var cross = TeamSelectView.Box("Close", Root, Place.xMax - 60 - 60, Place.y + 54 - 60, 120, 120);
            TeamSelectView.Mark("Cross", cross, "ink_cross_red", 60, 60);
            Cross = TeamSelectView.Touch(cross, close);
            TeamSelectView.Shrinks(Cross);

            var middle = TeamSelectView.Box("Middle", Root, Middle);
            middle.gameObject.AddComponent<Image>().color = Color.clear;
            middle.gameObject.AddComponent<RectMask2D>();
            var content = TeamSelectView.Box("Groups", middle, 0, 0, Middle.width, 0);
            var y = 4f;
            foreach (var group in filter.Groups)
            {
                if (y > 4) TeamSelectView.Art("Rule", content, "ink_rule", 24, y - 8, 1276, 4, 6, TeamSelectView.Slate);
                y += 10;
                TeamSelectView.Lettered(TeamSelectView.Line("Kind", content, group[0].Kind.ToUpperInvariant(), 42, TeamSelectView.Dim, TextAnchor.MiddleLeft, 30, PlateX - 6, y + PlateHeight / 2), 0);
                for (var i = 0; i < group.Count; i++)
                    plates.Add(MakePlate(content, group[i], PlateX + i % PlatesInALine * PlateStep, y + i / PlatesInALine * PlateHeight, changed));
                y += 16 + PlateHeight * ((group.Count + PlatesInALine - 1) / PlatesInALine);
            }
            content.sizeDelta = new Vector2(Middle.width, y);
            Scroll = middle.gameObject.AddComponent<ScrollRect>();
            Scroll.viewport = middle;
            Scroll.content = content;
            Scroll.horizontal = false;
            Scroll.vertical = y > Middle.height;

            ClearButton = Foot("CLEAR", "ink_choice", 30, 300, 58, BattleView.InkBone, 2, TeamSelectView.Slate, () => { filter.ClearTags(); changed(); }, out _);
            ShowButton = Foot("SHOW", "ink_button_close", 360, Place.width - 390, 68, HeroFigure.Ink, 0, SettingsPanel.InkGold, close, out var show);
            ShowText = show;
            Root.gameObject.SetActive(false);
        }

        UnityEngine.UI.Button Foot(string words, string piece, float x, float width, int size, Color colour, float edge, Color plain, Action tapped, out Text text)
        {
            var box = TeamSelectView.Box(words, Root, Place.x + x, Place.yMax - 160, width, 130);
            TeamSelectView.Art("Stroke", box, piece, 0, 0, width, 130, 6, plain);
            text = TeamSelectView.Lettered(TeamSelectView.Line("Words", box, words, size, colour, TextAnchor.MiddleCenter, 10, width - 10, 68), edge);
            var button = TeamSelectView.Touch(box, tapped);
            TeamSelectView.Shrinks(button);
            return button;
        }

        Plate MakePlate(Transform content, RosterFilter.Tag tag, float x, float y, Action changed)
        {
            var plate = new Plate { Tag = tag, Rect = TeamSelectView.Box(tag.Name, content, x, y, PlateWidth, PlateHeight) };
            plate.Back = TeamSelectView.Art("Plate", plate.Rect, "ink_choice", 0, 6, PlateWidth, PlateHeight - 12, 5, TeamSelectView.Slate);
            var room = tag.Kind == RosterFilter.ClassKind ? 46 : 0;   // the class's symbol before its name
            plate.Name = TeamSelectView.Line("Name", plate.Rect, tag.Name, 42, BattleView.InkBone, TextAnchor.MiddleLeft, 0, PlateWidth, PlateHeight / 2 + 2);
            var words = plate.Name.preferredWidth;
            var left = (PlateWidth - words - room) / 2;
            SettingsPanel.Place(plate.Name.rectTransform, left + room, -plate.Name.rectTransform.anchoredPosition.y, words + 2, plate.Name.rectTransform.sizeDelta.y);
            if (room > 0) plate.Icon = TeamSelectView.Symbol("Icon", plate.Rect, "ink_class_" + tag.Id, left + 18, PlateHeight / 2, 40, BattleView.InkBone);
            plate.Button = TeamSelectView.Touch(plate.Rect, () => { filter.Toggle(tag); changed(); });
            return plate;
        }

        /// <summary>Gold edges round the chosen tags, and how many heroes they leave.</summary>
        public void Redraw(int heroes)
        {
            foreach (var plate in plates)
            {
                var on = System.Linq.Enumerable.Contains(filter.Chosen, plate.Tag);
                BattleView.SetKit(plate.Back, on ? "ink_team_tag_on" : "ink_choice");
                plate.Name.color = on ? SettingsPanel.InkGold : BattleView.InkBone;
                if (plate.Icon != null && plate.Icon.sprite != null) plate.Icon.color = plate.Name.color;
            }
            ShowText.text = $"SHOW {heroes} {(heroes == 1 ? "HERO" : "HEROES")}";
        }
    }
}
