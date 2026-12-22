using System.Collections.Generic;
using System.Linq;
using HeroHQ.Rules;
using UnityEngine;
using UnityEngine.UI;

namespace HeroHQ.Screens
{
    /// <summary>
    /// One hero on the board (02 GDD 17.3.1, option 5; P2b-09): a <b>standing figure</b> on its feet point, a <b>shadow ring</b>
    /// on the ground under it, and a <b>plate</b> over its head (Health, charge, name, effect icons). Plain C#: it draws what
    /// it is told and knows no rules.
    ///
    /// The three parts live in different drawing layers of the field (17.3.1's order: rings, then figures far to near, then
    /// shields and hit chips, then plates far to near), so a nearer body may hide a farther one but never a plate. Each part
    /// is a box whose anchor point is the feet; the step, the shake and the knockout move all of them together.
    ///
    /// The figure is a <b>placeholder drawn by code</b> (OWNER, grill Q6): legs, torso, round head, one arm toward the enemy,
    /// the side's colour with a shade per hero, the initial on the chest. A hero with a picture (<see cref="ArtLook"/>, P2b-09b,
    /// 03 Architecture 8.11) stands as that picture instead; the feet point and the height H are the same either way, so the
    /// plate, chip and shield don't move.
    /// </summary>
    public sealed class HeroFigure
    {
        /// <summary>A hero of <see cref="AverageCm"/> is 330 x scale x figure_size tall (02 GDD 17.17); the body box is 0.38 of the height wide.</summary>
        public const float BaseHeight = 330, BodyShare = 0.38f, AverageCm = 180;
        /// <summary>The plate (17.17, OWNER 2026-12-22): one size near and far, 96 x 31 with its bottom 20 px above the head.
        /// Down from its top: Health 0–20, a thin divider, the charge line 23–30.</summary>
        public const float PlateWidth = 96, PlateHeight = 31, PlateGap = 20, HealthHeight = 20, ChargeTop = 23, ChargeHeight = 7;
        /// <summary>How far the plate's ink edge and the acting hero's gold frame reach past it.</summary>
        public const float EdgeReach = 6.5f, FrameReach = 8;
        /// <summary>The Health bar's four parts, and the bone mark where Health ends, on a wider ink one.</summary>
        public const int HealthParts = 4;
        public const float HurtMark = 3, HurtMarkInk = 6;
        /// <summary>A living hero's bar always shows this much Health colour before the mark's ink (B132).</summary>
        public const float LeastHealth = 5;
        /// <summary>However little a Barrier still holds, this much of it shows (B138).</summary>
        public const float LeastBarrier = 10;
        /// <summary>The rival's bars end in points; the fills run between them, so they show the true share.</summary>
        public const float HealthPoint = 5, ChargePoint = 8;
        /// <summary>The "+N" on the third icon: white, 24 px (OWNER 2026-12-04, Q1). The text floor elsewhere is 32 (17.1).</summary>
        public const int MoreSize = 24;
        public const float HitChipWidth = 156, HitChipHeight = 38;
        /// <summary>
        /// The icon row (17.17): from the bar's left edge, 9 px above it (over the gold frame 14, a rival's 12: they don't step down, away from the turn bar): the pointer (your acting hero),
        /// the crown, then up to three effects. Each has a place wider than its picture.
        /// </summary>
        public const float IconRise = 9, IconRiseActing = 14, IconRiseRivalActing = 12, PointerPlace = 56, CrownPlace = 44, BadgePlace = 57, BadgePlaceNoNumber = 44;
        public const float BadgeWidth = 46, BadgeWidthNoNumber = 38, BadgeHeight = 38, CrownSize = 34;
        public static readonly Vector2 PointerSize = new Vector2(44, 33);
        const int BadgeNumberSize = 35;
        /// <summary>Three effects; with four or more the third reads "+N" (17.3.1).</summary>
        public const int MaxIcons = 3;
        /// <summary>Where the hit chip sits, as a share of the height above the feet (17.17, B133).</summary>
        public const float BeltShare = 0.4f;
        /// <summary>The floor under a hero, in shares of the height: yours a round disc, the rival's a diamond; how flat each is; the acting hero's is bigger (17.17).</summary>
        public const float DiscShare = 0.6f, DiamondShare = 0.67f, DiscFlat = 0.32f, DiamondFlat = 0.34f, ActingFloorGrow = 1.14f;
        /// <summary>The glow, aim and acting outlines: 6 px round the figure (17.5, 17.3.1).</summary>
        public const float OutlineWidth = 6;
        const int MarkSize = 18;

        /// <summary>The rival's picture is the same one flipped, each colour at 85 % of its brightness (OWNER, 01 Vision *Battle figures*).</summary>
        public const float RivalBrightness = 0.85f;
        /// <summary>How far the rim round a picture reaches: glow, aim and acting 6 px (17.5); the hold's spot and the enemy's aim a little more, as the placeholder's frames do.</summary>
        public const float SpotRim = 15, TargetRim = 9;
        /// <summary>02 GDD 17.3.1 (OWNER 2026-11-28): a 3 px dark navy edge outside the white aim lights, and <i>may pick</i> solid pale
        /// (was white at 55 %), so both read on the pale painted floor. Starting values.</summary>
        public const float EdgeWidth = 3;
        public static readonly Color EdgeNavy = new Color32(0x0A, 0x10, 0x22, 0xFF), MayPickPale = new Color32(0xD0, 0xD6, 0xE2, 0xFF);

        /// <summary>
        /// What a hero with a picture is drawn with (8.11): the sprite (Single, pivot at the feet point) and the two looks of
        /// the FigureLook shader, <b>Silhouette</b> (the shape in one colour, for the rims) and <b>Dimmed</b> (halfway to grey).
        /// </summary>
        public sealed class ArtLook
        {
            public Sprite Sprite;
            public Material Silhouette, Dimmed;
            /// <summary>Card 111: the hero's drawings for the quick moves, by name (<see cref="FigureMoves"/>), or null: moved by code alone.</summary>
            public IReadOnlyDictionary<string, Sprite> Moves;
            /// <summary>With <see cref="Moves"/>: the everyday look, bending. This look's three materials are then this figure's own.</summary>
            public Material Bending;
            /// <summary>How many px of the picture are the hero's height, head to feet.</summary>
            public float Stands = 700;
        }

        /// <summary>The drawing layers of the field, back to front (17.3.1's order; 17.17: every icon row under every bar).</summary>
        public sealed class Layers
        {
            public RectTransform Rings, Bodies, Icons, Plates;
        }

        /// <summary>One effect icon: its frame, the short mark and the turns left in the corner; or the "+N" slot.</summary>
        public sealed class Icon
        {
            /// <summary>The effect's data name; null for the "+N" slot.</summary>
            public string Kind;
            public RectTransform Rect;
            public Image Frame;
            /// <summary>The short mark, or "+N" on the last slot.</summary>
            public Text Mark;
            /// <summary>The turns left (B22), or null when the effect has no end.</summary>
            public Text Turns;
            public bool Bad;
            public bool IsMore => Kind == null;
        }

        readonly List<Icon> icons = new List<Icon>();
        IReadOnlyList<Effect> shownEffects = new Effect[0];
        int shownTurns;
        /// <summary>17.17's colours: Health yours and theirs, charge and full charge, the empty part, the bone line, the ink; the badges' fills.</summary>
        /// <summary>The ink look (01 Vision): how far the bar's picture reaches past the plate at the sides and top, its height, and the floor pictures' width without their torn edge.</summary>
        const float InkBarSide = 22, InkBarOver = 14, InkBarHeight = 60, InkFloorWidth = 294;
        public static readonly Color FloorYours = new Color32(0x28, 0x62, 0xBC, 0xFF), FloorTheirs = new Color32(0xB8, 0x24, 0x28, 0xFF);
        public static readonly Color HealthYours = new Color32(0x3E, 0x84, 0xE8, 0xFF), HealthTheirs = new Color32(0xDE, 0x3A, 0x36, 0xFF),
                                     ChargePale = new Color32(0x78, 0xD6, 0xFF, 0xFF), ChargeGold = new Color32(0xF4, 0xBA, 0x48, 0xFF),
                                     Slate = new Color32(0x52, 0x58, 0x66, 0xFF), Bone = new Color32(0xE2, 0xD8, 0xC4, 0xFF), Ink = new Color32(0x18, 0x19, 0x21, 0xFF),
                                     BadgeGood = new Color32(0x18, 0x70, 0x38, 0xFF), BadgeBad = new Color32(0xB0, 0x1C, 0x22, 0xFF), BadgeCover = new Color32(0x34, 0x42, 0x68, 0xFF);
        readonly List<(Image image, Color colour)> painted = new List<(Image, Color)>();   // the figure's pieces, for dimming
        readonly Image healthFill;
        readonly RawImage barrierFill, markInk, hurtMark, chargeFill;
        readonly GameObject frame;
        readonly ArtLook art;
        readonly List<(Image image, Vector2 at)> pictures = new List<(Image, Vector2)>();   // the figure and its lights: every copy of the picture
        readonly Color side;
        readonly float facing;   // +1: faces right (yours); -1: faces left (the rival's)

