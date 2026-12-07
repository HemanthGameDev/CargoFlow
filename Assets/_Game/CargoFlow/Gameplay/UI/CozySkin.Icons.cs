using System.Collections.Generic;
using CargoFlow.Simulation;
using UnityEngine;

namespace CargoFlow.Gameplay.UI
{
    /// <summary>
    /// The picture language of the HUD: each conveyor drawn as a little belt seen from above, with chevrons showing which
    /// way it carries, and the action icons (undo, reset, rotate, remove, pause, stop, tutorial hand). White coverage
    /// sprites, tinted by the button. A piece picture is drawn with its input at the bottom; <see cref="Orient"/> turns
    /// and mirrors it to a piece's real sides, so the tile shows the piece exactly as it will be laid.
    /// </summary>
    public static partial class CozySkin
    {
        private const int PieceSize = 128;
        private const float BeltHalf = 32f, ChevronSize = 30f, ChevronThickness = 9f;

        private static readonly Dictionary<PieceKind, Sprite> _pieces = new Dictionary<PieceKind, Sprite>();
        private static Sprite _shutter;

        /// <summary>Corrugated steel, one rib per tile: a roller shutter. Tiled; tint it Steel.</summary>
        public static Sprite Shutter => _shutter != null ? _shutter : (_shutter = Make("CF_Shutter", 32, 40, (x, y) =>
        {
            float rib = Mathf.Sin(y / 40f * Mathf.PI * 2f);              // one rounded rib per tile
            float light = 0.78f + 0.22f * rib;
            float groove = Mathf.Clamp01(1f - Mathf.Abs(y - 1f) / 2.5f); // a dark seam between slats
            float v = light * (1f - 0.45f * groove) * (0.97f + 0.03f * Hash(Mathf.Floor(x / 3f), y));
            return new Color(v, v, v, 1f);
        }, TextureWrapMode.Repeat));

        private static Sprite _undo, _reset, _rotate, _trash, _pause, _stop, _hand, _check, _cross, _depot, _bulb;

        /// <summary>The picture of a conveyor: input at the bottom (South); see <see cref="Orient"/>.</summary>
        public static Sprite Piece(PieceKind kind)
        {
            if (_pieces.TryGetValue(kind, out Sprite sprite) && sprite != null) return sprite;
            sprite = MakeCoverage("CF_Piece" + kind, PieceSize, (x, y) => InPiece(kind, new Vector2(x, y)));
            _pieces[kind] = sprite;
            return sprite;
        }

        /// <summary>
        /// Turns (and for a corner, mirrors) a piece picture so its input faces the piece's real input side and its exit
        /// the real exit; a merger is placed by its output. North is up on the screen.
        /// </summary>
        public static void Orient(RectTransform picture, PieceKind kind, Side entry, Side exit)
        {
            float turn = kind == PieceKind.Merger ? Angle(exit) - Angle(Side.North) : Angle(entry) - Angle(Side.South);
            bool mirror = false;
            if (kind == PieceKind.Corner)
            {
                // drawn turning East; the other way round is the mirror image
                float drawnExit = Mathf.Repeat(Angle(Side.East) + turn, 360f);
                mirror = Mathf.Abs(Mathf.DeltaAngle(drawnExit, Angle(exit))) > 1f;
            }
            picture.localEulerAngles = new Vector3(0f, 0f, turn);
            picture.localScale = new Vector3(mirror ? -1f : 1f, 1f, 1f);
        }

        /// <summary>The direction a side faces on screen, in degrees (East 0, North 90).</summary>
        public static float Angle(Side side)
        {
            switch (side)
            {
                case Side.North: return 90f;
                case Side.East: return 0f;
                case Side.South: return -90f;
                default: return 180f;
            }
        }

