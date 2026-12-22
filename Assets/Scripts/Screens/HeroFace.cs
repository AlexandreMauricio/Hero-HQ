using System.Collections.Generic;
using UnityEngine;

namespace HeroHQ.Screens
{
    /// <summary>
    /// A hero's face for the small pictures (hero-card fast lane, OWNER 2026-11-20; look pass D1c, 03 Architecture 11.1):
    /// the card's portrait, the turn-bar entries, the acting corner and team select's faces show a <b>crop of the hero's
    /// portrait</b> (<c>Assets/Art/Portraits/&lt;id&gt;.png</c>, 640 x 960 in the top-left corner of a 1024 x 1024 file). No portrait: the hero keeps their letters.
    /// Where a face is drawn, it sits inside a <c>RectMask2D</c> at its frame's inner edge, never past it (the inset rule).
    /// </summary>
    public static class HeroFace
    {
        /// <summary>The two shapes: <see cref="Square"/> for the bar, the corner and the roster ring, <see cref="Roster"/> for the roster cards and team select squares (B66), <see cref="Tall"/> for the card's portrait slot.</summary>
        public enum Shape { Square, Tall, Roster }

        /// <summary>A hero's two crop boxes, in pixels of the picture, counted from its top-left corner.</summary>
        public readonly struct CropBoxes
        {
            public CropBoxes(RectInt square, RectInt tall, RectInt roster)
            {
                Roster = roster;
                Square = square;
                Tall = tall;
            }

            public RectInt Square { get; }
            public RectInt Tall { get; }
            public RectInt Roster { get; }
            public RectInt Of(Shape shape) => shape == Shape.Square ? Square : shape == Shape.Tall ? Tall : Roster;
        }

        /// <summary>The size of every portrait, from its file's top-left corner (D1c); the boxes below were measured on it (tested).</summary>
        public const int PictureWidth = 640, PictureHeight = 960;

        /// <summary>
        /// The crop boxes, the same for all eight portraits: every portrait has its eyes at (320, 300) (the art source's
        /// <c>portrait_report.txt</c>). <b>Square</b> is the face box of <c>make_portrait.py</c> (120, 100)–(520, 500), the
        /// crop sheet's 160 and 120 squares. <b>Tall</b> is the card's portrait slot shape (234 x 414 inside its frame): the
        /// whole height, 542 wide, centred. <b>Roster</b> is the crop sheet's 144 x 176 card: the whole width, 782 tall.
        /// </summary>
        public static readonly CropBoxes Boxes = new CropBoxes(new RectInt(120, 100, 400, 400), new RectInt(49, 0, 542, 960), new RectInt(0, 0, 640, 782));

        static readonly Dictionary<(Sprite, Shape), Sprite> cache = new Dictionary<(Sprite, Shape), Sprite>();

        /// <summary>The cropped sprite of a portrait in <paramref name="shape"/>, or null with no picture. Cut once and kept.</summary>
        public static Sprite Crop(Sprite picture, Shape shape)
        {
            if (picture == null) return null;
            if (cache.TryGetValue((picture, shape), out var made) && made != null) return made;
            var box = Boxes.Of(shape);
            var texture = picture.texture;
            var origin = picture.rect.position;
            // Unity counts texture pixels from the bottom left; the boxes count from the top left.
            var rect = new Rect(origin.x + box.x, origin.y + picture.rect.height - box.y - box.height, box.width, box.height);
            made = Sprite.Create(texture, rect, new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect);
            made.name = $"{picture.name} face ({shape})";
            cache[(picture, shape)] = made;
            return made;
        }
    }
}
