using System;
using System.Collections.Generic;
using HeroHQ.Rules;
using UnityEngine;
using UnityEngine.UI;

namespace HeroHQ.Screens
{
    /// <summary>
    /// The result screen (P2b-06; 02 GDD 17.8; 03 Architecture 8.1 A6; look: UI Kit <i>Result screen (B34)</i> with its
    /// card-70 rows, OWNER step 9 PASS 2026-12-17), drawn by code like every other box. When the last event has played,
    /// <b>VICTORY</b> or <b>DEFEAT</b> slams in over a soft dark band and a gold / red glow (it starts big and faint and
    /// lands at its size in <see cref="SlamSeconds"/>), and stays; after <see cref="LetteringSeconds"/> the graphite panel
    /// appears below it: two stat wells (FIGHT LENGTH, HEROES STANDING), your five faces (fallen ones greyed), on a
    /// Victory a row of reward tiles, and one gold <b>PLAY AGAIN</b> button. A dark shade over the safe area takes every tap, so before the panel and anywhere outside
    /// the button a tap does nothing (17.8: no tap-anywhere).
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
        // UI Kit B34 + card 70, in 1920 x 1080 reference px measured from the top middle of the safe area.
        public const int TitleSize = 190;
        public const float TitleY = 214, PanelX = -310, PanelWidth = 620, PanelTop = 352, Margin = 36;
        public const float WellHeight = 150, WellGap = 24, FacesHeight = 128, Face = 96, FaceGap = 14, RowGap = 20;
        public const float Tile = 120, TileGap = 44, RewardIcon = 98;
        /// <summary>The kit's card-70 button is 124 tall; 17.1's 144 px press floor wins, so it is 144 and the panel 20 px taller.</summary>
        public const float ButtonWidth = PanelWidth - 2 * Margin, ButtonHeight = 144, MinPress = 144;
        /// <summary>The Victory panel's height (the still's 662 + 20 for the 144 px button); a Defeat has no rewards row and sits <see cref="DefeatDrop"/> lower.</summary>
        public const float VictoryHeight = 682, DefeatHeight = VictoryHeight - Tile - RowGap, DefeatDrop = (Tile + RowGap) / 2;
        /// <summary>
        /// The shade: near-black navy #04060E. The still's 58 % is in screen colour; Unity blends in linear colour, where 58 %
        /// reads far lighter (a field pixel 231 came out 157, the still's 92), so 86 % here gives the still's darkness.
        /// Defeat's title: white to pale blue (one colour here).
        /// </summary>
        public static readonly Color ShadeColour = new Color(4 / 255f, 6 / 255f, 14 / 255f, 0.86f);
        /// <summary>The still's extra dark towards the screen edges (up to +35 %), so the eye lands in the middle.</summary>
        public const float VignetteAlpha = 0.7f;
        public static readonly Color DefeatWord = new Color32(0xE4, 0xEC, 0xFF, 0xFF), DefeatGlow = new Color32(0xE6, 0x38, 0x46, 0xFF);
        public static readonly Color FallenRing = new Color32(90, 96, 110, 255), FallenFace = new Color(0.45f, 0.45f, 0.45f, 1);   // C70 still: dark grey (polish round 1: 0.6 read too light)

        /// <summary>
        /// A fallen face is greyed (UI Kit, Result screen; B82): its colour taken out by the FigureLook shader, then dimmed by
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
        public static readonly Color Muted = new Color32(0xA9, 0xBC, 0xE0, 0xFF);

        public Text Title { get; private set; }
        public RectTransform TitleRect { get; private set; }
        /// <summary>The soft oval glow behind the word: gold on a Victory, red on a Defeat.</summary>
        public Image Glow { get; private set; }
        /// <summary>The panel: wells, faces, rewards and the button. Off until the word has had its 1.5 s.</summary>
        public GameObject Box { get; private set; }
        public RectTransform BoxRect => (RectTransform)Box.transform;
        public Image TopLine { get; private set; }
        /// <summary>The two stat wells' numbers and units: [0] fight length (TURNS), [1] heroes standing (OF n).</summary>
        public Text[] Numbers { get; } = new Text[2];
        public Text[] Units { get; } = new Text[2];
        public Text[] WellLabels { get; } = new Text[2];
        public RectTransform[] Wells { get; } = new RectTransform[2];
        public RectTransform FacesWell { get; private set; }
        /// <summary>The five faces, in team order; the ring is grey and the face dark for a fallen hero.</summary>
        public List<(Image ring, Image face)> Faces { get; } = new List<(Image, Image)>();
        public RectTransform RewardsRow { get; private set; }
        /// <summary>The reward tiles (Victory only): the tile, its icon and the amount.</summary>
        public List<(RectTransform tile, Image icon, Text amount)> Rewards { get; } = new List<(RectTransform, Image, Text)>();
        public UnityEngine.UI.Button PlayAgain { get; private set; }
        public RectTransform PlayAgainRect { get; private set; }
        public Text PlayAgainText { get; private set; }
        /// <summary>The dark shade over the whole screen, camera-hole band included (bug B2): it takes every tap, so nothing under the panel can be pressed.</summary>
        public Image Shade { get; private set; }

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
            panel.Shade = BattleView.Panel("Shade", root, ShadeColour);   // first child: drawn under the word and the panel
            panel.Shade.raycastTarget = true;
            BattleView.Panel("Vignette", panel.Shade.transform, new Color(ShadeColour.r, ShadeColour.g, ShadeColour.b, VignetteAlpha), Vignette);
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

