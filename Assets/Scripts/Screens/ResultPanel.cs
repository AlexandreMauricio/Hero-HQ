using System;
using System.Collections.Generic;
using HeroHQ.Rules;
using UnityEngine;
using UnityEngine.UI;

namespace HeroHQ.Screens
{
    /// <summary>
    /// The result screen (02 GDD 17.8; look: 01 Vision <i>Ink look</i>, step 3, OWNER 2026-12-22), drawn by code like every
    /// other box. When the last event has played, the field goes under a veil, the winning team's leader stands big over a
    /// stroke of their side's paint, and the painted <b>VICTORY</b> or <b>DEFEAT</b> slams in (it starts big and faint and lands
    /// at its size in <see cref="SlamSeconds"/>). After <see cref="LetteringSeconds"/> the panel appears: fight length and
    /// heroes standing, your five faces (fallen ones greyed), on a Victory a row of reward tiles, and one gold <b>PLAY AGAIN</b>.
    /// A leader without inked drawings leaves the winning team standing on the board, and the panel makes room for them (<see cref="PanelX"/>).
    /// The veil takes every tap, so before the panel and anywhere outside the button a tap does nothing (17.8: no tap-anywhere).
    ///
    /// It is a MonoBehaviour (a script Unity runs on an object each frame: see the Glossary) because something has to count
    /// the time. It counts <c>Time.deltaTime</c>, so the pause stops it too (reading R33); <see cref="Advance"/> is public so
    /// a test can move time without a frame. It is a plain child of the safe area, with no sorting of its own, so the gear
    /// and the settings panel (which have theirs) stay above it.
    /// </summary>
    public sealed class ResultPanel : MonoBehaviour
    {
        /// <summary>The word lands in 0.25 s and the whole slam, before the panel, lasts 1.5 s (17.8: "about 1.5 s").</summary>
        public const float SlamSeconds = 0.25f, LetteringSeconds = 1.5f;
        /// <summary>The word starts this many times its size.</summary>
        public const float SlamStartScale = 3f;
        // 1920 x 1080 reference px. The panel's top edge, and its height with the rewards row and without.
        public const float PanelWidth = 660, RewardsTop = 330, RewardsHeight = 700, PlainTop = 376, PlainHeight = 524;
        // From the panel's top: the numbers' row, the rule, the middle of the faces, the top of the tiles; the button's foot from its bottom.
        const float StatsY = 26, RuleY = 178, FacesY = 248, TilesY = 316, ButtonUp = 30;
        public const float Face = 98, FaceStep = 120, TileWidth = 164, TileHeight = 120, TileStep = 190, ButtonWidth = 596;
        // The headline's middle, the panel's middle from the screen's (Victory right, Defeat left; nearer on a narrow screen,
        // where the word must stay clear of the gear), the big hero's foot and their distance from their own edge.
        const float HeadlineY = 166, WonX = 420, LostX = -410, HeroFoot = 1068, WonEdge = 60, LostEdge = 200;
        /// <summary>The gear's plate starts this far from the safe area's right edge.</summary>
        public const float GearSide = 210;
        /// <summary>The paint's picture starts this far outside the screen, for phones with a camera hole.</summary>
        const float PaintPast = 160, PaintWidth = 1500;
        public static readonly Color WonVeil = new Color32(24, 23, 30, 255), LostVeil = new Color32(26, 20, 24, 255);
        public static readonly Color FallenRing = new Color32(120, 120, 128, 255), FallenFace = new Color(0.8f, 0.8f, 0.8f, 1);
        static readonly Color Dim = new Color32(176, 176, 184, 255), Slate = new Color32(66, 71, 86, 255), Cloth = new Color32(33, 35, 45, 255);

        /// <summary>
        /// A fallen face is greyed (B82): its colour taken out by the FigureLook shader, then dimmed by
        /// <see cref="FallenFace"/>. A tint alone only darkened it; skin and hair still read in colour. Null with no shader.
        /// </summary>
        public static Material Greyed
        {
            get
            {
                if (greyed == null && Shader.Find("HeroHQ/FigureLook") is Shader shader)
                {
                    greyed = new Material(shader) { name = "Face greyed" };
                    greyed.SetFloat("_Desat", 1);
                }
                return greyed;
            }
        }
        static Material greyed;