        /// <summary>A curved arrow back to the left: undo.</summary>
        public static Sprite Undo => _undo != null ? _undo : (_undo = MakeCoverage("CF_IconUndo", 96, (x, y) =>
        {
            var p = new Vector2(x, y);
            var c = new Vector2(52f, 40f);
            float d = Vector2.Distance(p, c);
            bool arc = Mathf.Abs(d - 26f) < 6.5f && y >= 40f;
            bool tail = Segment(p, new Vector2(78f, 40f), new Vector2(78f, 24f)) < 6.5f;
            bool head = PointInPolygon(x, y, new[] { new Vector2(10f, 44f), new Vector2(38f, 44f), new Vector2(24f, 22f) }, 2f);
            return arc || tail || head;
        }));

        /// <summary>A circle of arrow going round anticlockwise twice: start again.</summary>
        public static Sprite Reset => _reset != null ? _reset : (_reset = MakeCoverage("CF_IconReset", 96, (x, y) =>
        {
            var p = new Vector2(x - 48f, y - 48f);
            float a = Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg;
            bool ring = Mathf.Abs(p.magnitude - 27f) < 6.5f && !InArc(a, 60f, 100f) && !InArc(a, 240f, 280f);
            bool h1 = PointInPolygon(x, y, ArrowHead(48f, 48f, 27f, 240f, true), 1.5f); // each arc ends in a head
            bool h2 = PointInPolygon(x, y, ArrowHead(48f, 48f, 27f, 60f, true), 1.5f);
            return ring || h1 || h2;
        }));

        /// <summary>A circle of arrow going round clockwise: turn the piece.</summary>
        public static Sprite Rotate => _rotate != null ? _rotate : (_rotate = MakeCoverage("CF_IconRotate", 96, (x, y) =>
        {
            var p = new Vector2(x - 48f, y - 50f);
            float a = Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg;
            bool ring = Mathf.Abs(p.magnitude - 27f) < 7f && !InArc(a, 50f, 110f);
            return ring || PointInPolygon(x, y, ArrowHead(48f, 50f, 27f, 110f, false), 1.5f);
        }));

        /// <summary>A little bin: take the piece away.</summary>
        public static Sprite Trash => _trash != null ? _trash : (_trash = MakeCoverage("CF_IconTrash", 96, (x, y) =>
        {
            bool lid = RoundRect(x, y, 18f, 70f, 78f, 80f, 3f) <= 0f || RoundRect(x, y, 38f, 78f, 58f, 88f, 3f) <= 0f;
            bool can = PointInPolygon(x, y, new[] { new Vector2(24f, 64f), new Vector2(72f, 64f), new Vector2(66f, 10f), new Vector2(30f, 10f) }, 3f);
            bool slot = (Mathf.Abs(x - 40f) < 3f || Mathf.Abs(x - 56f) < 3f) && y > 20f && y < 54f;
            return lid || (can && !slot);
        }));

        /// <summary>Two bars: pause.</summary>
        public static Sprite Pause => _pause != null ? _pause : (_pause = MakeCoverage("CF_IconPause", 96, (x, y) =>
            RoundRect(x, y, 22f, 16f, 40f, 80f, 5f) <= 0f || RoundRect(x, y, 56f, 16f, 74f, 80f, 5f) <= 0f));

        /// <summary>A rounded square: stop.</summary>
        public static Sprite Stop => _stop != null ? _stop : (_stop = MakeCoverage("CF_IconStop", 96, (x, y) =>
            RoundRect(x, y, 20f, 20f, 76f, 76f, 9f) <= 0f));

        /// <summary>A tick: done, delivered.</summary>
        public static Sprite Check => _check != null ? _check : (_check = MakeCoverage("CF_IconCheck", 96, (x, y) =>
        {
            var p = new Vector2(x, y);
            return Segment(p, new Vector2(18f, 50f), new Vector2(40f, 26f)) < 8f || Segment(p, new Vector2(40f, 26f), new Vector2(80f, 72f)) < 8f;
        }));

        /// <summary>A cross: refused, failed.</summary>
        public static Sprite Cross => _cross != null ? _cross : (_cross = MakeCoverage("CF_IconCross", 96, (x, y) =>
        {
            var p = new Vector2(x, y);
            return Segment(p, new Vector2(24f, 24f), new Vector2(72f, 72f)) < 8f || Segment(p, new Vector2(24f, 72f), new Vector2(72f, 24f)) < 8f;
        }));