        /// <summary>
        /// Draws the hero standing with their feet at <paramref name="feet"/> (a place in the layers, which all share the
        /// field's top middle as their origin) and <paramref name="scale"/> (the square's, 17.3.1); <paramref name="size"/> is
        /// the tuning number figure_size, the same for every hero.
        /// </summary>
        public HeroFigure(Fighter who, Layers layers, Vector2 feet, float scale, float size = 1, ArtLook art = null)
        {
            Who = who;
            this.art = art;
            Scale = scale;
            Height = BaseHeight * scale * size * (float)who.Hero.HeightCm / AverageCm;
            var mine = who.Side == Side.Player;
            facing = mine ? 1 : -1;
            side = mine ? BattleView.Blue : BattleView.Red;
            Rest = feet;

            // ---- the floor under the hero (a knockout leaves nothing: OWNER 2026-12-03) ----
            Ground = Part(who.Hero.Name, layers.Rings, feet);
            Shadow = Floor("Floor", mine ? FloorYours : FloorTheirs, 1);
            ActingFloor = Floor("Acting floor", ChargeGold, ActingFloorGrow);
            ActingFloor.SetActive(false);

            // ---- the figure: its box is the body (0.38 H by H), standing on the feet ----
            Root = Part(who.Hero.Name, layers.Bodies, feet);
            Root.pivot = new Vector2(0.5f, 0);
            Root.sizeDelta = new Vector2(BodyShare * Height, Height);
            // B41: each body its own nested canvas, so the bodies draw strictly in their order; in one canvas
            // Unity's UI batching mixed them up.
            Root.gameObject.AddComponent<Canvas>();

            // The lights round the figure, behind it, so they show as outlines (17.5, 17.7, 17.4). On a placeholder they are
            // rectangles round the body box; on a picture each is the picture's own shape in one colour, a rim (8.11 F7).
            if (art == null)
            {
                SpotRing = Frame("Spot ring", Root, BattleView.LightBlue, 16, OutlineWidth);
                AimEdge = Frame("Aim edge", Root, EdgeNavy, OutlineWidth + EdgeWidth, EdgeWidth);
                TargetRing = Frame("Target ring", Root, BattleView.Red, 11, OutlineWidth);
                AimOutline = Frame("Aim outline", Root, Color.white, OutlineWidth, OutlineWidth);
                Glow = Frame("Glow", Root, MayPickPale, OutlineWidth, OutlineWidth);
                Ring = Frame("Acting ring", Root, BattleView.Gold, OutlineWidth, OutlineWidth);
            }
            else
            {
                SpotRing = Rim("Spot ring", BattleView.LightBlue, SpotRim);
                AimEdge = Rim("Aim edge", EdgeNavy, OutlineWidth + EdgeWidth);
                TargetRing = Rim("Target ring", BattleView.Red, TargetRim);
                AimOutline = Rim("Aim outline", Color.white, OutlineWidth);
                Glow = Rim("Glow", MayPickPale, OutlineWidth);
                Ring = SoftRim("Acting ring", BattleView.Gold);
            }
            foreach (var light in new[] { SpotRing, AimEdge, TargetRing, AimOutline, Glow, Ring }) light.SetActive(false);

            if (art == null)
            {
                Box = BattleView.NewRect("Figure", Root).gameObject;
                ((RectTransform)Box.transform).Inset(0);
                DrawPlaceholder((RectTransform)Box.transform, who);
            }
            else
            {
                // The rival is the same picture, flipped (PlacePicture) and each colour at 85 % of its brightness.
                var tint = mine ? Color.white : new Color(RivalBrightness, RivalBrightness, RivalBrightness, 1);
                var picture = BattleView.Panel("Figure", Root, tint, art.Sprite);
                PlacePicture(picture);
                Drawing = picture;
                picture.material = art.Bending;   // null: Unity's default UI material
                Box = picture.gameObject;
                if (art.Moves != null) BuildMoves(tint);
            }

            // ---- the moments (01 Vision Battle animation): breathe, flash, wind-up on the box; an overlay of the shape over it ----
            Image overlay;
            if (art == null)
            {
                overlay = BattleView.Panel("Overlay", Root, Color.white);
                overlay.rectTransform.Inset(0);
            }
            else
            {
                overlay = BattleView.Panel("Overlay", Root, Color.white, art.Sprite);
                overlay.material = art.Silhouette;
                PlacePicture(overlay);
            }
            Motion = Root.gameObject.AddComponent<FigureMotion>();
            Motion.Setup(overlay, BreathePhase * who.Slot + (mine ? 0 : BreathePhase / 2), Moves == null ? null : new[] { art.Bending, art.Silhouette, art.Dimmed });

            // ---- the hit chip on the belt (the cover shield is effect slot 0 on the plate, B14) ----
            Marks = Part(who.Hero.Name, layers.Plates, feet);   // 17.14.1: the chip draws with its plate, far to near, so a nearer body never hides it
            var chip = BattleView.Panel("Hit chip", Marks, BattleView.Amber, BattleView.Rounded);
            chip.type = Image.Type.Sliced;
            BattleView.SetKit(chip, "chip_gold_graphite");   // D1e: the kit's gold chip over the aimed enemy (B4 C2: its glass graphite)
            At(chip.rectTransform, HitChipPlace, new Vector2(HitChipWidth, HitChipHeight), new Vector2(0.5f, 0.5f));
            // B8: the kit chip has a navy face, so its words are white (the v2 still); the no-kit amber chip keeps navy words.
            var kitChip = BattleView.Ui("chip_gold_graphite") != null;
            HitText = BattleView.Label("Text", chip.rectTransform, "", 32, kitChip ? Color.white : BattleView.Body, TextAnchor.MiddleCenter);
            HitChip = chip.gameObject;
            HitChip.SetActive(false);

            // ---- the plate over the head (17.17), and its icon row in the layer under every bar ----
            PlateRoot = Part(who.Hero.Name, layers.Plates, feet);
            var plate = BattleView.NewRect("Plate", PlateRoot);
            At(plate, new Vector2(0, Height + PlateGap), new Vector2(PlateWidth, PlateHeight), new Vector2(0.5f, 0));
            Plate = plate.gameObject;
            Image Shape(string name, Color colour, float grow, float top = 0, float height = PlateHeight)
            {
                var image = BattleView.Panel(name, plate, colour, BarShape(mine, height));
                image.rectTransform.Band(top - grow, top + height + grow, -grow, -grow);
                return image;
            }
            var inkBar = BattleView.Ui(mine ? "ink_bar_you" : "ink_bar_them");
            if (inkBar != null) BattleView.Panel("Ink bar", plate, Color.white, inkBar).rectTransform.Band(-InkBarOver, InkBarHeight - InkBarOver, -InkBarSide, -InkBarSide);
            else
            {
                Shape("Edge", Ink, EdgeReach);
                Shape("Bone line", Bone, 3);
                Shape("Inside", Ink, 1.5f);
            }
            HealthRow = Shape("Health bar", inkBar != null ? Color.clear : Slate, 0, 0, HealthHeight).rectTransform;   // the ink bar draws its own empty part
            healthFill = Shape("Health", mine ? HealthYours : HealthTheirs, 0, 0, HealthHeight);
            BattleView.SetKit(healthFill, mine ? "ink_health_you" : "ink_health_them");
            healthFill.type = Image.Type.Filled;
            healthFill.fillMethod = Image.FillMethod.Horizontal;
            var inside = BarShape(mine, HealthHeight, 0.6f);
            for (var i = 1; i < HealthParts; i++)
            {
                var line = BattleView.Panel("Part line", plate, Ink).rectTransform;
                line.anchorMin = line.anchorMax = new Vector2((float)i / HealthParts, 1);   // where the ink pictures draw theirs
                line.sizeDelta = new Vector2(1.6f, HealthHeight);
                line.anchoredPosition = new Vector2(0, -HealthHeight / 2);
            }
            barrierFill = Slice("Barrier", plate, Color.white, BarrierShape(mine), 0, HealthHeight);   // over the dividers, in one piece
            markInk = Slice("Hurt mark ink", plate, Ink, inside, 0, HealthHeight);
            hurtMark = Slice("Hurt mark", plate, Color.white, inside, 0, HealthHeight);
            // The charge line is a row of the whole plate's shape, so its ends follow the frame's slope.
            var whole = BarShape(mine, PlateHeight, 1.4f);
            chargeFill = Slice("Charge", plate, ChargePale, whole, ChargeTop, ChargeHeight);
            // B108: a full charge pulses, inside the plate: a pale light over the gold.
            ReadyGlow = Slice("Ready glow", plate, ReadyPale, whole, ChargeTop, ChargeHeight).gameObject;
            ReadyGlow.AddComponent<Pulse>().Low = 0;
            ReadyGlow.SetActive(false);
            var gold = Shape("Acting frame", Color.white, FrameReach);
            var inkFrame = mine ? BattleView.Ui("ink_bar_frame") : null;   // the rival's, with points, is drawn by code
            gold.sprite = inkFrame ?? FrameShape(mine);
            if (inkFrame != null) gold.rectTransform.Band(-InkBarOver, InkBarHeight - InkBarOver, -InkBarSide, -InkBarSide);
            frame = gold.gameObject;
            frame.SetActive(false);

            IconRoot = Part(who.Hero.Name, layers.Icons, feet);
            IconRow = BattleView.NewRect("Icon row", IconRoot);
            At(IconRow, Vector2.zero, Vector2.zero, Vector2.zero);
            Pointer = InRow("Pointer", IconRow, PointerSize, "ink_pointer", PointerSprite(), Color.white).gameObject;
            Crown = InRow("Crown", IconRow, new Vector2(CrownSize, CrownSize), "ink_crown", BattleView.Spiked, BattleView.Gold).gameObject;
            Shield = Badge("Shield", "cover", BadgeCover, false, BadgeWidthNoNumber, BattleView.Ui("ink_shield") ?? BattleView.ShieldShape).gameObject;
            effectRow = BattleView.NewRect("Effects", IconRow);
            At(effectRow, Vector2.zero, Vector2.zero, Vector2.zero);
            foreach (var part in new[] { Pointer, Crown, Shield }) part.SetActive(false);

            ShowHealth(who.MaxHealth, who.MaxHealth, 0);   // a fight starts at full Health and no charge (reading R22)
            ShowCharge(0);
        }