        // A box at (x, y) from the top left of its parent (y down), with the given size.
        static RectTransform Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        static RectTransform Box_(string name, Transform parent, float x, float y, float width, float height) =>
            Place(BattleView.NewRect(name, parent), x, y, width, height);

        void BuildParts(RectTransform root)
        {
            // The band (B67: a soft dark shade with no edge) and the glow, both the code-made soft dot stretched.
            var band = BattleView.Panel("Title band", root, new Color(0, 0, 0, 0.75f), SoftDot);   // the still's 50 %, in linear blending
            var bandRect = band.rectTransform;
            bandRect.anchorMin = bandRect.anchorMax = new Vector2(0.5f, 1);
            bandRect.sizeDelta = new Vector2(3200, 840);   // the gaussian falls to nothing over 420 px each way
            bandRect.anchoredPosition = new Vector2(0, -TitleY);
            Glow = BattleView.Panel("Title glow", root, BattleView.Gold, SoftDot);
            var glowRect = Glow.rectTransform;
            glowRect.anchorMin = glowRect.anchorMax = new Vector2(0.5f, 1);
            glowRect.sizeDelta = new Vector2(1100, 300);
            glowRect.anchoredPosition = new Vector2(0, -TitleY);

            Title = CutIn.Lettering("Title", root, "", TitleSize, BattleView.Gold, null);
            BattleView.InkEdge(Title, 6);
            Title.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2, -4);
            TitleRect = Title.rectTransform;
            TitleRect.anchorMin = TitleRect.anchorMax = new Vector2(0.5f, 1);
            TitleRect.anchoredPosition = new Vector2(0, -TitleY - 6);