        public bool Won { get; private set; }
        /// <summary>The painted word and the ink stroke behind it.</summary>
        public Image Title { get; private set; }
        public Image Stroke { get; private set; }
        /// <summary>The winning leader and the paint behind them; off for a leader without the drawing.</summary>
        public Image Hero { get; private set; }
        public Image Paint { get; private set; }
        /// <summary>The panel: numbers, faces, rewards and the button. Off until the word has had its 1.5 s.</summary>
        public GameObject Box { get; private set; }
        public RectTransform BoxRect => (RectTransform)Box.transform;
        /// <summary>The two numbers and their units: [0] fight length (TURNS), [1] heroes standing (OF n).</summary>
        public Text[] Numbers { get; } = new Text[2];
        public Text[] Units { get; } = new Text[2];
        public Text[] StatLabels { get; } = new Text[2];
        /// <summary>The five faces, in team order; the ring is grey and the face dark for a fallen hero.</summary>
        public List<(Image ring, Image face)> Faces { get; } = new List<(Image, Image)>();
        /// <summary>The reward tiles (Victory only): the tile, its icon and the amount.</summary>
        public List<(RectTransform tile, Image icon, Text amount)> Rewards { get; } = new List<(RectTransform, Image, Text)>();
        public UnityEngine.UI.Button PlayAgain { get; private set; }
        public RectTransform PlayAgainRect { get; private set; }
        public Text PlayAgainText { get; private set; }
        /// <summary>The veil over the whole screen, camera-hole band included (bug B2): it takes every tap, so nothing under the panel can be pressed.</summary>
        public Image Shade { get; private set; }

        RectTransform facesRow, tilesRow;

        /// <summary>Seconds of game time since <see cref="Show"/>.</summary>
        public float Age { get; private set; }
        /// <summary>The panel is up: the word has had its 1.5 s.</summary>
        public bool PanelShown => Box != null && Box.activeSelf;

        /// <summary>Makes the (hidden) result screen under <paramref name="parent"/>.</summary>
        public static ResultPanel Build(Transform parent)
        {
            var root = BattleView.NewRect("End", parent);
            root.Inset(0);
            var panel = root.gameObject.AddComponent<ResultPanel>();
            panel.Shade = BattleView.Panel("Shade", root, WonVeil);   // first child: drawn under everything else here
            panel.Shade.raycastTarget = true;
            panel.BuildParts(root);
            root.gameObject.SetActive(false);
            return panel;
        }

        /// <summary>
        /// Stretches the shade past the safe area to the whole screen (bug B2): the result screen's root fills the safe area,
        /// whose anchors in the screen are <paramref name="safeMin"/>–<paramref name="safeMax"/>, so the shade's anchors are the
        /// screen's corners measured in the safe area's own 0–1 units.
        /// </summary>
        public void CoverScreen(Vector2 safeMin, Vector2 safeMax)
        {
            if (Shade != null) BattleView.CoverScreen(Shade.rectTransform, safeMin, safeMax);
        }

        /// <summary>The picture of a leader who won: yours after a Victory, the rival's after a Defeat. Null without one.</summary>
        public static Sprite HeroPicture(bool won, string leader) => BattleView.Ui($"ink_{leader}_{(won ? "won" : "lost_to")}");

        // Puts a picture's or a text's middle at (x, y) from the top middle of its parent.
        static T At<T>(T graphic, float x, float y) where T : Graphic
        {
            Middle(graphic.rectTransform, x, y);
            return graphic;
        }

