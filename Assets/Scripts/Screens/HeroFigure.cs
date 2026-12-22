using System.Collections.Generic;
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
        /// <summary>A figure is 330 x scale tall (17.3.1) and its body box 0.38 of that wide.</summary>
        public const float BaseHeight = 330, BodyShare = 0.38f;
        /// <summary>The compact plate (02 GDD 17.3.1, OWNER 2026-12-04 "B: compact bars"; D1e): no box, no words, one size near
        /// and far, 132 x 28 with its bottom (the charge line's) 20 px above the head (UI Kit B22, OWNER 2026-12-10).</summary>
        public const float PlateWidth = 132, PlateHeight = 28, PlateGap = 20;
        /// <summary>Plate rows, down from its top: Health bar 0–20, 2 px gap, charge line 22–28 (B22); a dark backing 3 px round both.</summary>
        public const float HealthTop = 0, HealthBottom = 20, ChargeTop = 22, ChargeBottom = 28, BackingPad = 3;
        /// <summary>The Health bar's ten cells, 2 px dark gaps (a cell is 10 % of max Health; B22), kept 2 px inside the
        /// trough's steel rim so the framed box ends show (B35).</summary>
        public const int Cells = 10;
        public const float CellGap = 2, CellInset = 2, CellWidth = (PlateWidth - 2 * CellInset - (Cells - 1) * CellGap) / Cells;
        /// <summary>The backing's corner radius (B22: 5 px; the code-made rounded sprite has 15 px corners).</summary>
        public const float BackingRadius = 5;
        /// <summary>The "+N" on the third icon: white bold, 24 px (OWNER 2026-12-04, Q1). The text floor elsewhere is 32 (17.1).</summary>
        public const int TextSize = 32, MoreSize = 24;
        /// <summary>The crown's gap to the bar (4 px), its size (24) and the hit chip.</summary>
        public const float IconGap = 4, CrownSize = 24, HitChipWidth = 156, HitChipHeight = 38;
        /// <summary>
        /// UI Kit B22 (OWNER 2026-12-10): 40 px coloured discs on a 44 px ink edge, a 32 px white symbol, the turns number at the
        /// slot's right; slots 56 px apart in a row above the bar (disc bottoms 8 px over it), its left edge at bar left + 70.
        /// </summary>
        public const float IconSize = 40, IconEdge = 44, SymbolSize = 32, IconPitch = 56, IconRowLeft = 70, IconRise = 8, TurnsRight = 51;
        /// <summary>Three slots; with four or more effects the third reads "+N" (17.3.1).</summary>
        public const int MaxIcons = 3;
        /// <summary>The shield sticker's size; where it and the hit chip sit, as a share of the height above the feet (17.3.1).</summary>
        public const float LegsShare = 0.22f;
        /// <summary>The ground ring: 0.55 x the height wide, 0.28 as tall as wide, a 3 px line (17.3.1).</summary>
        public const float RingShare = 0.55f, RingFlat = 0.28f, RingLine = 3;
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

        /// <summary>The four drawing layers of the field, back to front (17.3.1's order).</summary>
        public sealed class Layers
        {
            public RectTransform Rings, Bodies, Plates;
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

        readonly RectTransform iconRow;
        readonly List<Icon> icons = new List<Icon>();
        IReadOnlyList<Effect> shownEffects;
        int shownTurns;
        /// <summary>The steel tint of the cover shield's frame without the B22 discs (UI Kit B14: 150, 175, 225).</summary>
        public static readonly Color ShieldSteel = new Color32(150, 175, 225, 255);
        /// <summary>B22 disc tints: buff green, harmful red, cover slate; the ink edge under each disc.</summary>
        public static readonly Color DiscGreen = new Color32(0x34, 0xBE, 0x54, 0xFF), DiscRed = new Color32(0xE2, 0x30, 0x38, 0xFF),
                                     DiscSlate = new Color32(0x54, 0x66, 0x8E, 0xFF), DiscInk = new Color32(0x0A, 0x10, 0x22, 0xE6);
        RectTransform shieldRect;
        readonly List<(Image image, Color colour)> painted = new List<(Image, Color)>();   // the figure's pieces, for dimming
        readonly Image chargeLine;
        readonly Pulse readyGlow;
        readonly ArtLook art;
        readonly List<(Image image, Vector2 at)> pictures = new List<(Image, Vector2)>();   // the figure and its lights: every copy of the picture
        readonly Color side;
        readonly float facing;   // +1: faces right (yours); -1: faces left (the rival's)

        /// <summary>
        /// Draws the hero standing with their feet at <paramref name="feet"/> (a place in the layers, which all share the
        /// field's top middle as their origin) and <paramref name="scale"/> (the square's, 17.3.1).
        /// </summary>
        public HeroFigure(Fighter who, Layers layers, Vector2 feet, float scale, ArtLook art = null)
        {
            Who = who;
            this.art = art;
            Scale = scale;
            Height = BaseHeight * scale;
            var mine = who.Side == Side.Player;
            facing = mine ? 1 : -1;
            side = mine ? BattleView.Blue : BattleView.Red;
            Rest = feet;

            // ---- the ring on the ground (a knockout leaves nothing: OWNER 2026-12-03) ----
            Ground = Part(who.Hero.Name, layers.Rings, feet);
            Shadow = GroundRing("Shadow", Ground, side, Height).gameObject;
            // 17.15 fix 1: your acting hero's floor disc becomes a soft gold ring (under the hero, in the rings layer), pulsing.
            var floor = BattleView.Panel("Acting floor", Ground, Color.white, FloorGlowSprite());
            floor.rectTransform.anchorMin = floor.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            floor.rectTransform.sizeDelta = RingSize(Height) * FloorGlowGrow;
            floor.gameObject.AddComponent<Pulse>().Low = FloorPulseLow;
            ActingFloor = floor.gameObject;
            ActingFloor.SetActive(false);

            // ---- the figure: its box is the body (0.38 H by H), standing on the feet ----
            Root = Part(who.Hero.Name, layers.Bodies, feet);
            Root.pivot = new Vector2(0.5f, 0);
            Root.sizeDelta = new Vector2(BodyShare * Height, Height);
            // B41: each body its own nested canvas, so the bodies draw strictly in their order (acting last); in one canvas
            // Unity's UI batching drew a nearer body over the acting one even with the acting body last.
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

            // ---- the hit chip on the legs (the cover shield is effect slot 0 on the plate, B14) ----
            Marks = Part(who.Hero.Name, layers.Plates, feet);   // 17.14.1: the chip draws with its plate, far to near, so a nearer body never hides it
            var chip = BattleView.Panel("Hit chip", Marks, BattleView.Amber, BattleView.Rounded);
            chip.type = Image.Type.Sliced;
            BattleView.SetKit(chip, "chip_gold_graphite");   // D1e: the kit's gold chip over the aimed enemy (B4 C2: its glass graphite)
            At(chip.rectTransform, new Vector2(0, LegsShare * Height), new Vector2(HitChipWidth, HitChipHeight), new Vector2(0.5f, 0.5f));
            // B8: the kit chip has a navy face, so its words are white (the v2 still); the no-kit amber chip keeps navy words.
            var kitChip = BattleView.Ui("chip_gold_graphite") != null;
            HitText = BattleView.Label("Text", chip.rectTransform, "", 32, kitChip ? Color.white : BattleView.Body, TextAnchor.MiddleCenter);
            HitChip = chip.gameObject;
            HitChip.SetActive(false);

            // ---- the compact plate over the head (132 x 58, its bottom 34 px above the head; D1e, 17.3.1) ----
            PlateRoot = Part(who.Hero.Name, layers.Plates, feet);
            var plate = BattleView.NewRect("Plate", PlateRoot);
            At(plate, new Vector2(0, Height + PlateGap), new Vector2(PlateWidth, PlateHeight), new Vector2(0.5f, 0));
            Plate = plate.gameObject;
            // 17.15 fix 1: the gold down-arrow over your choosing hero's plate (and its effect icons).
            var pointer = BattleView.Panel("Pointer", PlateRoot, Color.white, PointerSprite());
            At(pointer.rectTransform, new Vector2(0, Height + PlateGap + PlateHeight + PointerRise), PointerSize, new Vector2(0.5f, 0));
            Pointer = pointer.gameObject;
            Pointer.SetActive(false);

            // B108: a ready Ultimate's glow lies behind the plate, round its charge line, so only a soft edge shows outside it.
            var glow = BattleView.Panel("Ready glow", plate, BattleView.Gold, SoftBox());
            glow.type = Image.Type.Sliced;
            glow.rectTransform.Band(ChargeTop - ReadyGlowReach, ChargeBottom + ReadyGlowReach, left: -ReadyGlowReach, right: -ReadyGlowReach);
            readyGlow = glow.gameObject.AddComponent<Pulse>();
            glow.gameObject.SetActive(false);
            var backing = BattleView.Panel("Backing", plate, new Color32(0x04, 0x08, 0x14, 214), BattleView.Rounded);
            backing.type = Image.Type.Sliced;
            backing.pixelsPerUnitMultiplier = 15f / BackingRadius;   // B35: a framed box with 5 px corners, not a pill
            backing.rectTransform.Inset(-BackingPad);
            // The Health bar: the trough (lost Health shows dark), then ten cells in the side colour. The cells sit in a box
            // that spans 0 → Health and clips them, so the last cell drains part-way (exact, not stepped).
            var health = BattleView.Kit("Health bar", plate, "bar_trough", 0, BattleView.Track).rectTransform;
            health.Band(HealthTop, HealthBottom, left: 0, right: 0);
            var cellArea = BattleView.NewRect("Cells", health);   // B35: inside the rim
            cellArea.Inset(0); cellArea.offsetMin = new Vector2(CellInset, 0); cellArea.offsetMax = new Vector2(-CellInset, 0);
            HealthFill = BattleView.NewRect("Health", cellArea);
            HealthFill.gameObject.AddComponent<RectMask2D>();
            Tubes(HealthFill, side);
            // B38: the Barrier in the same cells, light blue: a clip box from Health's end, its cells laid out on the whole
            // row (shifted back by ShowHealth), so they line up with the Health cells.
            BarrierFill = BattleView.NewRect("Barrier", cellArea);
            BarrierFill.gameObject.AddComponent<RectMask2D>();
            barrierCells = BattleView.NewRect("Barrier cells", BarrierFill);
            barrierCells.anchorMin = Vector2.zero; barrierCells.anchorMax = new Vector2(0, 1); barrierCells.pivot = new Vector2(0, 0.5f);
            barrierCells.sizeDelta = new Vector2(PlateWidth - 2 * CellInset, 0);
            Tubes(barrierCells, BattleView.LightBlue);
            HealthRow = health;

            // The charge line under it: light blue, solid gold with a pulsing glow at 100 (no ULT word, OWNER 2026-12-04).
            var charge = BattleView.Kit("Charge line", plate, "bar_trough", 0, BattleView.Track).rectTransform;   // B35: framed like Health
            charge.Band(ChargeTop, ChargeBottom, left: 0, right: 0);
            chargeLine = BattleView.Panel("Charge", charge, ChargeCyan, BattleView.Ui("bar_fill"));   // B35: the kit's fill, tinted
            ChargeFill = chargeLine.rectTransform;

            // The leader's crown: 24 px gold, above the Health bar's inner end (right on yours, left on the rival's), in the
            // icon row's free inner corner, so it never covers an icon. Off unless told.
            var crown = BattleView.Panel("Crown", plate, BattleView.Gold, BattleView.Ui("crown") ?? BattleView.Spiked);
            if (BattleView.Ui("crown") != null) crown.color = Color.white;
            // Before the bar's outer end, 4 px gap (B7 option A), its top 2 px above the bar (B22).
            crown.rectTransform.anchorMin = crown.rectTransform.anchorMax = new Vector2(mine ? 0 : 1, 1);
            crown.rectTransform.pivot = new Vector2(mine ? 1 : 0, 1);
            crown.rectTransform.sizeDelta = new Vector2(CrownSize, CrownSize);
            crown.rectTransform.anchoredPosition = new Vector2(mine ? -IconGap : IconGap, 2);   // B22: its top 2 px above the bar
            Crown = crown.gameObject;
            Crown.SetActive(false);

            // B22 (OWNER 2026-12-10, replaces B7): the icons sit above the bar, from just right of its middle, both sides alike.
            iconRow = IconRow("Effect icons", plate);

            // B14 option B (OWNER 2026-12-08, UI Kit "Cover shield"): a covered hero's shield is effect slot 0, in the round
            // disc tinted slate (B22; cover is not a buff), the white shield inside. Its own row so ShowEffects keeps it.
            shieldRect = BattleView.NewRect("Shield", IconRow("Cover shield row", plate));
            Place(shieldRect, 0);
            var disc = BattleView.Ui("fx_disc_buff");
            if (disc != null) Disc(shieldRect, disc, DiscSlate, BattleView.Ui("shield_w"));
            else
            {
                var shieldFrame = BattleView.Panel("Frame", shieldRect, BattleView.ShieldColor, BattleView.Rounded);
                shieldFrame.type = Image.Type.Sliced;
                var shieldPicture = BattleView.Panel("Picture", shieldRect, Color.white, BattleView.ShieldShape);
                shieldPicture.preserveAspect = true;
                shieldPicture.rectTransform.Inset(5);
            }
            Shield = shieldRect.gameObject;
            Shield.SetActive(false);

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

        // ---- rings on the ground ---------------------------------------------------------------------------------------

        /// <summary>The ground ring's size for a figure of height <paramref name="height"/>: 0.55 H wide, 0.28 as tall as wide.</summary>
        public static Vector2 RingSize(float height) => new Vector2(RingShare * height, RingShare * height * RingFlat);

        // Under a standing hero: a dark ellipse with a 3 px line in the side's colour (an outer ellipse, a dark one inside).
        static RectTransform GroundRing(string name, RectTransform parent, Color colour, float height)
        {
            var size = RingSize(height);
            var line = BattleView.Panel(name, parent, colour, BattleView.FloorDisc);
            line.rectTransform.anchorMin = line.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            line.rectTransform.sizeDelta = size;
            line.rectTransform.anchoredPosition = Vector2.zero;
            var fill = BattleView.Panel("Fill", line.rectTransform, new Color(0.06f, 0.07f, 0.1f, 0.8f), BattleView.FloorDisc);
            fill.rectTransform.Inset(RingLine);
            return line.rectTransform;
        }

        // ---- what it shows -----------------------------------------------------------------------------------------------

        public Fighter Who { get; }
        /// <summary>The square's scale, and the figure's height on screen (330 x scale).</summary>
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
        /// <summary>The plate: Health, charge, name and icons. Hidden when the hero falls.</summary>
        public GameObject Plate { get; }
        /// <summary>The Health bar of the plate (the trough with the ten cells).</summary>
        public RectTransform HealthRow { get; }
        /// <summary>The solid ring under a standing hero.</summary>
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
        public RectTransform HealthFill { get; }
        public RectTransform BarrierFill { get; }
        public RectTransform ChargeFill { get; }
        /// <summary>The effect icons in the order the effects were put on, the "+N" slot last when there are more than four.</summary>
        public IReadOnlyList<Icon> Icons => icons;
        public bool KnockedOut { get; private set; }
        /// <summary>The charge line's colour: light blue, or gold when the ultimate is ready.</summary>
        public Color ChargeColour => chargeLine.color;
        // B22: ten cells, each a small tube: the colour, a top light (28 % of the height) and a bottom shade (22 %).
        static void Tubes(RectTransform row, Color colour)
        {
            var tubeLight = Color.Lerp(colour, Color.white, 0.55f); tubeLight.a = 0.8f;
            var tubeShade = colour * 0.55f; tubeShade.a = 1;
            for (int i = 0; i < Cells; i++)
            {
                var r = BattleView.Panel("Cell " + (i + 1), row, colour).rectTransform;
                r.anchorMin = new Vector2(0, 0);
                r.anchorMax = new Vector2(0, 1);
                r.pivot = new Vector2(0, 0.5f);
                r.sizeDelta = new Vector2(CellWidth, -2);
                r.anchoredPosition = new Vector2(i * (CellWidth + CellGap), 0);
                var top = BattleView.Panel("Light", r, tubeLight).rectTransform;
                top.anchorMin = new Vector2(0, 0.72f); top.anchorMax = Vector2.one; top.offsetMin = top.offsetMax = Vector2.zero;
                var bottom = BattleView.Panel("Shade", r, tubeShade).rectTransform;
                bottom.anchorMin = Vector2.zero; bottom.anchorMax = new Vector2(1, 0.22f); bottom.offsetMin = bottom.offsetMax = Vector2.zero;
            }
        }

        readonly RectTransform barrierCells;

        /// <summary>The gold glow round the charge line, pulsing while the ultimate is ready.</summary>
        public GameObject ReadyGlow => readyGlow.gameObject;
        /// <summary>The charge line's light blue (17.3.1; B22 still's #6EBEFF, B35).</summary>
        public static readonly Color ChargeCyan = new Color32(0x6E, 0xBE, 0xFF, 0xFF);   // B35: the B22 still's light blue

        /// <summary>
        /// The Health bar: the number is the Health; a Barrier is a light-blue stretch right after the Health. When
        /// Health and Barrier together are more than max Health, the bar stands for both, so the stretch always shows.
        /// </summary>
        public void ShowHealth(int health, int maxHealth, int barrier)
        {
            ShownHealth = health;
            float whole = Mathf.Max(maxHealth, health + barrier);
            float end = whole > 0 ? health / whole : 0;
            HealthFill.Span(0, end);
            BarrierFill.gameObject.SetActive(barrier > 0);
            BarrierFill.Span(end, whole > 0 ? (health + barrier) / whole : 0);
            barrierCells.anchoredPosition = new Vector2(-end * (PlateWidth - 2 * CellInset), 0);   // cells stay on the row's grid
        }

        /// <summary>The charge line, 0–100; at 100 solid gold with a pulsing gold glow (both sides, 17.3.1).</summary>
        public void ShowCharge(double charge)
        {
            ChargeFill.Span(0, Mathf.Clamp01((float)(charge / 100)));
            var ready = charge >= 100;
            // B108: full, it is a flat gold line with round ends; the kit's shaded tube turns olive under gold at 6 px.
            chargeLine.sprite = ready ? BattleView.Rounded : BattleView.Ui("bar_fill");
            chargeLine.type = chargeLine.sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            chargeLine.pixelsPerUnitMultiplier = ready ? 15f / ((ChargeBottom - ChargeTop) / 2) : 1;
            chargeLine.color = ready ? BattleView.Gold : ChargeCyan;
            ReadyGlow.SetActive(ready);
        }

        /// <summary>The leader's crown on the plate (17.3.1).</summary>
        public void ShowCrown(bool leader) => Crown.SetActive(leader);

        /// <summary>
        /// The effect icons (02 GDD 17.3.1; UI Kit B22, OWNER 2026-12-10), in the order the effects were put on, above the bar:
        /// a green round disc for a buff, a red spiked one for a bad effect (a shape, not only a colour), the white symbol
        /// inside and the turns left at the slot's right (none for an effect with no end). Slot 0 is at the outer end. Up to
        /// three slots; with four or more effects the third reads "+N" (24 px, OWNER 2026-12-04), N being the effects not shown.
        /// </summary>
        public void ShowEffects(IReadOnlyList<Effect> effects, int turnsStarted)
        {
            shownEffects = effects;
            shownTurns = turnsStarted;
            BattleView.Clear(iconRow);
            icons.Clear();
            // B14: the cover shield takes slot 0; the row still shows three at most (shield + two effects).
            var first = Shield.activeSelf ? 1 : 0;
            var room = MaxIcons - first;
            var overflow = effects.Count > room;
            var shown = overflow ? room - 1 : effects.Count;
            var slots = shown + (overflow ? 1 : 0);
            var count = slots + first;
            if (first == 1) Place(shieldRect, Position(0, count));

            for (int i = 0; i < slots; i++)
            {
                var at = Position(i + first, count);
                icons.Add(i < shown ? EffectIcon(effects[i], turnsStarted, at) : MoreIcon(effects.Count - shown, at));
            }
        }

        // Slot k of n, in pitches from the row's left: yours count from the left (outer end), the rival's from the right.
        int Position(int k, int n) => facing > 0 ? k : n - 1 - k;

        Icon EffectIcon(Effect effect, int turnsStarted, int at)
        {
            var look = EffectLook.For(effect.Kind);
            var rect = BattleView.NewRect(effect.Kind, iconRow);
            Place(rect, at);

            // The kit's disc when loaded; without it (tests), the code-drawn rounded / spiked shapes in green / red and a mark.
            var disc = BattleView.Ui(look.Bad ? "fx_disc_bad" : "fx_disc_buff");
            Image frame;
            Text mark = null;
            if (disc != null)
                frame = Disc(rect, disc, look.Bad ? DiscRed : DiscGreen, BattleView.Ui("fx_" + effect.Kind + "_w"));
            else
            {
                frame = BattleView.Panel("Frame", rect, look.Bad ? BattleView.Red : BattleView.Green, look.Bad ? BattleView.Spiked : BattleView.Rounded);
                if (!look.Bad) frame.type = Image.Type.Sliced;
                var inside = BattleView.Panel("Inside", rect, BattleView.Body, BattleView.Rounded);
                inside.rectTransform.Inset(look.Bad ? 7 : 3);
                if (!look.Bad) inside.type = Image.Type.Sliced;
                mark = BattleView.Label("Mark", rect, look.Mark, MarkSize, Color.white, TextAnchor.MiddleCenter);
            }

            // The turns left, 32 px white with a 3 px ink edge, its right at the slot's x + 51, its foot on the disc's bottom.
            var turns = HeroCard.EffectChip(effect, turnsStarted).Count;
            Text number = null;
            if (turns.Length > 0)
            {
                number = BattleView.Label("Turns", rect, turns, TextSize, Color.white, TextAnchor.LowerRight);
                number.horizontalOverflow = HorizontalWrapMode.Overflow;
                number.verticalOverflow = VerticalWrapMode.Overflow;
                var r = number.rectTransform;
                r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 0);
                r.sizeDelta = new Vector2(TurnsRight, TextSize);
                r.anchoredPosition = new Vector2(0, -TurnsDrop);
                BattleView.InkEdge(number, 3);
            }
            return new Icon { Kind = effect.Kind, Rect = rect, Frame = frame, Mark = mark, Turns = number, Bad = look.Bad };
        }

        /// <summary>How far the turns label's box sits below the disc, so the digits' foot lands about 1 px under it (Barlow's descent).</summary>
        public const float TurnsDrop = 6;

        // A B22 disc: the ink edge (the disc drawn 44 px, ink), the disc tinted, the white symbol 32 px in the middle.
        static Image Disc(RectTransform rect, Sprite disc, Color tint, Sprite symbol)
        {
            var edge = BattleView.Panel("Edge", rect, DiscInk, disc);
            edge.rectTransform.Inset(-(IconEdge - IconSize) / 2);
            var frame = BattleView.Panel("Frame", rect, tint, disc);
            if (symbol != null)
            {
                var picture = BattleView.Panel("Picture", rect, Color.white, symbol);
                picture.preserveAspect = true;
                picture.rectTransform.Inset((IconSize - SymbolSize) / 2);
            }
            return frame;
        }

        Icon MoreIcon(int more, int at)
        {
            var rect = BattleView.NewRect("More", iconRow);
            Place(rect, at);
            var frame = BattleView.Panel("Frame", rect, BattleView.Body, BattleView.Rounded);   // a dark chip
            frame.type = Image.Type.Sliced;
            var mark = BattleView.Label("Mark", rect, "+" + more, MoreSize, Color.white, TextAnchor.MiddleCenter);
            mark.horizontalOverflow = HorizontalWrapMode.Overflow;
            return new Icon { Rect = rect, Frame = frame, Mark = mark };
        }

        // The row: a point above the plate's top-left, 70 px in and 8 px up (B22); slots go right from it.
        static RectTransform IconRow(string name, RectTransform plate)
        {
            var row = BattleView.NewRect(name, plate);
            row.anchorMin = row.anchorMax = new Vector2(0, 1);
            row.pivot = Vector2.zero;
            row.sizeDelta = Vector2.zero;
            row.anchoredPosition = new Vector2(IconRowLeft, IconRise);
            return row;
        }

        // An icon IconSize square, its bottom-left on the row, at pitches along.
        static void Place(RectTransform rect, int at)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.sizeDelta = new Vector2(IconSize, IconSize);
            rect.anchoredPosition = new Vector2(at * IconPitch, 0);
        }

        // ---- the movements (P2b-04; 02 GDD 17.6) -----------------------------------------------------------------------------

        /// <summary>How far the acting rival steps toward the middle, and yours toward you (down; 17.16), and how long that takes; the shake's size and length; the knocked-out figure's slide (its own beat).</summary>
        public const float StepPixels = 30, StepDown = 40, StepSeconds = 0.15f, ShakePixels = 14, ShakeSeconds = 0.3f, FallPixels = 180, FallSeconds = 0.4f;

        /// <summary>Where the figure stands (its square's feet); a step goes out from here and comes back to it.</summary>
        public Vector2 Rest { get; }

        bool stepped;

        Vector2 Step => Who.Side == Side.Player ? new Vector2(0, -StepDown) : new Vector2(-StepPixels, 0);
        /// <summary>Where the figure stands once any step has settled: its square, or one step from it while it acts.</summary>
        public Vector2 Stands => stepped ? Rest + Step : Rest;

        // Every part moves together (figure, ring, marks, plate), each by its own Mover on the same time, so they stay together.
        IEnumerable<RectTransform> Parts => new[] { Root, Ground, Marks, PlateRoot };

        static Mover MoverOf(RectTransform part) =>
            part.TryGetComponent<Mover>(out var mover) ? mover : part.gameObject.AddComponent<Mover>();

        /// <summary>The acting hero: a gold outline and a step while it acts. Yours steps 40 px down, toward you, and its plate and
        /// pointer stay, so no Health bar covers its face (17.16); the rival steps 30 px toward the middle, plate too. The plate keeps
        /// its place in the drawing order (17.3.1).</summary>
        public void ShowActing(bool acting)
        {
            var on = acting && !KnockedOut;
            Ring.SetActive(on);
            // The gold floor ring on your heroes' turns only; enemies keep the outline alone (17.15, 17.7).
            var gold = on && Who.Side == Side.Player;
            ActingFloor.SetActive(gold);
            Shadow.SetActive(!gold && !KnockedOut);
            if (!on) ShowPointer(false);
            Acting = on;
            if (on == stepped) return;
            stepped = on;
            foreach (var part in Parts)
                if (Who.Side != Side.Player || part != PlateRoot) MoverOf(part).MoveTo(Stands, StepSeconds);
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

        /// <summary>Where the drawing's feet are while it is away from its square, as a height on the field; null at home. Beside the target it is the target's own.</summary>
        public float? AwayAt { get; private set; }
        /// <summary>The drawing left its square, moved on or came home: the figures' drawing order changes (B125).</summary>
        public System.Action Travelled;

        // The faint copy behind the drawing, the chain and the flying anchor, off until a step asks for them. They lie under the
        // drawing: a chain comes out from behind the fist.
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
                foreach (var image in new[] { chain, anchor }) image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0.5f, 0);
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
            var share = Mathf.Clamp(Side(from) / (Side(from) - Side(target.Rest)) * 0.9f, 0.15f, 0.85f);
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
            var at = new Vector2(facing * step.X * Scale, 0);
            if (step.Way == 0) return (at, 1);
            var beside = target.Stands - new Vector2(facing * StrikeReach * target.Height, 0) - Stands;
            return (at + beside * step.Way, Mathf.Lerp(1, target.Scale / Scale, step.Way));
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
            anchor.rectTransform.anchoredPosition = ring;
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

        /// <summary>17.15: the soft gold floor ring in place of the blue disc while your hero acts.</summary>
        public GameObject ActingFloor { get; }
        /// <summary>17.15: the gold down-arrow over the plate, only while you choose for this hero.</summary>
        public GameObject Pointer { get; }
        public void ShowPointer(bool on) => Pointer.SetActive(on && Acting);

        /// <summary>17.15: the floor ring's edge against the disc (B96: 1.4, measured on the passed still), the glow's whole size (the bloom outside the edge); its pulse's low;
        /// the pointer's size and its gap over the plate (room for the effect icons).</summary>
        public const float FloorRingGrow = 1.4f, FloorGlowGrow = 1.75f, FloorPulseLow = 0.85f, PointerRise = 62;
        public static readonly Vector2 PointerSize = new Vector2(60, 38);

        /// <summary>B108: how far the ready glow reaches past the charge line.</summary>
        public const float ReadyGlowReach = 12;

        static Sprite softBox;
        // B108: a soft-edged box, drawn once: full in the middle, fading to nothing at the edge; sliced, so any length keeps the fade.
        static Sprite SoftBox()
        {
            if (softBox != null) return softBox;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Soft box (made by code)", hideFlags = HideFlags.DontSave };
            var px = new Color32[n * n];
            for (var y = 0; y < n; y++)
                for (var x = 0; x < n; x++)
                {
                    var d = new Vector2(x + 0.5f - n / 2f, y + 0.5f - n / 2f).magnitude / (n / 2f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(1.2f * (1 - d))));
                }
            tex.SetPixels32(px);
            tex.Apply();
            // Its corners drawn 15 px: half the glow's 30 px height.
            softBox = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100 * (n / 2f - 1) / (ReadyGlowReach + (ChargeBottom - ChargeTop) / 2),
                                    0, SpriteMeshType.FullRect, Vector4.one * (n / 2f - 1));
            softBox.hideFlags = HideFlags.DontSave;
            return softBox;
        }

        static Sprite floorGlow, pointerArrow;
        static readonly Color32 GlowGold = new Color32(0xF5, 0xA8, 0x14, 0xFF), GlowCore = new Color32(0xFF, 0xF2, 0xB8, 0xFF),
                                FloorFill = new Color32(0xDC, 0xAC, 0x30, 0xFF), FloorBloom = new Color32(0xFF, 0xCC, 0x3C, 0xFF);   // B96: the still's yellow gold

        // The floor glow, drawn once: a yellow-gold pool, a warm-gold edge with a thin pale core at 0.8 of the radius, and a
        // yellow bloom fading outside it. No hard line anywhere (17.15's look, made exact).
        static Sprite FloorGlowSprite()
        {
            if (floorGlow != null) return floorGlow;
            const int n = 256;
            const float edge = FloorRingGrow / FloorGlowGrow, band = 0.09f;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Acting floor" };
            var px = new Color32[n * n];
            for (var y = 0; y < n; y++)
                for (var x = 0; x < n; x++)
                {
                    var dx = (x + 0.5f) / n * 2 - 1; var dy = (y + 0.5f) / n * 2 - 1;
                    var d = Mathf.Sqrt(dx * dx + dy * dy);
                    var rim = Mathf.Exp(-Mathf.Pow((d - edge) / band, 2));                  // the bright edge
                    var ground = d < edge ? 0.97f : Mathf.Pow(Mathf.Clamp01((1 - d) / (1 - edge)), 1.6f);   // the pool; the bloom
                    var a = Mathf.Max(ground, rim);
                    var c = Color32.Lerp(d < edge ? FloorFill : FloorBloom, GlowGold, rim);
                    c = Color32.Lerp(c, GlowCore, Mathf.Exp(-Mathf.Pow((d - edge) / (band * 0.3f), 2)));
                    c.a = (byte)(255 * a);
                    px[y * n + x] = c;
                }
            tex.SetPixels32(px);
            tex.Apply();
            return floorGlow = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }

        // The pointer, drawn once: a gold down-pointing triangle with a lighter top and a dark ink edge, smooth edges.
        static Sprite PointerSprite()
        {
            if (pointerArrow != null) return pointerArrow;
            const int w = 120, h = 76; const float ink = 5;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Pointer" };
            var px = new Color32[w * h];
            // Each pixel's distance inside the triangle (corners anticlockwise: tip, top right, top left): the nearest edge.
            var corners = new[] { new Vector2(w / 2f, 0), new Vector2(w, h), new Vector2(0, h) };
            for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    var inside = float.MaxValue;
                    for (var i = 0; i < 3; i++)
                    {
                        var e = corners[(i + 1) % 3] - corners[i]; var q = p - corners[i];
                        inside = Mathf.Min(inside, (e.x * q.y - e.y * q.x) / e.magnitude);
                    }
                    Color c = inside < ink ? new Color(0.06f, 0.06f, 0.1f) : Color.Lerp(GlowGold, GlowCore, Mathf.Clamp01(p.y / h - 0.35f));
                    c.a = Mathf.Clamp01(inside + 0.5f);
                    px[y * w + x] = c;
                }
            tex.SetPixels32(px);
            tex.Apply();
            return pointerArrow = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
        }

        // 17.15: the acting outline as a soft glow, not a stepped edge: the silhouette drawn in rings of copies, faint and
        // far to strong and near, so the colour fades out about 3 px past a 6 px line.
        GameObject SoftRim(string name, Color colour)
        {
            var root = BattleView.NewRect(name, Root);
            root.Inset(0);
            // B94: a thin rim light (about 5 px, brightest at the edge), not the old 12 px flat band.
            var steps = new[] { (6f, 0.04f), (4.5f, 0.08f), (3f, 0.16f), (2f, 0.3f), (1f, 0.5f) };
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
        /// <summary>A back hero still covered (02 GDD 2): a 40 px shield on the waist, both sides, all fight long.</summary>
        public GameObject Shield { get; }
        /// <summary>The amber "Hit N %" chip on the legs (17.5).</summary>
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

        /// <summary>The cover shield as effect slot 0 (B14 option B); the effects move one slot along while it shows.</summary>
        public void ShowShield(bool covered)
        {
            var on = covered && !KnockedOut;
            if (on == Shield.activeSelf) return;
            Shield.SetActive(on);
            if (shownEffects != null) ShowEffects(shownEffects, shownTurns);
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
            Shadow.SetActive(false);
            if (stepped)
            {
                stepped = false;
                foreach (var part in Parts) MoverOf(part).MoveTo(Rest, StepSeconds);
            }
            Acting = false;
            Ring.SetActive(false);
            ActingFloor.SetActive(false);
            Pointer.SetActive(false);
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