            var box = BattleView.NewRect("Result panel", root);
            Box = box.gameObject;
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 1);
            box.pivot = new Vector2(0, 1);
            box.sizeDelta = new Vector2(PanelWidth, VictoryHeight);
            box.anchoredPosition = new Vector2(PanelX, -PanelTop);
            BattleView.Panel("Backing", box, new Color(6 / 255f, 8 / 255f, 16 / 255f, 0.97f)).rectTransform.Inset(10);   // nothing shows through (the still's 80 %, in linear blending)
            BattleView.Kit("Card", box, "v3_card", 8, BattleView.Body);
            TopLine = BattleView.Panel("Top line", box, BattleView.Gold);
            var line = TopLine.rectTransform;
            line.anchorMin = new Vector2(0, 1); line.anchorMax = new Vector2(1, 1);
            line.pivot = new Vector2(0.5f, 1);
            line.offsetMin = new Vector2(40, -9); line.offsetMax = new Vector2(-40, -6);

            var wellWidth = (PanelWidth - 2 * Margin - WellGap) / 2;
            string[] labels = { "FIGHT LENGTH", "HEROES STANDING" };
            for (int i = 0; i < 2; i++)
            {
                var well = Box_(labels[i], box, Margin + i * (wellWidth + WellGap), Margin, wellWidth, WellHeight);
                Wells[i] = well;
                BattleView.Kit("Well", well, "v3_well", 4, BattleView.Track);
                var label = BattleView.Label("Label", well, labels[i], 32, Muted, TextAnchor.MiddleCenter);
                Place(label.rectTransform, 0, 38 - 22, wellWidth, 44);
                WellLabels[i] = label;
                Numbers[i] = BattleView.Lettering(BattleView.Label("Number", well, "", 80, Color.white, TextAnchor.MiddleLeft));
                BattleView.InkEdge(Numbers[i], 4);
                Units[i] = BattleView.Label("Unit", well, "", 40, Muted, TextAnchor.MiddleLeft);
            }

            FacesWell = Box_("Faces", box, Margin, Margin + WellHeight + RowGap, PanelWidth - 2 * Margin, FacesHeight);
            BattleView.Kit("Well", FacesWell, "v3_well", 4, BattleView.Track);
            RewardsRow = Box_("Rewards", box, 0, Margin + WellHeight + RowGap + FacesHeight + RowGap, PanelWidth, Tile);

            var press = BattleView.NewRect("Play again", box);
            press.anchorMin = press.anchorMax = new Vector2(0.5f, 0);
            press.pivot = new Vector2(0.5f, 0);
            press.sizeDelta = new Vector2(ButtonWidth, ButtonHeight);
            press.anchoredPosition = new Vector2(0, Margin);
            PlayAgainRect = press;
            var glow = BattleView.Panel("Glow", press, new Color(BattleView.Gold.r, BattleView.Gold.g, BattleView.Gold.b, 0.35f), SoftDot);
            glow.rectTransform.Inset(-26);
            var hit = press.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            BattleView.Kit("Face", press, "v3_btn_gold", 14, BattleView.Gold);
            PlayAgain = press.gameObject.AddComponent<UnityEngine.UI.Button>();
            PlayAgain.targetGraphic = hit;
            PlayAgain.transition = Selectable.Transition.None;
            PlayAgainText = BattleView.Lettering(BattleView.Label("Text", press, "PLAY AGAIN", 64, HeroFigure.EdgeNavy, TextAnchor.MiddleCenter));
            press.gameObject.AddComponent<PressShrink>();

            Box.SetActive(false);
        }

        /// <summary>
        /// Starts the result: the shade comes on, the word slams in, and a press of Play again calls
        /// <paramref name="onPlayAgain"/>. <paramref name="standing"/> is how many of <b>your</b> heroes are on their feet
        /// (also on a defeat: 0 of 5, R34) out of <paramref name="of"/>. <paramref name="faces"/> are your heroes in team order
        /// (their face crop, or null for letters-only art, and whether they stand); <paramref name="rewards"/> are shown on a
        /// Victory only (icon kit name and amount).
        /// </summary>
        public void Show(Outcome outcome, int turns, int standing, int of, Action onPlayAgain,
                         IReadOnlyList<(Sprite face, bool up)> faces = null, IReadOnlyList<(string icon, int amount)> rewards = null)
        {
            if (outcome == Outcome.Going) throw new ArgumentException("The fight is still going.", nameof(outcome));
            var won = outcome == Outcome.Won;
            Title.text = won ? "VICTORY" : "DEFEAT";
            Title.color = won ? BattleView.Gold : DefeatWord;
            var glowColour = won ? BattleView.Gold : DefeatGlow;
            Glow.color = new Color(glowColour.r, glowColour.g, glowColour.b, 0.6f);   // the still's 42 %, in linear blending
            TopLine.color = Color.Lerp(won ? BattleView.Gold : DefeatGlow, Color.white, 0.35f);
            SetStat(0, turns.ToString(), "TURNS");
            SetStat(1, standing.ToString(), $"OF {of}");
            ShowFaces(faces);
            var showRewards = won && rewards != null && rewards.Count > 0;
            ShowRewards(showRewards ? rewards : null);
            BoxRect.sizeDelta = new Vector2(PanelWidth, showRewards ? VictoryHeight : DefeatHeight);
            BoxRect.anchoredPosition = new Vector2(PanelX, -(PanelTop + (showRewards ? 0 : DefeatDrop)));
            PlayAgain.onClick.RemoveAllListeners();
            PlayAgain.onClick.AddListener(() => onPlayAgain?.Invoke());
            Box.SetActive(false);
            Age = 0;
            gameObject.SetActive(true);
            Apply();
        }

        // The number (Bangers) and its unit (label font) side by side, the pair centred, 64 px up from the well's foot.
        void SetStat(int i, string number, string unit)
        {
            var width = Wells[i].sizeDelta.x;
            Numbers[i].text = number;
            Units[i].text = unit;
            var nw = Numbers[i].preferredWidth;
            var uw = Units[i].preferredWidth;
            var x = (width - (nw + 14 + uw)) / 2;
            var y = WellHeight - 54;
            Place(Numbers[i].rectTransform, x, y - 56, nw + 8, 112);
            Place(Units[i].rectTransform, x + nw + 14, y - 28 + 12, uw + 8, 56);
        }

        void ShowFaces(IReadOnlyList<(Sprite face, bool up)> faces)
        {
            Faces.Clear();
            for (int i = FacesWell.childCount - 1; i >= 1; i--) Drop(FacesWell.GetChild(i).gameObject);   // child 0 is the well
            if (faces == null) return;
            var row = faces.Count * Face + (faces.Count - 1) * FaceGap;
            var x0 = (FacesWell.sizeDelta.x - row) / 2;
            for (int i = 0; i < faces.Count; i++)
            {
                var (sprite, up) = faces[i];
                var spot = Box_("Face " + (i + 1), FacesWell, x0 + i * (Face + FaceGap), (FacesHeight - Face) / 2, Face, Face);
                var inner = Face - 2 * 9 * Face / 150f;   // inside the ring's rim, as the still
                var circle = BattleView.Panel("Circle", spot, BattleView.Background, BattleView.FaceDisc);
                circle.rectTransform.Inset((Face - inner) / 2);
                circle.gameObject.AddComponent<Mask>().showMaskGraphic = true;
                var face = BattleView.Panel("Picture", circle.transform, up ? Color.white : FallenFace, sprite);
                face.enabled = sprite != null;
                if (!up) face.material = Greyed;
                if (sprite != null)
                {
                    // cover the circle, top kept (the head never cut)
                    var size = sprite.rect.size;
                    var scale = Mathf.Max(inner / size.x, inner / size.y);
                    var r = face.rectTransform;
                    r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 1);
                    r.sizeDelta = size * scale;
                    r.anchoredPosition = Vector2.zero;
                }
                var ring = BattleView.Panel("Ring", spot, up ? BattleView.Blue : FallenRing, BattleView.Ui("frame_round"));
                ring.rectTransform.Inset(-(Face * 156 / 144f - Face) / 2);
                if (ring.sprite == null) ring.color = Color.clear;
                Faces.Add((ring, face));
            }
        }

        void ShowRewards(IReadOnlyList<(string icon, int amount)> rewards)
        {
            Rewards.Clear();
            for (int i = RewardsRow.childCount - 1; i >= 0; i--) Drop(RewardsRow.GetChild(i).gameObject);
            RewardsRow.gameObject.SetActive(rewards != null);
            if (rewards == null) return;
            var row = rewards.Count * Tile + (rewards.Count - 1) * TileGap;
            var x0 = (PanelWidth - row) / 2;
            for (int i = 0; i < rewards.Count; i++)
            {
                var (icon, amount) = rewards[i];
                var tile = Box_(icon, RewardsRow, x0 + i * (Tile + TileGap), 0, Tile, Tile);
                BattleView.Kit("Well", tile, "v3_well", 4, BattleView.Track);
                var picture = BattleView.Panel("Icon", tile, Color.white, BattleView.Ui(icon));
                Place(picture.rectTransform, (Tile - RewardIcon) / 2 - 6, 6, RewardIcon, RewardIcon);
                picture.preserveAspect = true;
                picture.enabled = picture.sprite != null;
                var words = BattleView.Lettering(BattleView.Label("Amount", tile, "x" + amount, 34, Color.white, TextAnchor.LowerRight));
                BattleView.InkEdge(words, 4);
                Place(words.rectTransform, 6, 6, Tile - 14 - 6, Tile - 14 - 6 + 8);
                Rewards.Add((tile, picture, words));
            }
        }

        static void Drop(GameObject child)
        {
            child.transform.SetParent(null, false);
            if (Application.isPlaying) Destroy(child); else DestroyImmediate(child);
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
            TitleRect.localScale = new Vector3(scale, scale, 1);
            var colour = Title.color;
            colour.a = Mathf.Clamp01(Age / (SlamSeconds * 0.4f));
            Title.color = colour;
            if (Age >= LetteringSeconds && !Box.activeSelf) Box.SetActive(true);
        }

        static Sprite vignette;
        /// <summary>Clear in the middle, dark at the edges, drawn by code; stretched over the whole screen.</summary>
        internal static Sprite Vignette => vignette != null ? vignette : (vignette = Made("Vignette", r => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.45f, 1.35f, r))));

        // A 64 x 64 white picture whose alpha is a function of the distance from the middle (1 at the side's middle).
        static Sprite Made(string name, Func<float, float> alpha)
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name + " (made by code)", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var dx = (x + 0.5f) / size * 2 - 1;
                var dy = (y + 0.5f) / size * 2 - 1;
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(alpha(Mathf.Sqrt(dx * dx + dy * dy)))));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }

        static Sprite softDot;
        /// <summary>A white gaussian dot drawn by code (no art file): stretched, the title's band shade and its glow.</summary>
        internal static Sprite SoftDot => softDot != null ? softDot : (softDot = Made("Soft dot", r => Mathf.Exp(-r * r * 4.5f) * Mathf.Clamp01((1 - r) * 8)));
    }
}
