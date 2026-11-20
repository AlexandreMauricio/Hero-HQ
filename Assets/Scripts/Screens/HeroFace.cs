using System.Collections.Generic;
using HeroHQ.Rules.Data;
using UnityEngine;

namespace HeroHQ.Screens
{
    /// <summary>
    /// A hero's face for the small pictures (hero-card fast lane, OWNER 2026-11-20, 02 GDD 17.1.1; 03 Architecture 8.10): where a
    /// hero has drawn art, the card's portrait, the turn-bar entries, the acting corner and team select's faces show a
    /// <b>crop of that picture</b> instead of the hero's two letters. Nothing new is drawn: the crop is cut from the hero's
    /// <b>cut-in drawing</b> (<c>Assets/Art/CutIns/kal.png</c>, heroes.json's <c>cutin.drawing</c>) with no copy of the file made.
    ///
    /// Why the cut-in drawing and not the board figure (<c>Assets/Art/Figures/kal.png</c>): it is the same character, but the
    /// figure is 640 px tall and Kal's head in it only 140 px across, which would be stretched about 1.7 times on the
    /// card's portrait; in the cut-in drawing (1776 x 1920) the head is about 300 px across, so every use here shrinks the
    /// picture and stays sharp.
    ///
    /// <b>The crop boxes are the numbers below and nowhere else.</b> A hero with no entry in <see cref="Boxes"/> keeps its
    /// letters, so a new hero's face is one more line here once the drawing exists.
    /// </summary>
    public static class HeroFace
    {
        /// <summary>The two shapes: <see cref="Square"/> for the bar, the corner and team select, <see cref="Tall"/> for the card's portrait slot.</summary>
        public enum Shape { Square, Tall }

        /// <summary>A hero's two crop boxes, in pixels of the picture, counted from its top-left corner.</summary>
        public readonly struct CropBoxes
        {
            public CropBoxes(RectInt square, RectInt tall)
            {
                Square = square;
                Tall = tall;
            }

            public RectInt Square { get; }
            public RectInt Tall { get; }
            public RectInt Of(Shape shape) => shape == Shape.Square ? Square : Tall;
        }

        /// <summary>The size of the picture the boxes below were measured on; a re-import at another size must be measured again (tested).</summary>
        public const int PictureWidth = 1776, PictureHeight = 1920;

        /// <summary>
        /// Cut-in drawing name (heroes.json <c>cutin.drawing</c>) to its crop boxes. Kal: hair top y 170, chin y 480, head x 735–1030.
        /// <b>Square</b> 340 x 340: the head with a little room. <b>Tall</b> 370 x 655, the portrait slot's shape
        /// (234 x 414 inside its frame): the head and the chest down to the collar and bag strap.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, CropBoxes> Boxes = new Dictionary<string, CropBoxes>
        {
            ["kal"] = new CropBoxes(new RectInt(715, 150, 340, 340), new RectInt(700, 130, 370, 655)),
        };

        /// <summary>The drawing's name for <paramref name="hero"/> if it has a face crop, else null (the letters stay).</summary>
        public static string DrawingOf(HeroDef hero)
        {
            var name = hero?.Cutin?.Drawing;
            return name != null && Boxes.ContainsKey(name) ? name : null;
        }

        static readonly Dictionary<(Sprite, Shape), Sprite> cache = new Dictionary<(Sprite, Shape), Sprite>();

        /// <summary>The cropped sprite of <paramref name="picture"/> (a cut-in drawing, as BattleScreen.Art finds it) for <paramref name="drawing"/>'s box, or null with no picture or no box. Cut once and kept.</summary>
        public static Sprite Crop(Sprite picture, string drawing, Shape shape)
        {
            if (picture == null || drawing == null || !Boxes.TryGetValue(drawing, out var boxes)) return null;
            if (cache.TryGetValue((picture, shape), out var made) && made != null) return made;
            var box = boxes.Of(shape);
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
