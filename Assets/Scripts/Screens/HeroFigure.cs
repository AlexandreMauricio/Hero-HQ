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
        /// <summary>The plate: one size near and far (OWNER, grill Q2), 180 x 120 with its bottom on the head (OWNER 2026-11-20, 17.12: was 114 high and 6 px above the head; the top did not move).</summary>
        public const float PlateWidth = 180, PlateHeight = 120, PlateGap = 0;
        /// <summary>Plate rows, down from its top (OWNER, grill Q3; sizes OWNER 2026-11-20): Health 0–36, charge 37–44, name 46–80, icons 80–120.</summary>
        public const float HealthBottom = 36, ChargeTop = 37, ChargeBottom = 44, NameTop = 46, IconsTop = 80;
        /// <summary>The text floor on a plate, tag or chip (17.1, 17.12): every text on the plate is this size or more.</summary>
        public const int TextSize = 32;
        /// <summary>The effect icons (four slots of 40 px, 2 px apart, from the plate's outer end) and the hit chip (156 x 38).</summary>
        public const float IconSize = 40, IconGap = 2, HitChipWidth = 156, HitChipHeight = 38;
        /// <summary>Four slots; with more than four effects the fourth reads "+N" (17.3.1).</summary>
        public const int MaxIcons = 4;
        /// <summary>The shield sticker's size; where it and the hit chip sit, as a share of the height above the feet (17.3.1).</summary>
        public const float ShieldWidth = 40, ShieldHeight = 48, WaistShare = 0.48f, LegsShare = 0.22f;
        /// <summary>The ground ring: 0.55 x the height wide, 0.28 as tall as wide, a 3 px line (17.3.1).</summary>
        public const float RingShare = 0.55f, RingFlat = 0.28f, RingLine = 3;
        /// <summary>The glow, aim and acting outlines: 6 px round the figure (17.5, 17.3.1).</summary>
        public const float OutlineWidth = 6;
        const int MarkSize = 20, DigitSize = TextSize, MoreSize = TextSize;

        /// <summary>
        /// A picture's size (8.11 F5): 640 x 800 px, the body 700 of the 800 (head top y 60, soles y 760), so on screen the
        /// picture is H x 800/700 tall and H x 640/700 wide, its feet point on the square's feet.
        /// </summary>
        public const float PictureWidthShare = 640f / 700f, PictureHeightShare = 800f / 700f;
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
        }

        /// <summary>The four drawing layers of the field, back to front (17.3.1's order).</summary>
        public sealed class Layers
        {
            public RectTransform Rings, Bodies, Marks, Plates;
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
            /// <summary>Turns left, bold in the lower-right corner; empty for Stun and Momentum, which have no turn count.</summary>
            public Text Turns;
            public bool Bad;
            public bool IsMore => Kind == null;
        }

        readonly RectTransform iconRow;
        readonly List<Icon> icons = new List<Icon>();
        readonly List<(Image image, Color colour)> painted = new List<(Image, Color)>();   // the figure's pieces, for dimming
        readonly Image plateFrame;
        readonly ArtLook art;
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

            // ---- the ring on the ground, and the dashed ring a knockout leaves ----
            Ground = Part(who.Hero.Name, layers.Rings, feet);
            Shadow = GroundRing("Shadow", Ground, side, Height).gameObject;
            EmptySlot = DashedRing(Ground, side, who.Square, Height).gameObject;
            EmptySlot.SetActive(false);

            // ---- the figure: its box is the body (0.38 H by H), standing on the feet ----
            Root = Part(who.Hero.Name, layers.Bodies, feet);
            Root.pivot = new Vector2(0.5f, 0);
            Root.sizeDelta = new Vector2(BodyShare * Height, Height);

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
                Ring = Rim("Acting ring", BattleView.Gold, OutlineWidth);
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
                PlacePicture(picture.rectTransform);
                Drawing = picture;
                Box = picture.gameObject;
            }

            // ---- the shield on the waist and the hit chip on the legs ----
            Marks = Part(who.Hero.Name, layers.Marks, feet);
            var shield = BattleView.Panel("Shield", Marks, BattleView.ShieldColor, BattleView.ShieldShape);
            At(shield.rectTransform, new Vector2(0, WaistShare * Height), new Vector2(ShieldWidth, ShieldHeight), new Vector2(0.5f, 0.5f));
            Shield = shield.gameObject;
            Shield.SetActive(false);

            var chip = BattleView.Panel("Hit chip", Marks, BattleView.Amber, BattleView.Rounded);
            chip.type = Image.Type.Sliced;
            At(chip.rectTransform, new Vector2(0, LegsShare * Height), new Vector2(HitChipWidth, HitChipHeight), new Vector2(0.5f, 0.5f));
            HitText = BattleView.Label("Text", chip.rectTransform, "", 32, BattleView.Body, TextAnchor.MiddleCenter);
            HitText.fontStyle = FontStyle.Bold;
            HitChip = chip.gameObject;
            HitChip.SetActive(false);

            // ---- the plate over the head (180 x 120, its bottom on the head) ----
            PlateRoot = Part(who.Hero.Name, layers.Plates, feet);
            var plate = BattleView.NewRect("Plate", PlateRoot);
            At(plate, new Vector2(0, Height + PlateGap), new Vector2(PlateWidth, PlateHeight), new Vector2(0.5f, 0));
            Plate = plate.gameObject;

            // Health, charge and name sit on a framed dark box (rows 0–74); the frame turns gold when the ultimate is ready.
            plateFrame = BattleView.Panel("Frame", plate, side);
            plateFrame.rectTransform.Band(0, IconsTop, left: 0, right: 0);
            var inside = BattleView.Panel("Inside", plateFrame.rectTransform, BattleView.Body).rectTransform;
            inside.Inset(3);

            var health = BattleView.Panel("Health bar", plate, BattleView.Track).rectTransform;
            health.Band(3, HealthBottom, left: 3, right: 3);
            HealthFill = BattleView.Panel("Health", health, BattleView.HealthColor).rectTransform;
            BarrierFill = BattleView.Panel("Barrier", health, BattleView.LightBlue).rectTransform;
            HealthNumber = BattleView.Label("Number", health, "", TextSize, Color.white, TextAnchor.MiddleCenter);
            HealthNumber.fontStyle = FontStyle.Bold;
            HealthNumber.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2, -2);
            HealthRow = health;

            var charge = BattleView.Panel("Charge bar", plate, BattleView.Track).rectTransform;
            charge.Band(ChargeTop, ChargeBottom, left: 3, right: 3);
            ChargeFill = BattleView.Panel("Charge", charge, BattleView.Gold).rectTransform;

            // The name row: the class badge at the outer end (left on yours, right on the rival's), then the short name.
            var outer = mine ? 0f : 1f;
            var badge = BattleView.Panel("Class badge", plate, side, BattleView.Rounded);
            badge.rectTransform.anchorMin = badge.rectTransform.anchorMax = new Vector2(outer, 1);
            badge.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            badge.rectTransform.sizeDelta = new Vector2(28, 28);
            badge.rectTransform.anchoredPosition = new Vector2(mine ? 20 : -20, -(NameTop + IconsTop - 3) / 2);
            var classLetter = string.IsNullOrEmpty(who.Hero.Class) ? "?" : who.Hero.Class.Substring(0, 1).ToUpperInvariant();
            BattleView.Label("Letter", badge.rectTransform, classLetter, 20, Color.white, TextAnchor.MiddleCenter).fontStyle = FontStyle.Bold;
            ClassBadge = badge;

            Name = BattleView.Label("Name", plate, who.Hero.ShortName, TextSize, Color.white, mine ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight);
            Name.fontStyle = FontStyle.Bold;
            Name.rectTransform.Band(NameTop, IconsTop - 3, left: mine ? 40 : 8, right: mine ? 8 : 40);
            Name.resizeTextForBestFit = true;   // 32 px fixed (17.12): up to 9 characters fit; best fit is kept so the floor is the same number
            Name.resizeTextMinSize = TextSize;
            Name.resizeTextMaxSize = TextSize;

            // The ULT tag hangs off the inner end of the Health row (17.3.1), a gold word, never colour alone.
            var ult = BattleView.Panel("ULT", plate, BattleView.Gold, BattleView.Rounded);
            ult.type = Image.Type.Sliced;
            var ultRect = ult.rectTransform;
            ultRect.anchorMin = ultRect.anchorMax = new Vector2(mine ? 1 : 0, 1);
            ultRect.pivot = new Vector2(mine ? 0 : 1, 1);
            ultRect.sizeDelta = new Vector2(72, HealthBottom);   // "ULT" at 32 px bold is about 60 px across
            ultRect.anchoredPosition = new Vector2(mine ? 2 : -2, 0);
            BattleView.Label("Text", ultRect, "ULT", TextSize, BattleView.Body, TextAnchor.MiddleCenter).fontStyle = FontStyle.Bold;
            UltTag = ult.gameObject;

            // The leader's crown on the plate's top inner corner, half outside (17.3.1). Off unless told.
            var crown = BattleView.Panel("Crown", plate, BattleView.Gold, BattleView.Spiked);
            crown.rectTransform.anchorMin = crown.rectTransform.anchorMax = new Vector2(mine ? 1 : 0, 1);
            crown.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            crown.rectTransform.sizeDelta = new Vector2(28, 28);
            crown.rectTransform.anchoredPosition = Vector2.zero;
            Crown = crown.gameObject;
            Crown.SetActive(false);

            iconRow = BattleView.NewRect("Effect icons", plate);
            iconRow.Band(IconsTop, PlateHeight, left: 0, right: 0);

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

        // A picture's box (8.11 F5): H x 640/700 wide and H x 800/700 tall, its pivot read from the sprite (the feet point,
        // 0.4 / 0.05), put on the figure's feet. The rival's is flipped about that pivot, so its feet stay on the square.
        void PlacePicture(RectTransform rect)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0);   // the feet: the figure's box has its pivot there
            rect.pivot = art.Sprite.pivot / art.Sprite.rect.size;
            rect.sizeDelta = new Vector2(PictureWidthShare * Height, PictureHeightShare * Height);
            rect.anchoredPosition = Vector2.zero;
            rect.localScale = new Vector3(facing, 1, 1);
        }

        // A rim: the picture drawn again behind the figure as a flat colour, with uGUI's Outline effect moving four copies
        // `distance` px each way, so the colour shows round the figure's own shape (8.11 F7).
        GameObject Rim(string name, Color colour, float distance)
        {
            var image = BattleView.Panel(name, Root, colour, art.Sprite);
            image.material = art.Silhouette;
            PlacePicture(image.rectTransform);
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
            Initial.fontStyle = FontStyle.Bold;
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
            var line = BattleView.Panel(name, parent, colour, BattleView.Rounded);
            line.rectTransform.anchorMin = line.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            line.rectTransform.sizeDelta = size;
            line.rectTransform.anchoredPosition = Vector2.zero;
            var fill = BattleView.Panel("Fill", line.rectTransform, new Color(0.06f, 0.07f, 0.1f, 0.8f), BattleView.Rounded);
            fill.rectTransform.Inset(RingLine);
            return line.rectTransform;
        }

        /// <summary>
        /// An empty square (OWNER, grill Q6): the ring's ellipse drawn dashed, 3 px, in the side's colour at about 35 %, with
        /// the square's name (32 px, 17.12) in the middle. Its centre is the parent's origin (the square's feet point).
        /// </summary>
        public static RectTransform DashedRing(RectTransform parent, Color colour, string square, float height)
        {
            const int Dashes = 28;
            const float Strength = 0.35f;
            var faint = new Color(colour.r, colour.g, colour.b, Strength);
            var size = RingSize(height);
            var ring = BattleView.NewRect("Empty square " + square, parent);
            ring.anchorMin = ring.anchorMax = new Vector2(0.5f, 0.5f);
            ring.sizeDelta = size;
            ring.anchoredPosition = Vector2.zero;
            float a = size.x / 2 - RingLine / 2, b = size.y / 2 - RingLine / 2;
            for (int i = 0; i < Dashes; i++)
            {
                if (i % 2 == 1) continue;   // every other piece is a gap
                var t0 = i * 2 * Mathf.PI / Dashes;
                var t1 = (i + 1) * 2 * Mathf.PI / Dashes;
                var p0 = new Vector2(a * Mathf.Cos(t0), b * Mathf.Sin(t0));
                var p1 = new Vector2(a * Mathf.Cos(t1), b * Mathf.Sin(t1));
                var dash = BattleView.Panel("Dash", ring, faint).rectTransform;
                dash.anchorMin = dash.anchorMax = new Vector2(0.5f, 0.5f);
                dash.sizeDelta = new Vector2((p1 - p0).magnitude, RingLine);
                dash.anchoredPosition = (p0 + p1) / 2;
                dash.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(p1.y - p0.y, p1.x - p0.x) * Mathf.Rad2Deg);
            }
            var name = BattleView.Label("Name", ring, square, TextSize, faint, TextAnchor.MiddleCenter);
            name.fontStyle = FontStyle.Bold;
            return ring;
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
        /// <summary>The shield's and the hit chip's part (in the marks layer).</summary>
        public RectTransform Marks { get; }
        /// <summary>The plate's part (in the plates layer).</summary>
        public RectTransform PlateRoot { get; }
        /// <summary>The plate: Health, charge, name and icons. Hidden when the hero falls.</summary>
        public GameObject Plate { get; }
        /// <summary>The Health row of the plate (the bar with the number in it).</summary>
        public RectTransform HealthRow { get; }
        /// <summary>The solid ring under a standing hero.</summary>
        public GameObject Shadow { get; }
        /// <summary>The dashed ring with the square's name, which a knockout leaves (17.3.1, OWNER grill Q6); off while the hero stands.</summary>
        public GameObject EmptySlot { get; }
        /// <summary>The gold outline of the acting hero (17.3.1).</summary>
        public GameObject Ring { get; }
        /// <summary>The figure itself (the placeholder's pieces, or the picture). Hidden when the hero falls.</summary>
        public GameObject Box { get; }
        /// <summary>The picture's image; null for a placeholder.</summary>
        public Image Drawing { get; }
        public Text Initial { get; private set; }
        public Image ClassBadge { get; }
        public GameObject Crown { get; }
        public GameObject UltTag { get; }
        public Text Name { get; }
        public Text HealthNumber { get; }
        public RectTransform HealthFill { get; }
        public RectTransform BarrierFill { get; }
        public RectTransform ChargeFill { get; }
        /// <summary>The effect icons in the order the effects were put on, the "+N" slot last when there are more than four.</summary>
        public IReadOnlyList<Icon> Icons => icons;
        public bool KnockedOut { get; private set; }
        /// <summary>The plate's frame colour: the side's, or gold when the ultimate is ready.</summary>
        public Color PlateFrameColour => plateFrame.color;

        /// <summary>
        /// The Health bar: the number is the Health; a Barrier is a light-blue stretch right after the Health. When
        /// Health and Barrier together are more than max Health, the bar stands for both, so the stretch always shows.
        /// </summary>
        public void ShowHealth(int health, int maxHealth, int barrier)
        {
            HealthNumber.text = health.ToString();
            float whole = Mathf.Max(maxHealth, health + barrier);
            float end = whole > 0 ? health / whole : 0;
            HealthFill.Span(0, end);
            BarrierFill.gameObject.SetActive(barrier > 0);
            BarrierFill.Span(end, whole > 0 ? (health + barrier) / whole : 0);
        }

        /// <summary>The gold charge bar, 0–100; at 100 the ULT tag and a gold plate frame (both sides, 17.3.1).</summary>
        public void ShowCharge(double charge)
        {
            ChargeFill.Span(0, Mathf.Clamp01((float)(charge / 100)));
            var ready = charge >= 100;
            UltTag.SetActive(ready);
            plateFrame.color = ready ? BattleView.Gold : side;
        }

        /// <summary>The leader's crown on the plate (17.3.1).</summary>
        public void ShowCrown(bool leader) => Crown.SetActive(leader);

        /// <summary>
        /// The effect icons (02 GDD 17.3.1), in the order the effects were put on, from the plate's outer end: a rounded green
        /// frame for a buff, a spiked red one for a bad effect, a short mark inside and the turns left in the corner (none for
        /// Stun and Momentum, which have no turn count). Up to four slots; with five or more effects the fourth slot reads
        /// "+N", N being the effects not shown, so the icons plus N are all of them. The words are in the hero card (P2b-03).
        /// </summary>
        public void ShowEffects(IReadOnlyList<Effect> effects, int turnsStarted)
        {
            BattleView.Clear(iconRow);
            icons.Clear();
            var overflow = effects.Count > MaxIcons;
            var shown = overflow ? MaxIcons - 1 : effects.Count;
            var slots = shown + (overflow ? 1 : 0);

            for (int i = 0; i < slots; i++)
            {
                var fromOuter = i * (IconSize + IconGap);
                icons.Add(i < shown ? EffectIcon(effects[i], turnsStarted, fromOuter) : MoreIcon(effects.Count - shown, fromOuter));
            }
        }

        Icon EffectIcon(Effect effect, int turnsStarted, float fromOuter)
        {
            var look = EffectLook.For(effect.Kind);
            var rect = BattleView.NewRect(effect.Kind, iconRow);
            Place(rect, fromOuter);

            // Buff: a rounded green frame. Bad: a spiked red one. A shape as well as a colour, so it reads without colour.
            var frame = BattleView.Panel("Frame", rect, look.Bad ? BattleView.Red : BattleView.Green,
                                         look.Bad ? BattleView.Spiked : BattleView.Rounded);
            if (!look.Bad) frame.type = Image.Type.Sliced;
            var inside = BattleView.Panel("Inside", rect, BattleView.Body, BattleView.Rounded);
            inside.rectTransform.Inset(look.Bad ? 8 : 4);
            if (!look.Bad) inside.type = Image.Type.Sliced;

            var mark = BattleView.Label("Mark", rect, look.Mark, MarkSize, Color.white, TextAnchor.UpperLeft);
            mark.fontStyle = FontStyle.Bold;
            mark.rectTransform.offsetMin = new Vector2(7, 0);
            mark.rectTransform.offsetMax = new Vector2(0, -6);

            var turns = BattleView.Label("Turns", rect, "", DigitSize, Color.white, TextAnchor.LowerRight);
            turns.fontStyle = FontStyle.Bold;
            turns.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2, -2);
            if (effect.EndsAfterTurn != Effects.NoEnd) turns.text = (effect.EndsAfterTurn - turnsStarted).ToString();

            return new Icon { Kind = effect.Kind, Rect = rect, Frame = frame, Mark = mark, Turns = turns, Bad = look.Bad };
        }

        Icon MoreIcon(int more, float fromOuter)
        {
            var rect = BattleView.NewRect("More", iconRow);
            Place(rect, fromOuter);
            var frame = BattleView.Panel("Frame", rect, BattleView.Grey, BattleView.Rounded);
            frame.type = Image.Type.Sliced;
            var mark = BattleView.Label("Mark", rect, "+" + more, MoreSize, Color.white, TextAnchor.MiddleCenter);
            mark.fontStyle = FontStyle.Bold;
            return new Icon { Rect = rect, Frame = frame, Mark = mark };
        }

        // An icon IconSize square, against the row's top, fromOuter px in from the plate's outer end (left on yours).
        void Place(RectTransform rect, float fromOuter)
        {
            var outer = facing > 0 ? 0f : 1f;
            rect.anchorMin = rect.anchorMax = new Vector2(outer, 1);
            rect.pivot = new Vector2(outer, 1);
            rect.sizeDelta = new Vector2(IconSize, IconSize);
            rect.anchoredPosition = new Vector2(facing * fromOuter, 0);
        }

        // ---- the movements (P2b-04; 02 GDD 17.6) -----------------------------------------------------------------------------

        /// <summary>How far the acting hero steps toward the middle, and how long that takes; the shake's size and length; the knocked-out figure's slide (its own beat).</summary>
        public const float StepPixels = 30, StepSeconds = 0.15f, ShakePixels = 14, ShakeSeconds = 0.3f, FallPixels = 180, FallSeconds = 0.4f;

        /// <summary>Where the figure stands (its square's feet); a step goes out from here and comes back to it.</summary>
        public Vector2 Rest { get; }

        bool stepped;

        // Every part moves together (figure, ring, marks, plate), each by its own Mover on the same time, so they stay together.
        IEnumerable<RectTransform> Parts => new[] { Root, Ground, Marks, PlateRoot };

        static Mover MoverOf(RectTransform part) =>
            part.TryGetComponent<Mover>(out var mover) ? mover : part.gameObject.AddComponent<Mover>();

        /// <summary>The acting hero: a gold outline and a step 30 px toward the middle while it acts. Its plate keeps its place in the drawing order (17.3.1).</summary>
        public void ShowActing(bool acting)
        {
            var on = acting && !KnockedOut;
            Ring.SetActive(on);
            Acting = on;
            if (on == stepped) return;
            stepped = on;
            var forward = new Vector2(Who.Side == Side.Player ? StepPixels : -StepPixels, 0);   // yours stand left of the middle
            foreach (var part in Parts) MoverOf(part).MoveTo(on ? Rest + forward : Rest, StepSeconds);
        }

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
            if (Drawing != null) Drawing.material = Dimmed ? art.Dimmed : null;   // null: Unity's default UI material
            HitChip.SetActive(hitChance.HasValue && standing);
            HitText.text = hitChance.HasValue ? HitWords(hitChance.Value) : "";
        }

        /// <summary>
        /// "Hit 85 %": the hit chance as a whole number, rounded down so a chip never reads 100 % (reading R27).
        /// </summary>
        public static string HitWords(double hitChance) => $"Hit {Mathf.FloorToInt((float)hitChance)} %";

        public void ShowShield(bool covered) => Shield.SetActive(covered && !KnockedOut);

        /// <summary>
        /// The hero fell: the figure slides off, the plate and the ring go, and the square shows its dashed ring with its
        /// name; nobody moves into it (02 GDD 2, 17.3.1, 17.6).
        /// </summary>
        public void ShowKnockedOut()
        {
            SlideOff();   // once: the screen calls this again after every action for a fallen hero, and the figure is off by then
            KnockedOut = true;
            Box.SetActive(false);
            Plate.SetActive(false);
            Shadow.SetActive(false);
            EmptySlot.SetActive(true);
            if (stepped)
            {
                stepped = false;
                foreach (var part in Parts) MoverOf(part).MoveTo(Rest, StepSeconds);
            }
            Acting = false;
            Ring.SetActive(false);
            TargetRing.SetActive(false);
            SpotRing.SetActive(false);
            ShowChoosing(false, false, false, null);
            Shield.SetActive(false);
        }

        // The figure leaves the way a fallen hero should (17.6): a grey copy of it slides out toward its own edge and fades in
        // the knockout's own beat, while the real figure is switched off at once (so everything that asks "is it on?" keeps
        // its meaning).
        void SlideOff()
        {
            if (!Box.activeSelf) return;
            var copy = Object.Instantiate(Box, Root, false);
            copy.name = "Falling box";
            copy.transform.SetSiblingIndex(Box.transform.GetSiblingIndex());
            foreach (var graphic in copy.GetComponentsInChildren<Graphic>(true))
            {
                var grey = Color.Lerp(graphic.color, BattleView.Grey, 0.75f);
                grey.a = graphic.color.a;
                graphic.color = grey;
            }
            var outward = new Vector2(Who.Side == Side.Player ? -FallPixels : FallPixels, 0);
            var rect = (RectTransform)copy.transform;
            copy.AddComponent<Mover>().MoveTo(rect.anchoredPosition + outward, FallSeconds, vanish: true);
        }
    }
}