        // A part of the figure in one layer: a point at the feet (its anchor is the layer's top middle, like the feet's numbers).
        static RectTransform Part(string name, RectTransform layer, Vector2 feet)
        {
            var rect = BattleView.NewRect(name, layer);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = Vector2.zero;
            rect.anchoredPosition = feet;
            return rect;
        }

        // A box of the given size whose pivot is at a place measured from the parent's bottom middle.
        static void At(RectTransform rect, Vector2 place, Vector2 size, Vector2 pivot)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0);
            rect.pivot = pivot;
            rect.sizeDelta = size;
            rect.anchoredPosition = place;
        }

        // A copy of the hero's picture, `at` px off its place (a glow's copies); it changes drawing with the figure from now on.
        void PlacePicture(Image image, Vector2 at = default)
        {
            pictures.Add((image, at));
            PutDrawing(image, art.Sprite, at, 1);
        }

        // A drawing's box (8.11 F5): its own size, scaled so `Stands` of its px are H (a 512 x 1024 figure: H x 1024/700 tall), its
        // pivot read from the sprite (the feet point), put on the figure's feet. The rival's is flipped about that pivot, so its
        // feet stay on the square.
        void PutDrawing(Image image, Sprite drawing, Vector2 at, float size)
        {
            var rect = image.rectTransform;
            image.sprite = drawing;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0);   // the feet: the figure's box has its pivot there
            rect.pivot = drawing.pivot / drawing.rect.size;
            rect.sizeDelta = drawing.rect.size * (Height / art.Stands);
            rect.anchoredPosition = at;
            rect.localScale = new Vector3(facing * size, size, 1);
        }

        // A rim: the picture drawn again behind the figure as a flat colour, with uGUI's Outline effect moving four copies
        // `distance` px each way, so the colour shows round the figure's own shape (8.11 F7).
        GameObject Rim(string name, Color colour, float distance)
        {
            var image = BattleView.Panel(name, Root, colour, art.Sprite);
            image.material = art.Silhouette;
            PlacePicture(image);
            var outline = image.gameObject.AddComponent<Outline>();
            outline.effectColor = colour;
            outline.effectDistance = new Vector2(distance, -distance);
            outline.useGraphicAlpha = false;   // every copy at the colour's own alpha
            return image.gameObject;
        }

        // A hollow outline of the parent's box, grown by `grow` px on every side, `thickness` px wide: four bars.
        static GameObject Frame(string name, RectTransform parent, Color color, float grow, float thickness)
        {
            var frame = BattleView.NewRect(name, parent);
            frame.Inset(-grow);
            void Bar(string side, Vector2 min, Vector2 max, Vector2 offMin, Vector2 offMax)
            {
                var bar = BattleView.Panel(side, frame, color).rectTransform;
                bar.anchorMin = min;
                bar.anchorMax = max;
                bar.offsetMin = offMin;
                bar.offsetMax = offMax;
            }
            Bar("Top", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -thickness), Vector2.zero);
            Bar("Bottom", new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, thickness));
            Bar("Left", new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, thickness), new Vector2(thickness, -thickness));
            Bar("Right", new Vector2(1, 0), new Vector2(1, 1), new Vector2(-thickness, thickness), new Vector2(0, -thickness));
            return frame.gameObject;
        }

        // ---- the placeholder figure (OWNER, grill Q6; 17.3.1's table) ---------------------------------------------------

        static readonly Color OutlineColour = new Color32(0x10, 0x13, 0x1A, 0xFF);

        void DrawPlaceholder(RectTransform box, Fighter who)
        {
            // A slightly different shade per hero: from the side's colour toward white by the hero's place.
            var shade = Color.Lerp(side, Color.white, 0.07f * (who.Slot % 5));
            var legs = Color.Lerp(shade, Color.black, 0.35f);

            // In shares of the height H, x from the middle (toward the enemy is +), y up from the feet.
            Piece("Back leg", box, legs, -0.13f, 0, -0.02f, 0.45f, null);
            Piece("Front leg", box, legs, 0.02f, 0, 0.13f, 0.45f, null);
            Piece("Torso", box, shade, -0.15f, 0.42f, 0.15f, 0.78f, null);
            Piece("Head", box, shade, -0.11f, 0.78f, 0.11f, 1.0f, BattleView.Rounded);   // 22 % of the height across

            // One arm toward the enemy, from the shoulder, down and forward.
            var arm = Piece("Arm", box, shade, 0.10f, 0.46f, 0.17f, 0.76f, null);
            arm.rectTransform.pivot = new Vector2(0.5f, 1);                                  // turn it about the shoulder
            arm.rectTransform.anchoredPosition = new Vector2(0.135f * facing * Height, 0.76f * Height);
            arm.rectTransform.localRotation = Quaternion.Euler(0, 0, 35 * facing);           // its hand swings toward the enemy

            // The initial on the chest, about two thirds up, white with an outline: 12 % of the height, at least 28 px.
            var size = Mathf.Max(28, Mathf.RoundToInt(0.12f * Height));
            Initial = BattleView.Label("Initial", box, who.Hero.Name.Substring(0, 1), size, Color.white, TextAnchor.MiddleCenter);
            At(Initial.rectTransform, new Vector2(0, 0.67f * Height), new Vector2(0.3f * Height, size + 8), new Vector2(0.5f, 0.5f));
            Initial.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2, -2);
        }

        Image Piece(string name, RectTransform box, Color colour, float x0, float y0, float x1, float y1, Sprite sprite)
        {
            if (facing < 0) (x0, x1) = (-x1, -x0);
            var image = BattleView.Panel(name, box, colour, sprite);
            var rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0);
            rect.pivot = Vector2.zero;
            rect.sizeDelta = new Vector2((x1 - x0) * Height, (y1 - y0) * Height);
            rect.anchoredPosition = new Vector2(x0 * Height, y0 * Height);
            var outline = image.gameObject.AddComponent<Outline>();   // the dark outline of 17.1's look
            outline.effectColor = OutlineColour;
            outline.effectDistance = new Vector2(3, -3);
            painted.Add((image, colour));
            return image;
        }

        // ---- the floor under the feet ----------------------------------------------------------------------------------------

        /// <summary>The floor's size under a hero of height <paramref name="height"/>.</summary>
        public static Vector2 FloorSize(float height, bool mine) => new Vector2(1, mine ? DiscFlat : DiamondFlat) * ((mine ? DiscShare : DiamondShare) * height);

        // The inked floor in the colour; without the kit, filled with it, a brighter line round it and ink outside.
        GameObject Floor(string name, Color colour, float grow)
        {
            var mine = Who.Side == Side.Player;
            var shape = mine ? BattleView.FloorDisc : BattleView.Diamond;
            var dark = Color.Lerp(Color.black, colour, 0.62f);
            var size = FloorSize(Height, mine) * grow;
            var inked = BattleView.Inked(name, Ground, mine ? "ink_floor_disc" : "ink_floor_diamond", size.x / InkFloorWidth);
            if (inked != null)
            {
                inked.color = colour;
                return inked.gameObject;
            }
            var floor = BattleView.Panel(name, Ground, Ink, shape);
            floor.rectTransform.anchorMin = floor.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            floor.rectTransform.sizeDelta = size;
            BattleView.Panel("Line", floor.rectTransform, colour, shape).rectTransform.Inset(2);
            BattleView.Panel("Fill", floor.rectTransform, dark, shape).rectTransform.Inset(5);
            return floor.gameObject;
        }

        // ---- what it shows -----------------------------------------------------------------------------------------------

        public Fighter Who { get; }
        /// <summary>The square's scale, and the figure's height on screen.</summary>
        public float Scale { get; }
        public float Height { get; }
        /// <summary>The figure's box: the body (0.38 H by H), its pivot on the feet. Moves for the step and the shake.</summary>
        public RectTransform Root { get; }
        /// <summary>The ground ring's part (in the rings layer).</summary>
        public RectTransform Ground { get; }
        /// <summary>The hit chip's part (in the plates layer, just under its own plate; 17.14.1).</summary>
        public RectTransform Marks { get; }
        /// <summary>The plate's part (in the plates layer).</summary>
        public RectTransform PlateRoot { get; }
        /// <summary>The plate: Health and charge. Hidden when the hero falls.</summary>
        public GameObject Plate { get; }
        /// <summary>The Health bar of the plate (its empty part).</summary>
        public RectTransform HealthRow { get; }
        /// <summary>The icon row's part, in the layer under every bar, and the row itself: a point at the bar's left edge, over it.</summary>
        public RectTransform IconRoot { get; }
        public RectTransform IconRow { get; }
        readonly RectTransform effectRow;
        /// <summary>The floor in the side's colour under a standing hero.</summary>
        public GameObject Shadow { get; }
        /// <summary>The gold outline of the acting hero (17.3.1).</summary>
        public GameObject Ring { get; }
        /// <summary>The figure itself (the placeholder's pieces, or the picture). Hidden when the hero falls.</summary>
        public GameObject Box { get; }
        /// <summary>The picture's image; null for a placeholder.</summary>
        public Image Drawing { get; }
        public Text Initial { get; private set; }
        public GameObject Crown { get; }
        /// <summary>The Health the bar shows (the plate has no number since D1e; the hero card has it).</summary>
        public int ShownHealth { get; private set; }
        /// <summary>The effect icons in the order the effects were put on, the "+N" slot last when there are more than fit.</summary>
        public IReadOnlyList<Icon> Icons => icons;
        public bool KnockedOut { get; private set; }
        /// <summary>The charge line's colour: pale blue, or gold when the ultimate is ready.</summary>
        public Color ChargeColour => chargeFill.color;
        /// <summary>The shares of the bars that show as Health and as charge (0 to 1).</summary>
        public float HealthShown { get; private set; }
        public float ChargeShown { get; private set; }
        /// <summary>The light over a full charge line, pulsing while the ultimate is ready.</summary>
        public GameObject ReadyGlow { get; }
        static readonly Color ReadyPale = new Color32(0xFF, 0xDE, 0x8C, 0xFF);
        /// <summary>The gold frame round the acting hero's plate (17.17).</summary>
        public GameObject ActingFrame => frame;

        // A row of a bar's shape, `top` px down and `height` high, as wide as the plate until ShowPart cuts it.
        static RawImage Slice(string name, RectTransform plate, Color colour, Sprite shape, float top, float height)
        {
            var rect = BattleView.NewRect(name, plate);
            rect.Band(top, top + height, 0, 0);
            var image = rect.gameObject.AddComponent<RawImage>();
            image.texture = shape.texture;
            image.color = colour;
            image.raycastTarget = false;
            var tall = shape.rect.height / BarDetail;
            image.uvRect = new Rect(0, 1 - (top + height) / tall, 1, height / tall);
            return image;
        }

        // Shows the slice from one share of the plate's width to another, keeping the shape's slope or round end there.
        static void ShowPart(RawImage slice, float from, float to)
        {
            from = Mathf.Clamp01(from);
            to = Mathf.Clamp01(to);
            slice.gameObject.SetActive(to > from);
            slice.rectTransform.anchorMin = new Vector2(from, 1);
            slice.rectTransform.anchorMax = new Vector2(to, 1);
            slice.uvRect = new Rect(from, slice.uvRect.y, to - from, slice.uvRect.height);
        }

        // A share of a bar as a share of the plate's width: the rival's bars count between their points.
        float End(float point, float share)
        {
            if (share <= 0 || share >= 1) return Mathf.Clamp01(share);
            if (Who.Side == Side.Player) point = 0;
            return (point + (PlateWidth - 2 * point) * share) / PlateWidth;
        }

        /// <summary>
        /// The Health bar always stands for max Health, so a Barrier never makes Health look smaller. The Barrier is a striped
        /// light-blue stretch from where Health ends; where it doesn't fit it lies back over the end of Health, at its full width
        /// (B138, OWNER "Keep one bar"). A white mark stands where Health ends, or on the Barrier's left edge. However little Health
        /// is left, <see cref="LeastHealth"/> shows until the hero is knocked out; a Barrier shows at least <see cref="LeastBarrier"/>.
        /// </summary>
        public void ShowHealth(int health, int maxHealth, int barrier)
        {
            ShownHealth = health;
            HealthShown = maxHealth > 0 ? (float)health / maxHealth : 0;
            const float markHalf = HurtMarkInk / 2 / PlateWidth, leastBarrier = LeastBarrier / PlateWidth;
            var point = Who.Side == Side.Player ? 0 : HealthPoint / PlateWidth;
            var healthEnd = End(HealthPoint, HealthShown);
            if (health > 0) healthEnd = Mathf.Max(healthEnd, point + LeastHealth / PlateWidth + markHalf);
            float mark = healthEnd, end = healthEnd;
            if (barrier > 0)
            {
                var share = (float)barrier / maxHealth;
                end = Mathf.Max(End(HealthPoint, HealthShown + share), healthEnd + markHalf + leastBarrier);
                if (HealthShown + share > 1 || end > 1 - point)   // no room after Health: back over its end, at its full width
                {
                    end = 1;
                    mark = Mathf.Min(healthEnd, End(HealthPoint, 1 - share), 1 - point - leastBarrier - markHalf);
                }
            }
            healthFill.fillAmount = healthEnd;
            ShowPart(barrierFill, mark, end);
            var hurt = mark > 0 && mark < 1 ? 0.5f / PlateWidth : 0;   // no mark on a full or an empty bar
            ShowPart(markInk, mark - HurtMarkInk * hurt, mark + HurtMarkInk * hurt);
            ShowPart(hurtMark, mark - HurtMark * hurt, mark + HurtMark * hurt);
        }

        /// <summary>The charge line, 0–100; at 100 gold with a pulsing light (both sides, 17.3.1).</summary>
        public void ShowCharge(double charge)
        {
            ChargeShown = Mathf.Clamp01((float)(charge / 100));
            ShowPart(chargeFill, 0, End(ChargePoint, ChargeShown));
            var ready = charge >= 100;
            chargeFill.color = ready ? ChargeGold : ChargePale;
            ReadyGlow.SetActive(ready);
        }

        /// <summary>The leader's crown on the plate (17.3.1).</summary>
        public void ShowCrown(bool leader)
        {
            Crown.SetActive(leader);
            LayOutRow();
        }

        /// <summary>
        /// The effect icons (02 GDD 17.17), in the order the effects were put on: a green round-cornered badge for a buff, a red
        /// jagged one for a bad effect (a shape, not only a colour), the white symbol and the turns left inside. A covered hero's
        /// shield takes the first of the three places; with more effects than fit, the last place reads "+N", N being the effects
        /// not shown.
        /// </summary>
        public void ShowEffects(IReadOnlyList<Effect> effects, int turnsStarted)
        {
            shownEffects = effects;
            shownTurns = turnsStarted;
            BattleView.Clear(effectRow);
            icons.Clear();
            var room = MaxIcons - (Shield.activeSelf ? 1 : 0);
            var shown = effects.Count > room ? room - 1 : effects.Count;
            for (var i = 0; i < shown; i++) icons.Add(EffectIcon(effects[i], turnsStarted));
            if (shown < effects.Count) icons.Add(MoreIcon(effects.Count - shown));
            LayOutRow();
        }

        // Pointer, crown, shield, effects, from the bar's left edge. The acting hero's pointer keeps its place while it is hidden.
        void LayOutRow()
        {
            var yours = Acting && Who.Side == Side.Player;
            IconRow.anchoredPosition = new Vector2(-PlateWidth / 2, Height + PlateGap + PlateHeight + (!Acting ? IconRise : yours ? IconRiseActing : IconRiseRivalActing));
            var x = 0f;
            void Next(RectTransform rect, float place, float inset, float up)
            {
                rect.anchoredPosition = new Vector2(x + inset, up);
                x += place;
            }
            if (yours) Next((RectTransform)Pointer.transform, PointerPlace, 2, 3);
            if (Crown.activeSelf) Next((RectTransform)Crown.transform, CrownPlace, 1, 3);
            if (Shield.activeSelf) Next((RectTransform)Shield.transform, BadgePlaceNoNumber, 0, 0);
            foreach (var icon in icons) Next(icon.Rect, icon.Turns != null ? BadgePlace : BadgePlaceNoNumber, 0, 0);
        }

        // A picture in the icon row, its bottom left on the row until LayOutRow places it: the inked piece (its torn edge past
        // the size), or a plain shape without the kit (tests).
        static Image InRow(string name, RectTransform row, Vector2 size, string piece, Sprite plain, Color colour)
        {
            var inked = BattleView.Ui(piece) != null;
            var image = BattleView.Panel(name, row, inked ? Color.clear : colour, inked ? null : plain);
            At(image.rectTransform, Vector2.zero, size, Vector2.zero);
            if (inked) BattleView.Inked("Ink", image.rectTransform, piece);
            return image;
        }

        // The badge: the inked one of its kind (good, bad, cover) or a plain shape, the symbol on its left or in its middle.
        RectTransform Badge(string name, string kind, Color colour, bool jagged, float width, Sprite symbol, RectTransform row = null)
        {
            var rect = BattleView.NewRect(name, row != null ? row : IconRow);
            At(rect, Vector2.zero, new Vector2(width, BadgeHeight), Vector2.zero);
            var shape = jagged ? BattleView.Spiked : BattleView.Rounded;
            var piece = "ink_badge_" + kind + (width > BadgeWidthNoNumber ? "" : "_small");
            if (BattleView.Ui(piece) != null) BattleView.Inked("Frame", rect, piece);
            else foreach (var (part, paint, grow) in new[] { ("Edge", Ink, jagged ? 6 : 2), ("Frame", colour, jagged ? 3 : -1) })
            {
                var image = BattleView.Panel(part, rect, paint, shape);
                if (!jagged) image.type = Image.Type.Sliced;
                image.rectTransform.Inset(-grow);
            }
            if (symbol != null)
            {
                var picture = BattleView.Panel("Picture", rect, BattleView.InkBone, symbol);
                picture.preserveAspect = true;
                At(picture.rectTransform, new Vector2(width > BadgeWidthNoNumber ? 15 - width / 2 : 0, BadgeHeight / 2), new Vector2(29, 29), new Vector2(0.5f, 0.5f));
            }
            return rect;
        }

        Icon EffectIcon(Effect effect, int turnsStarted)
        {
            var look = EffectLook.For(effect.Kind);
            var turns = HeroCard.EffectChip(effect, turnsStarted).Count;
            var symbol = BattleView.Ui("ink_fx_" + effect.Kind);
            var rect = Badge(effect.Kind, look.Bad ? "bad" : "good", look.Bad ? BadgeBad : BadgeGood, look.Bad, turns.Length > 0 ? BadgeWidth : BadgeWidthNoNumber, symbol, effectRow);
            Text mark = null, number = null;
            if (symbol == null) mark = BattleView.Label("Mark", rect, look.Mark, MarkSize, Color.white, TextAnchor.MiddleCenter);   // no kit (tests)
            if (turns.Length > 0)
            {
                number = BattleView.Label("Turns", rect, turns, BadgeNumberSize, Color.white, TextAnchor.MiddleCenter);
                At(number.rectTransform, new Vector2(BadgeWidth / 2 - 10, BadgeHeight / 2), new Vector2(20, BadgeHeight), new Vector2(0.5f, 0.5f));
                BattleView.InkEdge(number, 2);
            }
            return new Icon { Kind = effect.Kind, Rect = rect, Frame = rect.Find("Frame").GetComponent<Image>(), Mark = mark, Turns = number, Bad = look.Bad };
        }

        Icon MoreIcon(int more)
        {
            var frame = BattleView.Panel("More", effectRow, BattleView.Body, BattleView.Rounded);   // a dark chip
            At(frame.rectTransform, Vector2.zero, new Vector2(BadgeWidthNoNumber, BadgeHeight), Vector2.zero);
            frame.type = Image.Type.Sliced;
            var mark = BattleView.Label("Mark", frame.rectTransform, "+" + more, MoreSize, Color.white, TextAnchor.MiddleCenter);
            return new Icon { Rect = frame.rectTransform, Frame = frame, Mark = mark };
        }

        /// <summary>The plate and everything in the icon row where the hero stands (<see cref="Stands"/>), as places on the field (y up): what
        /// damage numbers and the skill strip keep clear of.</summary>
        public IEnumerable<Rect> PlateBoxes()
        {
            var feet = Stands;
            yield return new Rect(feet.x - PlateWidth / 2, feet.y + Height + PlateGap, PlateWidth, PlateHeight);
            var row = feet + IconRow.anchoredPosition;
            foreach (var part in icons.Select(i => i.Rect).Concat(new[] { Pointer, Crown, Shield }.Where(p => p.activeSelf).Select(p => (RectTransform)p.transform)))
                yield return new Rect(row + part.anchoredPosition, part.sizeDelta);
        }

        /// <summary>The head where the hero stands, up to the bar over it, as a place on the field.</summary>
        public Rect HeadBox => new Rect(Stands.x - HeadWide / 2 * Height, Stands.y + (1 - HeadTall) * Height, HeadWide * Height, HeadTall * Height + PlateGap);
        const float HeadWide = 0.14f, HeadTall = 0.2f;

        const int BarDetail = 4;
        static readonly Dictionary<(bool, float, float), Sprite> barShapes = new Dictionary<(bool, float, float), Sprite>();
        // A white bar as wide as the plate, drawn by code at BarDetail times its size: round ends for yours, points for the rival's; `inset` px smaller all round.
        static Sprite BarShape(bool mine, float height, float inset = 0)
        {
            if (barShapes.TryGetValue((mine, height, inset), out var made) && made != null) return made;
            const int k = BarDetail;
            return barShapes[(mine, height, inset)] = BattleView.DrawnShape(mine ? "Bar, round ends" : "Bar, pointed ends", (int)PlateWidth * k, (int)height * k, (px, py) =>
                (Inside(mine, height, px / k, py / k) - inset) * k);
        }

        // How far inside the bar's outline a point of it is, in px: round ends for yours, points for the rival's.
        static float Inside(bool mine, float height, float px, float py)
        {
            float half = height / 2, round = Mathf.Min(half, 7);
            float x = PlateWidth / 2 - Mathf.Abs(px - PlateWidth / 2), v = Mathf.Abs(py - half);   // in from the nearer end; off the middle line
            return mine ? round - new Vector2(Mathf.Max(round - x, 0), Mathf.Max(v - (half - round), 0)).magnitude
                        : Mathf.Min(half - v, (x - 1.2f - v * 0.85f) * 0.762f);   // the ink pictures' slope
        }

        static readonly Dictionary<bool, Sprite> barrierShapes = new Dictionary<bool, Sprite>();
        // The Barrier's part of the bar, drawn by code in colour: slanted white stripes on light blue, so it never passes for Health.
        static Sprite BarrierShape(bool mine)
        {
            if (barrierShapes.TryGetValue(mine, out var made) && made != null) return made;
            const int k = BarDetail;
            const float step = 11, stripe = 4.8f;   // px along the bar: from one stripe to the next, and a stripe's width
            return barrierShapes[mine] = BattleView.DrawnPicture(mine ? "Barrier, round ends" : "Barrier, pointed ends", (int)PlateWidth * k, (int)HealthHeight * k, (px, py) =>
            {
                var off = Mathf.Abs(Mathf.Repeat((px + py) / k, step) - step / 2);   // from the middle of the nearest stripe
                var colour = Color.Lerp(BattleView.LightBlue, Color.white, (stripe / 2 - off) * k * 0.7f + 0.5f);   // 0.7: the slant's soft edge
                colour.a = Mathf.Clamp01((Inside(mine, HealthHeight, px / k, py / k) - 0.6f) * k + 0.5f);
                return colour;
            });
        }

        static readonly Dictionary<bool, Sprite> frameShapes = new Dictionary<bool, Sprite>();
        // The gold frame: 4 px of gold with ink both sides, drawn by code in colour: round corners for yours, points for the rival's.
        static Sprite FrameShape(bool mine)
        {
            if (frameShapes.TryGetValue(mine, out var made) && made != null) return made;
            const int k = 4;
            float w = PlateWidth + 2 * FrameReach, h = PlateHeight + 2 * FrameReach, round = 7 + FrameReach;
            return frameShapes[mine] = BattleView.DrawnPicture(mine ? "Acting frame, round" : "Acting frame, pointed", (int)w * k, (int)h * k, (px, py) =>
            {
                float x = w / 2 - Mathf.Abs(px / k - w / 2), y = h / 2 - Mathf.Abs(py / k - h / 2);
                var inside = mine ? round - new Vector2(Mathf.Max(round - x, 0), Mathf.Max(round - y, 0)).magnitude   // px in from the frame's outside
                                  : Mathf.Min(y, (x - (h / 2 - y) * 0.85f) * 0.762f);   // BarShape's slope
                float On(float from, float to) => Mathf.Clamp01((inside - from) * k + 0.5f) * Mathf.Clamp01((to - inside) * k + 0.5f);
                var colour = Color.Lerp(Ink, ChargeGold, On(1, 5));
                colour.a = On(0, 5.8f);
                return colour;
            });
        }

        // ---- the movements (P2b-04; 02 GDD 17.6) -----------------------------------------------------------------------------

        /// <summary>How far the acting rival steps toward the middle, and yours toward you (down; 17.17), and how long that takes; the shake's size and length; the knocked-out figure's slide (its own beat).</summary>
        public const float StepPixels = 30, StepDown = 24, StepSeconds = 0.15f, ShakePixels = 14, ShakeSeconds = 0.3f, FallPixels = 180, FallSeconds = 0.4f;

        /// <summary>Where the figure stands (its square's feet); a step goes out from here and comes back to it.</summary>
        public Vector2 Rest { get; }

        bool stepped;

        Vector2 Step => Who.Side == Side.Player ? new Vector2(0, -StepDown) : new Vector2(-StepPixels, 0);
        /// <summary>Where the figure stands once any step has settled: its square, or one step from it while it acts.</summary>
        public Vector2 Stands => stepped ? Rest + Step : Rest;

        // Every part moves together (figure, ring, marks, plate), each by its own Mover on the same time, so they stay together.
        IEnumerable<RectTransform> Parts => new[] { Root, Ground, Marks, PlateRoot, IconRoot };

        static Mover MoverOf(RectTransform part) =>
            part.TryGetComponent<Mover>(out var mover) ? mover : part.gameObject.AddComponent<Mover>();

        /// <summary>The acting hero, either side: a gold outline, floor and frame round the plate (17.17), and a step while it acts, plate
        /// and icons too: yours 24 px down, toward you, the rival 30 px toward the middle. Only yours has the pointer. The plate keeps
        /// its place in the drawing order (17.3.1).</summary>
        public void ShowActing(bool acting)
        {
            var on = acting && !KnockedOut;
            Ring.SetActive(on);
            ActingFloor.SetActive(on);
            Shadow.SetActive(!on && !KnockedOut);
            frame.SetActive(on);
            if (!on) ShowPointer(false);
            Acting = on;
            LayOutRow();
            if (on == stepped) return;
            stepped = on;
            foreach (var part in Parts) MoverOf(part).MoveTo(Stands, StepSeconds);
        }

        /// <summary>The breathe, flash and wind-up of this hero (01 Vision <i>Battle animation</i>).</summary>
        public FigureMotion Motion { get; }
        /// <summary>Each hero's breath starts this many seconds after the one before, so a team never breathes in step.</summary>
        public const float BreathePhase = 0.37f;

        /// <summary>The attack lunge: the whole hero (ring, plate, marks too) out toward the middle and back, in
        /// <see cref="FigureMotion.Timing.LungeSeconds"/>; it springs out of a wind-up's crouch.</summary>
        public void Lunge(Vector2? toward = null)
        {
            if (KnockedOut) return;
            var t = FigureMotion.Tune;
            Motion.Release();
            var by = toward ?? new Vector2(facing * t.LungePixels, 0);   // B92: BattleView.LungeBy picks a way past teammates
            foreach (var part in Parts) MoverOf(part).Nudge(by, t.LungeSeconds, t.LungeOutShare);
        }

        /// <summary>A hit lands: the red flash and a small push back, away from the middle.</summary>
        public void Hit()
        {
            if (KnockedOut) return;
            var t = FigureMotion.Tune;
            Motion.Flash();
            if (Moves != null) { Moves.Play(FigureMoves.Hit); return; }
            var by = new Vector2(-facing * t.RecoilPixels, 0);
            foreach (var part in Parts) MoverOf(part).Nudge(by, t.HitSeconds, 0.25f);
        }

        /// <summary>The Ultimate's wind-up before the cut-in: crouch and gold glow, held until the lunge.</summary>
        public void WindUp()
        {
            if (KnockedOut) return;
            Motion.WindUp();
            Moves?.Play(FigureMoves.WindUp);
        }

        /// <summary>The wind-up ends with no lunge after it (a skill that touches no enemy; B123).</summary>
        public void Settle()
        {
            Motion.Release();
            Moves?.Rest();
        }

        // ---- the quick moves of a hero with drawings (card 111; FigureMoves) ----------------------------------------------

        /// <summary>The player of this hero's drawn moves; null for a hero with one picture, who is moved by code alone.</summary>
        public FigureMoves Moves { get; private set; }

        /// <summary>From the feet point to the middle of the anchor's head in the <c>strike</c> drawing, and to the hand that holds
        /// the chain in <c>throw</c> and <c>pull</c>, in shares of the hero's height (measured in cut_moves.py, HeroHQ-ArtSource/thordis/inked).</summary>
        const float StrikeReach = 0.668f;
        static readonly Vector2 ThrowHand = new Vector2(0.588f, 0.67f), PullHand = new Vector2(0.26f, 0.5f);
        /// <summary>Where the thrown anchor bites: this share of the target's height up, and in front of its middle.</summary>
        public const float BiteUp = 0.3f, BiteFront = 0.16f;
        /// <summary>A dropped anchor's middle over the floor, in shares of the thrower's height, and how far its loose chain hangs, in shares of its length.</summary>
        const float FloorLift = 0.06f, SagShare = 0.12f;
        /// <summary>How far the dragged target is jerked toward the thrower, and how long until it is back.</summary>
        public const float JerkPixels = 70, JerkSeconds = 0.5f;
        const float TrailAlpha = 0.3f;

        Image trail, chain, anchor, fallingDrawing;
        ChainSag sag;
        HeroFigure target;
        Vector2? drop;   // from the feet; null when the anchor bites
        /// <summary>The middle of the empty strip between the two teams, from its far end to its near one: a dodged anchor drops there.</summary>
        public (Vector2 far, Vector2 near) Gap;

        /// <summary>The thrown anchor, a part of its own over every body; null for a hero who throws none.</summary>
        public RectTransform Anchor => anchor != null ? anchor.rectTransform : null;
        /// <summary>Where the drawing's feet are while it is away from its square, as a height on the field; null at home. Beside the target it is the target's own.</summary>
        public float? AwayAt { get; private set; }
        /// <summary>The drawing left its square, moved on or came home: the figures' drawing order changes (B125).</summary>
        public System.Action Travelled;

        // The faint copy behind the drawing, the chain and the flying anchor, off until a step asks for them. The copy and
        // the chain lie under the drawing: a chain comes out from behind the fist.
        void BuildMoves(Color tint)
        {
            Image Part(string name, Sprite sprite)
            {
                var image = BattleView.Panel(name, Root, tint, sprite);
                image.transform.SetSiblingIndex(Box.transform.GetSiblingIndex());
                image.gameObject.SetActive(false);
                return image;
            }
            trail = Part("Trail", art.Sprite);
            if (art.Moves.TryGetValue("chain", out var link) && art.Moves.TryGetValue("anchor", out var head))
            {
                chain = Part("Chain", link);
                chain.type = Image.Type.Tiled;
                chain.rectTransform.pivot = new Vector2(0, 0.5f);
                sag = chain.gameObject.AddComponent<ChainSag>();
                anchor = Part("Anchor", head);
                anchor.rectTransform.pivot = head.pivot / head.rect.size;
                chain.rectTransform.anchorMin = chain.rectTransform.anchorMax = new Vector2(0.5f, 0);
                // Over every body (BattleView.OrderFigures leaves it last): it bites in front of a target who stands nearer than the thrower.
                anchor.rectTransform.SetParent(Root.parent, false);
                anchor.rectTransform.anchorMin = anchor.rectTransform.anchorMax = new Vector2(0.5f, 1);
                anchor.gameObject.AddComponent<Canvas>();
            }
            Moves = Root.gameObject.AddComponent<FigureMoves>();
            Moves.Setup(this);
        }

        /// <summary>
        /// The hero attacks <paramref name="on"/>: with drawings, a dash to it and a strike, or for a Special the thrown anchor if it
        /// has one; without them, the lunge <paramref name="lunge"/> px out. Returns the seconds until the blow lands.
        /// <paramref name="lands"/>: the fight says it hits (a dodged anchor drops short and drags nobody).
        /// </summary>
        public float Attack(HeroFigure on, bool special, bool lands, Vector2 lunge)
        {
            if (KnockedOut) return 0;
            if (Moves == null || on == null)
            {
                Moves?.Rest();
                Lunge(lunge);
                return FigureMotion.Tune.LungeReach;
            }
            target = on;
            drop = lands ? (Vector2?)null : DropAt();
            var woundUp = Motion.WindingUp;
            Motion.Release();
            return Moves.Play(special && chain != null ? lands ? FigureMoves.Throw : FigureMoves.ThrowShort : FigureMoves.Attack, woundUp);
        }

        // Where the way to the target crosses the strip between the teams, on the floor; a little on the thrower's side, clear of the other front row.
        Vector2 DropAt()
        {
            var from = new Vector2(Stands.x + facing * ThrowHand.x * Height, Stands.y);
            float Side(Vector2 p) => (p.x - Gap.far.x) * (Gap.near.y - Gap.far.y) - (p.y - Gap.far.y) * (Gap.near.x - Gap.far.x);
            var share = Mathf.Clamp(Side(from) / (Side(from) - Side(target.Rest)) * 0.85f, 0.15f, 0.85f);
            return Vector2.Lerp(from, target.Rest, share) + new Vector2(0, FloorLift * Height) - Stands;
        }

        /// <summary>A skill missed this hero: with drawings, they lean out of the way.</summary>
        public void Dodge()
        {
            if (!KnockedOut) Moves?.Play(FigureMoves.Dodge);
        }

        /// <summary>This hero's side won: with drawings, they celebrate until the screen goes. False: nothing to show.</summary>
        public bool Win()
        {
            if (KnockedOut || Moves == null) return false;
            Moves.Play(FigureMoves.Win);
            return true;
        }

        // Dragged toward the thrower and back. Only the body and its floor disc: the Health bar stays readable.
        void Jerk(Vector2 toward)
        {
            if (KnockedOut) return;
            foreach (var part in new[] { Root, Ground }) MoverOf(part).Nudge(toward.normalized * JerkPixels, JerkSeconds, 0.25f);
        }

        // A step's place from the feet. On the way to a target the hero also takes its size: the field shrinks into the distance.
        (Vector2 at, float size) PlaceOf(FigureMoves.Step step)
        {
            var at = new Vector2(facing * step.X * Height / BaseHeight, 0);
            if (step.Way == 0) return (at, 1);
            var there = target.Scale / Scale;   // how much smaller or bigger the hero is on the target's square
            var beside = target.Stands - new Vector2(facing * StrikeReach * Height * there, 0) - Stands;
            return (at + beside * step.Way, Mathf.Lerp(1, there, step.Way));
        }

        /// <summary>A new step of a move: its drawing, on the figure and every light round it, or on the fallen copy.</summary>
        public void ShowStep(FigureMoves.Step step, FigureMoves.Step before)
        {
            var (at, size) = PlaceOf(step);
            var away = step.Way == 0 ? (float?)null : step.Way > 0.9f ? target.Rest.y : Stands.y + at.y;
            if (away != AwayAt)
            {
                AwayAt = away;
                Travelled?.Invoke();
            }
            var drawing = art.Moves[step.Drawing];
            if (fallingDrawing != null) PutDrawing(fallingDrawing, drawing, at, size);
            else foreach (var (image, own) in pictures) PutDrawing(image, drawing, at + own, size);
            Motion.Bends = step.Drawing == FigureMoves.Ready;
            trail.gameObject.SetActive(step.Trail);
            if (step.Trail)
            {
                var (from, was) = PlaceOf(before);
                PutDrawing(trail, art.Moves[before.Drawing], (from + at) / 2, (was + size) / 2);
                trail.color = new Color(Drawing.color.r, Drawing.color.g, Drawing.color.b, TrailAlpha);
            }
            if (step.Pulls) target.Jerk(Stands - target.Stands);
            FollowStep(step, 0);
        }

        /// <summary>Every frame of a step, <paramref name="share"/> of it gone: the chain follows the body it holds; a fallen hero fades.</summary>
        public void FollowStep(FigureMoves.Step step, float share)
        {
            if (step.Fades && fallingDrawing != null) fallingDrawing.color = new Color(fallingDrawing.color.r, fallingDrawing.color.g, fallingDrawing.color.b, 1 - share);
            if (chain == null) return;
            var thrown = step.Hook >= 0;
            chain.gameObject.SetActive(thrown);
            anchor.gameObject.SetActive(thrown);
            if (!thrown) return;
            var px = Height / art.Stands;   // one px of the drawings on screen
            var hand = (step.Drawing == "pull" ? PullHand : ThrowHand) * Height;
            hand = new Vector2(facing * hand.x, hand.y) + PlaceOf(step).at;
            var bite = target.Root.anchoredPosition - Root.anchoredPosition + new Vector2(-facing * BiteFront, BiteUp) * target.Height;
            var ring = Vector2.Lerp(hand, drop ?? bite, step.Hook);
            // Both are drawn pointing right: turned along the chain, and for the rival flipped first.
            var along = ring - hand;
            var turn = Quaternion.Euler(0, 0, Mathf.Atan2(along.y, along.x * facing) * Mathf.Rad2Deg * facing);
            chain.rectTransform.anchoredPosition = hand;
            chain.rectTransform.sizeDelta = new Vector2(along.magnitude / px, chain.sprite.rect.height);
            chain.rectTransform.localScale = new Vector3(facing * px, px, 1);
            chain.rectTransform.localRotation = turn;
            sag.Hang(step.Loose * SagShare * chain.rectTransform.sizeDelta.x);
            anchor.rectTransform.anchoredPosition = Root.anchoredPosition + ring;
            anchor.rectTransform.sizeDelta = anchor.sprite.rect.size;
            var far = px * Mathf.Lerp(1, target.Scale / Scale, step.Hook);
            anchor.rectTransform.localScale = new Vector3(facing * far, far, 1);
            anchor.rectTransform.localRotation = turn;
        }

        /// <summary>The move is over: the ready drawing at home, or, for a fallen hero, nothing.</summary>
        public void ShowReady()
        {
            if (fallingDrawing != null)
            {
                Mover.Remove(fallingDrawing.gameObject);
                fallingDrawing = null;
                Moves.enabled = false;
            }
            else ShowStep(new FigureMoves.Step(FigureMoves.Ready, 0, 0), default);
        }

        /// <summary>The gold floor in place of the blue one while your hero acts.</summary>
        public GameObject ActingFloor { get; }
        /// <summary>The gold pointer in the icon row's first place, only while you choose for this hero; its place stays while a skill plays (17.17).</summary>
        public GameObject Pointer { get; }
        public void ShowPointer(bool on) => Pointer.SetActive(on && Acting);

        static Sprite pointerArrow;
        // The pointer, drawn once: a solid gold down-pointing triangle with a dark ink edge.
        static Sprite PointerSprite()
        {
            if (pointerArrow != null) return pointerArrow;
            const int w = 132, h = 99;
            const float ink = 9;
            var corners = new[] { new Vector2(w / 2f, h), new Vector2(w, 0), new Vector2(0, 0) };   // y down: tip, top right, top left
            return pointerArrow = BattleView.DrawnPicture("Pointer", w, h, (x, y) =>
            {
                var inside = float.MaxValue;   // px in from the nearest side
                for (var i = 0; i < 3; i++)
                {
                    var side = corners[(i + 1) % 3] - corners[i]; var q = new Vector2(x, y) - corners[i];
                    inside = Mathf.Min(inside, (side.y * q.x - side.x * q.y) / side.magnitude);
                }
                var colour = Color.Lerp(Ink, ChargeGold, Mathf.Clamp01(inside - ink));
                colour.a = Mathf.Clamp01(inside + 0.5f);
                return colour;
            });
        }

        // 17.15: the acting outline as a soft glow, not a stepped edge: the silhouette drawn in rings of copies, faint and
        // far to strong and near.
        GameObject SoftRim(string name, Color colour)
        {
            var root = BattleView.NewRect(name, Root);
            root.Inset(0);
            // B131: a thin gold line, about 3 px, brightest at the edge (B94's was 6).
            var steps = new[] { (SoftRimReach, 0.08f), (2f, 0.25f), (1f, 0.5f) };
            foreach (var (r, alpha) in steps)
                for (var k = 0; k < SoftRimCopies; k++)
                {
                    var angle = k * 2 * Mathf.PI / SoftRimCopies;
                    var image = BattleView.Panel("Copy", root, new Color(colour.r, colour.g, colour.b, alpha), art.Sprite);
                    image.material = art.Silhouette;
                    image.raycastTarget = false;
                    PlacePicture(image, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r);
                }
            return root.gameObject;
        }

        /// <summary>How many silhouette copies make each ring of the soft acting glow.</summary>
        public const int SoftRimCopies = 12;
        /// <summary>How far the acting glow reaches past the figure.</summary>
        public const float SoftRimReach = 3;

        /// <summary>This hero is acting now (the gold outline is on).</summary>
        public bool Acting { get; private set; }

        /// <summary>A tap on a hero you can't pick: the figure shakes a little and nothing else happens.</summary>
        public void Shake()
        {
            foreach (var part in Parts) MoverOf(part).Shake(ShakeSeconds, ShakePixels);
        }

        /// <summary>A red outline round the figure: where the enemy's skill is about to land (17.7). Off unless asked.</summary>
        public GameObject TargetRing { get; }

        public void ShowTargeted(bool targeted) => TargetRing.SetActive(targeted && !KnockedOut);

        // ---- your turn (P2a-09; 02 GDD 17.5) -------------------------------------------------------------------

        /// <summary>P2b-03 (17.4): the ring a hold on this hero's bar entry puts on the field. Off unless asked.</summary>
        public GameObject SpotRing { get; }
        public void ShowSpot(bool on) => SpotRing.SetActive(on && !KnockedOut);
        /// <summary>You may tap this hero for the armed skill.</summary>
        public GameObject Glow { get; }
        /// <summary>The armed skill will touch this hero.</summary>
        public GameObject AimOutline { get; }
        /// <summary>The navy edge behind <see cref="Glow"/> and <see cref="AimOutline"/>, on when either is (17.3.1).</summary>
        public GameObject AimEdge { get; }
        /// <summary>A back hero still covered (02 GDD 2): a navy badge with a shield, both sides, all fight long.</summary>
        public GameObject Shield { get; }
        /// <summary>The middle of the hit chip, from the feet, where nothing is in its way (BattleView.PlaceHitChips).</summary>
        public Vector2 HitChipPlace => new Vector2(0, BeltShare * Height);
        /// <summary>The amber "Hit N %" chip on the belt (17.5).</summary>
        public GameObject HitChip { get; }
        public Text HitText { get; }
        /// <summary>You can't tap this hero for the armed skill: the figure's colours are halfway to grey.</summary>
        public bool Dimmed { get; private set; }
        /// <summary>The armed skill will touch this hero (the aim outline is on).</summary>
        public bool Aimed { get; private set; }

        /// <summary>
        /// How this hero looks while you choose: <paramref name="glow"/> (you may tap them), <paramref name="dim"/> (you
        /// can't), <paramref name="aimed"/> (the skill will touch them) and the hit chance to show, or null for no chip.
        /// All off: nothing armed, or not your turn.
        /// </summary>
        public void ShowChoosing(bool glow, bool dim, bool aimed, double? hitChance)
        {
            var standing = !KnockedOut;
            Glow.SetActive(glow && standing);
            AimOutline.SetActive(aimed && standing);
            AimEdge.SetActive((glow || aimed) && standing);
            Aimed = aimed && standing;
            Dimmed = dim && standing;
            foreach (var (image, colour) in painted)
            {
                var grey = Color.Lerp(colour, BattleView.Grey, Dimmed ? 0.5f : 0);
                grey.a = colour.a;
                image.color = grey;
            }
            if (Drawing != null) Drawing.material = Dimmed ? art.Dimmed : art.Bending;
            HitChip.SetActive(hitChance.HasValue && standing);
            HitText.text = hitChance.HasValue ? HitWords(hitChance.Value) : "";
        }

        /// <summary>
        /// "Hit 85 %": the hit chance as a whole number, rounded down so a chip never reads 100 % (reading R27).
        /// </summary>
        public static string HitWords(double hitChance) => $"Hit {Mathf.FloorToInt((float)hitChance)} %";

        /// <summary>The cover shield, before the effects (B14 option B).</summary>
        public void ShowShield(bool covered)
        {
            var on = covered && !KnockedOut;
            if (on == Shield.activeSelf) return;
            Shield.SetActive(on);
            ShowEffects(shownEffects, shownTurns);
        }

        /// <summary>
        /// The hero fell: the figure slides off, the plate and the ring go, and the square shows nothing (OWNER 2026-12-03);
        /// nobody moves into it (02 GDD 2, 17.3.1, 17.6).
        /// </summary>
        public void ShowKnockedOut()
        {
            SlideOff();   // once: the screen calls this again after every action for a fallen hero, and the figure is off by then
            KnockedOut = true;
            Motion.enabled = false;
            Root.localScale = Vector3.one;
            Box.SetActive(false);
            Plate.SetActive(false);
            IconRow.gameObject.SetActive(false);
            Shadow.SetActive(false);
            if (stepped)
            {
                stepped = false;
                foreach (var part in Parts) MoverOf(part).MoveTo(Rest, StepSeconds);
            }
            Acting = false;
            Ring.SetActive(false);
            ActingFloor.SetActive(false);
            TargetRing.SetActive(false);
            SpotRing.SetActive(false);
            ShowChoosing(false, false, false, null);
            Shield.SetActive(false);
        }

        RectTransform falling;
        Vector2 fallenFrom, fallen;
        /// <summary>B109: how far the fallen figure has slid from its place; it keeps its last value once the figure is gone.</summary>
        public Vector2 Fallen => falling != null ? fallen = falling.anchoredPosition - fallenFrom : fallen;

        // The figure leaves the way a fallen hero should (17.6): a grey copy of it slides out toward its own edge and fades in
        // the knockout's own beat, while the real figure is switched off at once (so everything that asks "is it on?" keeps
        // its meaning).
        void SlideOff()
        {
            if (!Box.activeSelf) return;
            var copy = Object.Instantiate(Box, Root, false);
            copy.name = "Falling box";
            copy.transform.SetSiblingIndex(Box.transform.GetSiblingIndex());
            falling = (RectTransform)copy.transform;
            if (Moves != null)
            {
                // Drawn: they fall and lie there a moment instead (FigureMoves.Fall), in colour, and nothing slides.
                fallenFrom = Vector2.zero;
                fallingDrawing = copy.GetComponent<Image>();
                fallingDrawing.material = null;
                Moves.Play(FigureMoves.Fall);
                return;
            }
            foreach (var graphic in copy.GetComponentsInChildren<Graphic>(true))
            {
                var grey = Color.Lerp(graphic.color, BattleView.Grey, 0.75f);
                grey.a = graphic.color.a;
                graphic.color = grey;
            }
            var outward = new Vector2(Who.Side == Side.Player ? -FallPixels : FallPixels, 0);
            fallenFrom = falling.anchoredPosition;
            copy.AddComponent<Mover>().MoveTo(falling.anchoredPosition + outward, FallSeconds, vanish: true);
        }
    }
}