        /// <summary>A light bulb with three short rays: a hint, the level's goal.</summary>
        public static Sprite Bulb => _bulb != null ? _bulb : (_bulb = MakeCoverage("CF_IconBulb", 96, (x, y) =>
        {
            var p = new Vector2(x, y);
            bool glass = Vector2.Distance(p, new Vector2(48f, 54f)) < 22f
                         || PointInPolygon(x, y, new[] { new Vector2(32f, 46f), new Vector2(64f, 46f), new Vector2(58f, 30f), new Vector2(38f, 30f) }, 0f);
            bool filament = Segment(p, new Vector2(42f, 40f), new Vector2(48f, 52f)) < 2.5f || Segment(p, new Vector2(48f, 52f), new Vector2(54f, 40f)) < 2.5f;
            bool cap = RoundRect(x, y, 37f, 19f, 59f, 27f, 3f) <= 0f || RoundRect(x, y, 40f, 10f, 56f, 17f, 3f) <= 0f;
            bool rays = Segment(p, new Vector2(48f, 84f), new Vector2(48f, 92f)) < 3.5f
                        || Segment(p, new Vector2(20f, 74f), new Vector2(14f, 80f)) < 3.5f
                        || Segment(p, new Vector2(76f, 74f), new Vector2(82f, 80f)) < 3.5f;
            return (glass && !filament) || cap || rays;
        }));

        /// <summary>A receiving depot: a doorway with a parcel slot and a roof.</summary>
        public static Sprite Depot => _depot != null ? _depot : (_depot = MakeCoverage("CF_IconDepot", 96, (x, y) =>
        {
            bool roof = PointInPolygon(x, y, new[] { new Vector2(8f, 58f), new Vector2(48f, 86f), new Vector2(88f, 58f) }, 3f);
            bool walls = RoundRect(x, y, 16f, 10f, 80f, 60f, 4f) <= 0f;
            bool door = RoundRect(x, y, 30f, 10f, 66f, 44f, 3f) <= 0f;
            bool stripes = door && Mathf.Repeat(y, 10f) < 5f;
            return roof || (walls && !door) || stripes;
        }));

        /// <summary>A pointing hand, finger up and slightly left: the tutorial's "tap here". Fingertip at the top.</summary>
        public static Sprite Hand => _hand != null ? _hand : (_hand = MakeCoverage("CF_IconHand", 128, (x, y) =>
        {
            bool finger = RoundRect(x, y, 44f, 56f, 64f, 122f, 10f) <= 0f;
            bool palm = RoundRect(x, y, 36f, 8f, 100f, 72f, 18f) <= 0f;
            bool knuckles = RoundRect(x, y, 62f, 48f, 80f, 80f, 9f) <= 0f || RoundRect(x, y, 78f, 44f, 96f, 76f, 9f) <= 0f;
            bool thumb = Segment(new Vector2(x, y), new Vector2(40f, 40f), new Vector2(22f, 64f)) < 10f;
            return finger || palm || knuckles || thumb;
        }));

        /// <summary>A thin round ring: a tap ripple.</summary>
        public static Sprite Ring => _ring != null ? _ring : (_ring = MakeCoverage("CF_Ring", 128, (x, y) =>
        {
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(64f, 64f));
            return d > 54f && d < 62f;
        }));

        /// <summary>A rounded outline, nine-sliced: the frame drawn around what the tutorial points at.</summary>
        public static Sprite Frame => _frame != null ? _frame : (_frame = Make("CF_Frame", 64, 64, (x, y) =>
        {
            float d = RoundRect(x, y, 2f, 2f, 62f, 62f, 20f);
            float a = Mathf.Clamp01(0.5f - d) * Mathf.Clamp01(0.5f + d + 7f);
            return new Color(1f, 1f, 1f, a);
        }, TextureWrapMode.Clamp, new Vector4(24f, 24f, 24f, 24f)));

        private static Sprite _ring, _frame, _gear, _note, _calm;

