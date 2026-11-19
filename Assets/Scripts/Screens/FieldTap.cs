using System;
using System.Collections.Generic;
using UnityEngine;

namespace HeroHQ.Screens
{
    /// <summary>
    /// Which hero a finger on the battle field means (02 GDD 17.3.1 <i>Taps on the field</i>, OWNER 2026-11-19, UX/UI grill
    /// Q4–Q5; 03 Architecture 8.2 B4). Plain C#: it is handed every standing hero's <see cref="Shape"/> and who may be
    /// picked, and answers with one of three outcomes. It knows no rules and draws nothing.
    ///
    /// The four steps: (1) a finger inside the touch shape of a hero you may pick picks them, even where a nearer figure
    /// covers them; two of them under the finger: the one drawn on top. (2) A finger only on heroes you can't pick: the top
    /// one <see cref="Outcome.Shake"/>s, nothing else. (3) A finger on bare ground: the nearest hero you may pick, measured
    /// to the edge of their touch shape, if within <see cref="Reach"/>; farther, <see cref="Outcome.Nothing"/> (the armed
    /// skill is taken back). (4) A press-and-hold asks the same with every hero counting as one you may pick.
    ///
    /// Places are in <b>field points</b>: x from the screen's middle (yours to the left, negative), y down from the
    /// screen's top, in reference pixels, the same numbers as board.json and 17.3.1.
    /// </summary>
    public static class FieldTap
    {
        /// <summary>Bare ground this close to a pickable hero's touch shape still picks them (17.3.1 Q5: about 8 mm on the Galaxy S24).</summary>
        public const float Reach = 120;

        /// <summary>One standing hero as a finger sees it: the body box and the plate, and where each is in the drawing order.</summary>
        public sealed class Shape
        {
            public HeroHQ.Rules.Fighter Who;
            /// <summary>The figure's box (0.38 x height wide, feet to head), in field points (y grows downward).</summary>
            public Rect Body;
            public Rect Plate;
            /// <summary>Higher is drawn later (on top) among the figures, and among the plates. Every plate is over every figure.</summary>
            public int BodyOrder, PlateOrder;

            public bool Contains(Vector2 point) => Body.Contains(point) || Plate.Contains(point);

            /// <summary>How far the point is from the nearest edge of the body or the plate (0 inside).</summary>
            public float Distance(Vector2 point) => Mathf.Min(Away(Body, point), Away(Plate, point));

            static float Away(Rect rect, Vector2 point)
            {
                var dx = Mathf.Max(rect.xMin - point.x, 0, point.x - rect.xMax);
                var dy = Mathf.Max(rect.yMin - point.y, 0, point.y - rect.yMax);
                return Mathf.Sqrt(dx * dx + dy * dy);
            }
        }

        public enum Outcome
        {
            /// <summary>This hero is the one the finger meant (steps 1 and 3).</summary>
            Pick,
            /// <summary>The finger is only on heroes you can't pick: this one, the top one, shakes (step 2).</summary>
            Shake,
            /// <summary>Empty field: no hero (step 3, beyond <see cref="Reach"/>).</summary>
            Nothing,
        }

        public readonly struct Result
        {
            public Result(Outcome outcome, Shape shape)
            {
                Outcome = outcome;
                Shape = shape;
            }

            public Outcome Outcome { get; }
            /// <summary>The hero picked or shaken; null for <see cref="Outcome.Nothing"/>.</summary>
            public Shape Shape { get; }
        }

        /// <summary>The four steps for a finger at <paramref name="point"/>. For a hold, pass <c>_ => true</c> as <paramref name="mayPick"/>.</summary>
        public static Result Decide(Vector2 point, IReadOnlyList<Shape> shapes, Func<Shape, bool> mayPick)
        {
            // Steps 1 and 2: under the finger.
            Shape topPickable = null, top = null;
            foreach (var shape in shapes)
            {
                if (!shape.Contains(point)) continue;
                if (Above(shape, top, point)) top = shape;
                if (mayPick(shape) && Above(shape, topPickable, point)) topPickable = shape;
            }
            if (topPickable != null) return new Result(Outcome.Pick, topPickable);
            if (top != null) return new Result(Outcome.Shake, top);

            // Step 3: bare ground. The nearest pickable hero within reach; a tie goes to the one drawn on top.
            Shape nearest = null;
            var best = float.MaxValue;
            foreach (var shape in shapes)
            {
                if (!mayPick(shape)) continue;
                var distance = shape.Distance(point);
                if (distance > Reach) continue;
                if (distance < best || (distance == best && shape.BodyOrder > nearest.BodyOrder))
                {
                    nearest = shape;
                    best = distance;
                }
            }
            return nearest != null ? new Result(Outcome.Pick, nearest) : new Result(Outcome.Nothing, null);
        }

        // Is a drawn over b at this point? A plate is over every figure; plates by their order, figures by theirs.
        static bool Above(Shape a, Shape b, Vector2 point)
        {
            if (b == null) return true;
            var aPlate = a.Plate.Contains(point);
            var bPlate = b.Plate.Contains(point);
            if (aPlate != bPlate) return aPlate;
            return aPlate ? a.PlateOrder > b.PlateOrder : a.BodyOrder > b.BodyOrder;
        }
    }
}