        static void Middle(RectTransform rect, float x, float y)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x, -y);
        }

        static Text Words(string name, Transform parent, string words, int size, Color colour, TextAnchor side = TextAnchor.MiddleCenter)
        {
            var text = BattleView.Label(name, parent, words, size, colour, side);
            text.rectTransform.sizeDelta = Vector2.zero;   // it runs past its box on every side
            return text;
        }

        void BuildParts(RectTransform root)
        {
            Paint = BattleView.Panel("Paint", root, Color.white);
            Hero = BattleView.Panel("Hero", root, Color.white);
            Stroke = At(BattleView.Panel("Stroke", root, Color.white, BattleView.Ui("ink_headline")), 0, 0);
            Stroke.rectTransform.sizeDelta = new Vector2(980, 190);
            Title = At(BattleView.Panel("Title", root, Color.white), 0, 0);

            var box = BattleView.NewRect("Result panel", root);
            Box = box.gameObject;
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 1);
            box.pivot = new Vector2(0.5f, 1);
            BattleView.Kit("Cloth", box, "ink_panel", 24, Cloth);

            string[] labels = { "FIGHT LENGTH", "HEROES STANDING" };
            for (int i = 0; i < 2; i++)
            {
                StatLabels[i] = At(Words("Label", box, labels[i], 34, Dim), -160 + 320 * i, StatsY + 28);
                Numbers[i] = Words("Number", box, "", 86, BattleView.InkBone, TextAnchor.MiddleLeft);
                Units[i] = Words("Unit", box, "", 44, Dim, TextAnchor.MiddleLeft);
            }
            var divider = Rule(box, 118, 22, 0, StatsY + 69);
            divider.localRotation = Quaternion.Euler(0, 0, 82);
            Rule(box, 600, 16, 0, RuleY);

            facesRow = BattleView.NewRect("Faces", box);
            Middle(facesRow, 0, FacesY);
            tilesRow = BattleView.NewRect("Rewards", box);
            Middle(tilesRow, 0, TilesY + TileHeight / 2);

            var press = BattleView.NewRect("Play again", box);
            press.anchorMin = press.anchorMax = press.pivot = new Vector2(0.5f, 0);
            press.anchoredPosition = new Vector2(0, ButtonUp);
            PlayAgainRect = press;
            var hit = press.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            BattleView.Kit("Stroke", press, "ink_button_play", 12, SettingsPanel.InkGold);
            PlayAgain = press.gameObject.AddComponent<UnityEngine.UI.Button>();
            PlayAgain.targetGraphic = hit;
            PlayAgain.transition = Selectable.Transition.None;
            PlayAgainText = BattleView.Lettering(BattleView.Label("Text", press, "PLAY AGAIN", 88, HeroFigure.Ink, TextAnchor.MiddleCenter));
            press.gameObject.AddComponent<PressShrink>().Darkens = true;

            Box.SetActive(false);
        }

        static RectTransform Rule(Transform parent, float width, float height, float x, float y)
        {
            var line = At(BattleView.Panel("Rule", parent, Color.white, BattleView.Ui("ink_rule")), x, y).rectTransform;
            line.sizeDelta = new Vector2(width + 12, height);
            return line;
        }

        /// <summary>
        /// Starts the result: the veil comes on, the word slams in, and a press of Play again calls
        /// <paramref name="onPlayAgain"/>. <paramref name="standing"/> is how many of <b>your</b> heroes are on their feet
        /// (also on a defeat: 0 of 5, R34) out of <paramref name="of"/>. <paramref name="faces"/> are your heroes in team order
        /// (their face, or null, and whether they stand); <paramref name="rewards"/> are shown on a Victory only (icon kit name
        /// and amount). <paramref name="hero"/> is <see cref="HeroPicture"/>.
        /// </summary>
        public void Show(Outcome outcome, int turns, int standing, int of, Action onPlayAgain, Sprite hero = null,
                         IReadOnlyList<(Sprite face, bool up)> faces = null, IReadOnlyList<(string icon, int amount)> rewards = null)
        {
            if (outcome == Outcome.Going) throw new ArgumentException("The fight is still going.", nameof(outcome));
            Won = outcome == Outcome.Won;
            var veil = Won ? WonVeil : LostVeil;
            veil.a = BattleView.FromStill(hero != null ? 0.62f : 0.4f);   // lighter over a team that stands under it
            Shade.color = veil;
            Title.sprite = BattleView.Ui(Won ? "ink_victory" : "ink_defeat");
            if (Title.sprite != null) Title.rectTransform.sizeDelta = Title.sprite.rect.size / 1.5f;   // saved at 1.5 times its size

            var showRewards = Won && rewards != null && rewards.Count > 0;
            BoxRect.sizeDelta = new Vector2(PanelWidth, showRewards ? RewardsHeight : PlainHeight);
            PlayAgainRect.sizeDelta = new Vector2(ButtonWidth, showRewards ? 216 : 178);
            Arrange(hero, showRewards ? RewardsTop : PlainTop);
            SetStat(0, turns.ToString(), "TURNS");
            SetStat(1, standing.ToString(), $"OF {of}");
            ShowFaces(faces);
            ShowRewards(showRewards ? rewards : null);
            PlayAgain.onClick.RemoveAllListeners();
            PlayAgain.onClick.AddListener(() => onPlayAgain?.Invoke());
            Box.SetActive(false);
            Age = 0;
            gameObject.SetActive(true);
            Apply();
        }

        /// <summary>
        /// How far the word and the panel stand from the screen's middle when the winners stand on the board (B136): away from
        /// them, 140 px on a 1920 screen, 200 on a 2340 one, so team and panel share the width.
        /// </summary>
        public static float PanelX(bool won, float half) => (won ? 1 : -1) * Mathf.Clamp(140 + (half - 960) * 2 / 7, 140, 220);

        // The word and the panel beside the big hero, or beside the winners on the board.
        void Arrange(Sprite hero, float top)
        {
            var half = ((RectTransform)transform).rect.width / 2;
            var x = hero == null ? PanelX(Won, half) : Won ? Mathf.Min(WonX, half - GearSide - 16 - Title.rectTransform.sizeDelta.x / 2) : LostX;
            Middle(Title.rectTransform, x, HeadlineY);
            Middle(Stroke.rectTransform, x + 20, HeadlineY + 10);
            BoxRect.anchoredPosition = new Vector2(x, -top);

            Hero.gameObject.SetActive(hero != null);
            Paint.gameObject.SetActive(hero != null);
            if (hero == null) return;
            // Yours stands at the left edge, the rival at the right; on a narrow screen smaller, just clear of the panel.
            var edge = Won ? 0 : 1;
            var room = half + (Won ? x : -x) - PanelWidth / 2 - 16;
            var from = Won ? WonEdge : LostEdge;
            var fit = Mathf.Min(1, room / (from + hero.rect.width));
            Hero.sprite = hero;
            var rect = Hero.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(edge, 1);
            rect.pivot = new Vector2(edge, 0);
            rect.sizeDelta = hero.rect.size * fit;
            rect.anchoredPosition = new Vector2((Won ? 1 : -1) * from * fit, -HeroFoot);
            Paint.sprite = BattleView.Ui(Won ? "ink_paint_yours" : "ink_paint_theirs");
            rect = Paint.rectTransform;
            rect.anchorMin = new Vector2(edge, 0);
            rect.anchorMax = new Vector2(edge, 1);
            rect.pivot = new Vector2(edge, 0.5f);
            rect.sizeDelta = new Vector2(PaintWidth, 0);
            rect.anchoredPosition = new Vector2((Won ? -1 : 1) * PaintPast, 0);
        }

        // The number and its unit side by side on one line, the pair in the middle of its half.
        void SetStat(int i, string number, string unit)
        {
            Numbers[i].text = number;
            Units[i].text = unit;
            var wide = Mathf.Round(Numbers[i].preferredWidth);
            var x = Mathf.Round(-160 + 320 * i - (wide + 12 + Units[i].preferredWidth) / 2);   // on whole pixels, or the letters blur
            At(Numbers[i], x, StatsY + 86);
            At(Units[i], x + wide + 12, StatsY + 102);
        }

        void ShowFaces(IReadOnlyList<(Sprite face, bool up)> faces)
        {
            Faces.Clear();
            Empty(facesRow);
            if (faces == null) return;
            for (int i = 0; i < faces.Count; i++)
            {
                var (sprite, up) = faces[i];
                var portrait = BattleView.Portrait(facesRow, true, Face, 40);
                portrait.Rect.anchoredPosition = new Vector2((i - (faces.Count - 1) / 2f) * FaceStep, 0);
                portrait.Face.sprite = sprite;
                portrait.Face.enabled = sprite != null;
                if (!up)
                {
                    portrait.Face.color = FallenFace;
                    portrait.Face.material = Greyed;
                    portrait.Ring.color = FallenRing;
                }
                Faces.Add((portrait.Ring, portrait.Face));
            }
        }

        void ShowRewards(IReadOnlyList<(string icon, int amount)> rewards)
        {
            Rewards.Clear();
            Empty(tilesRow);
            if (rewards == null) return;
            for (int i = 0; i < rewards.Count; i++)
            {
                var (icon, amount) = rewards[i];
                var tile = BattleView.NewRect(icon, tilesRow);
                tile.sizeDelta = new Vector2(TileWidth, TileHeight);
                tile.anchoredPosition = new Vector2((i - (rewards.Count - 1) / 2f) * TileStep, 0);
                BattleView.Kit("Stroke", tile, "ink_tile", 4, BattleView.Track);
                var picture = At(BattleView.Panel("Icon", tile, Color.white, BattleView.Ui(icon)), -26, 58);
                picture.rectTransform.sizeDelta = new Vector2(100, 100);
                picture.enabled = picture.sprite != null;
                var words = BattleView.Lettering(At(Words("Amount", tile, "x" + amount, 44, BattleView.InkBone, TextAnchor.MiddleRight), 74, 96));
                BattleView.InkEdge(words, 5);
                Rewards.Add((tile, picture, words));
            }
        }

        static void Empty(RectTransform row)
        {
            for (int i = row.childCount - 1; i >= 0; i--)
            {
                var child = row.GetChild(i).gameObject;
                child.transform.SetParent(null, false);
                if (Application.isPlaying) Destroy(child); else DestroyImmediate(child);
            }
        }

        public void Hide() => gameObject.SetActive(false);

        void Update() => Advance(Time.deltaTime);

        /// <summary>Moves the result's clock on by <paramref name="seconds"/> of game time.</summary>
        public void Advance(float seconds)
        {
            Age += seconds;
            Apply();
        }

        void Apply()
        {
            // The slam: from SlamStartScale times its size, faint, to its own size and solid, easing out (fast, then settling).
            var t = Mathf.Clamp01(Age / SlamSeconds);
            var eased = 1 - (1 - t) * (1 - t);
            var scale = Mathf.Lerp(SlamStartScale, 1f, eased);
            Title.rectTransform.localScale = new Vector3(scale, scale, 1);
            Title.color = new Color(1, 1, 1, Mathf.Clamp01(Age / (SlamSeconds * 0.4f)));
            if (Age >= LetteringSeconds && !Box.activeSelf) Box.SetActive(true);
        }
    }
}