        /// <summary>A cog with six teeth and a hole: settings.</summary>
        public static Sprite Gear => _gear != null ? _gear : (_gear = MakeCoverage("CF_IconGear", 96, (x, y) =>
        {
            var p = new Vector2(x - 48f, y - 48f);
            float r = p.magnitude, a = Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg + 360f;
            bool tooth = Mathf.Repeat(a, 60f) < 26f && r < 42f;
            return (r < 32f || tooth) && r > 13f;
        }));

        /// <summary>Two joined quavers: music.</summary>
        public static Sprite Note => _note != null ? _note : (_note = MakeCoverage("CF_IconNote", 96, (x, y) =>
        {
            bool heads = Ellipse(x, y, 30f, 24f, 13f, 10f) <= 0f || Ellipse(x, y, 70f, 32f, 13f, 10f) <= 0f;
            bool stems = (x > 37f && x < 44f && y > 24f && y < 80f) || (x > 77f && x < 84f && y > 32f && y < 86f);
            bool beam = PointInPolygon(x, y, new[] { new Vector2(37f, 70f), new Vector2(84f, 78f), new Vector2(84f, 90f), new Vector2(37f, 82f) }, 0f);
            return heads || stems || beam;
        }));

        /// <summary>Two soft waves: calm motion.</summary>
        public static Sprite Calm => _calm != null ? _calm : (_calm = MakeCoverage("CF_IconCalm", 96, (x, y) =>
        {
            if (x < 12f || x > 84f) return false;
            float wave = Mathf.Sin((x - 12f) / 72f * Mathf.PI * 2f) * 8f;
            return Mathf.Abs(y - (60f + wave)) < 6f || Mathf.Abs(y - (34f + wave)) < 6f;
        }));

        private static Sprite _clock, _coin;

        /// <summary>A stopwatch: a ring, a crown button and one hand: the planning clock.</summary>
        public static Sprite Clock => _clock != null ? _clock : (_clock = MakeCoverage("CF_IconClock", 96, (x, y) =>
        {
            var p = new Vector2(x, y);
            float d = Vector2.Distance(p, new Vector2(48f, 44f));
            bool ring = d > 28f && d < 37f;
            bool crown = RoundRect(x, y, 41f, 80f, 55f, 90f, 2f) <= 0f || (Mathf.Abs(x - 48f) < 3.5f && y > 76f && y < 82f);
            bool hand = Segment(p, new Vector2(48f, 44f), new Vector2(48f, 66f)) < 4f || Segment(p, new Vector2(48f, 44f), new Vector2(62f, 36f)) < 4f;
            return ring || crown || hand;
        }));

        /// <summary>A coin with a raised rim and a box stamped in the middle: the game's money.</summary>
        public static Sprite Coin => _coin != null ? _coin : (_coin = MakeCoverage("CF_IconCoin", 96, (x, y) =>
        {
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(48f, 48f));
            bool rim = d > 34f && d < 42f;
            bool face = d < 29f && !(RoundRect(x, y, 36f, 34f, 60f, 58f, 3f) <= 0f && !(Mathf.Abs(y - 50f) < 2.5f));
            return rim || face;
        }));

        // ---------- pieces ----------

        private static bool InPiece(PieceKind kind, Vector2 p)
        {
            var c = new Vector2(64f, 64f);
            var bottom = new Vector2(64f, 2f);
            var top = new Vector2(64f, 126f);
            var left = new Vector2(2f, 64f);
            var right = new Vector2(126f, 64f);
            switch (kind)
            {
                case PieceKind.Straight:
                    return Band(p, bottom, top) && !Chevron(p, new Vector2(64f, 40f), Vector2.up) && !Chevron(p, new Vector2(64f, 88f), Vector2.up);
                case PieceKind.Corner:
                {
                    // the quarter ring is centred in the tile (it spans 96 of 128 px each way), so the tool and the
                    // rotated/mirrored picture both sit in the middle of their button
                    var centre = new Vector2(112f, 16f);
                    bool band = Mathf.Abs(Vector2.Distance(p, centre) - 64f) < BeltHalf && p.x <= centre.x && p.y >= centre.y;
                    bool chev = false;
                    foreach (float deg in new[] { 155f, 115f })
                    {
                        float a = deg * Mathf.Deg2Rad;
                        var at = centre + 64f * new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                        chev |= Chevron(p, at, new Vector2(Mathf.Sin(a), -Mathf.Cos(a)));
                    }
                    return band && !chev;
                }
                case PieceKind.TJunction:
                {
                    // the cross-bar sits along the top, so the T fills its tile top to bottom and is centred in its button
                    var up = new Vector2(0f, 32f);
                    return (Band(p, bottom, c + up) || Band(p, left + up, right + up)) && !Chevron(p, new Vector2(64f, 40f), Vector2.up)
                           && !Chevron(p, new Vector2(24f, 96f), Vector2.left) && !Chevron(p, new Vector2(104f, 96f), Vector2.right);
                }
                case PieceKind.CrossJunction:
                    return (Band(p, bottom, top) || Band(p, left, right)) && !Chevron(p, new Vector2(64f, 24f), Vector2.up)
                           && !Chevron(p, new Vector2(64f, 106f), Vector2.up) && !Chevron(p, new Vector2(22f, 64f), Vector2.left)
                           && !Chevron(p, new Vector2(106f, 64f), Vector2.right);
                case PieceKind.Diverter:
                {
                    var fork = new Vector2(64f, 56f);
                    var upLeft = new Vector2(12f, 116f);
                    var upRight = new Vector2(116f, 116f);
                    bool band = Band(p, bottom, fork) || Band(p, fork, upLeft) || Band(p, fork, upRight);
                    bool chev = Chevron(p, new Vector2(64f, 26f), Vector2.up)
                                || Chevron(p, Vector2.Lerp(fork, upLeft, 0.62f), (upLeft - fork).normalized)
                                || Chevron(p, Vector2.Lerp(fork, upRight, 0.62f), (upRight - fork).normalized);
                    bool blade = Segment(p, fork, fork + new Vector2(-14f, 26f)) < 4f; // the guide blade, cut out
                    return band && !chev && !blade;
                }
                case PieceKind.Merger:
                {
                    var join = new Vector2(64f, 70f);
                    var downLeft = new Vector2(10f, 14f);
                    var downRight = new Vector2(118f, 14f);
                    bool band = Band(p, downLeft, join) || Band(p, downRight, join) || Band(p, join, top);
                    bool chev = Chevron(p, new Vector2(64f, 104f), Vector2.up)
                                || Chevron(p, Vector2.Lerp(downLeft, join, 0.45f), (join - downLeft).normalized)
                                || Chevron(p, Vector2.Lerp(downRight, join, 0.45f), (join - downRight).normalized);
                    return band && !chev;
                }
                default:
                    return false;
            }
        }

        private static bool Band(Vector2 p, Vector2 a, Vector2 b) { return Segment(p, a, b) < BeltHalf; }

        // A V-shaped arrow mark pointing along dir, centred on at: cut out of the belt to show which way it carries.
        private static bool Chevron(Vector2 p, Vector2 at, Vector2 dir)
        {
            Vector2 d = p - at;
            float u = Vector2.Dot(d, dir), v = Vector2.Dot(d, new Vector2(-dir.y, dir.x));
            if (Mathf.Abs(v) > ChevronSize * 0.55f) return false;
            return Mathf.Abs(u - (ChevronSize * 0.3f - Mathf.Abs(v) * 0.9f)) < ChevronThickness * 0.5f;
        }

        private static float Segment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
            return Vector2.Distance(p, a + ab * t);
        }

        private static bool InArc(float angle, float from, float to)
        {
            angle = Mathf.Repeat(angle, 360f);
            return angle >= from && angle <= to;
        }

        // An arrowhead sitting on a circle at the given angle, pointing along the circle (anticlockwise or clockwise).
        private static Vector2[] ArrowHead(float cx, float cy, float r, float deg, bool anticlockwise)
        {
            float a = deg * Mathf.Deg2Rad;
            var at = new Vector2(cx, cy) + r * new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            var radial = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            var along = anticlockwise ? new Vector2(-radial.y, radial.x) : new Vector2(radial.y, -radial.x);
            return new[] { at + radial * 15f, at - radial * 15f, at + along * 17f };
        }
    }
}
