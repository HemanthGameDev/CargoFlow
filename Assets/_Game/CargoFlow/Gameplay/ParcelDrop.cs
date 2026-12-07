using UnityEngine;

namespace CargoFlow.Gameplay
{
    /// <summary>Where a lost parcel is drawn: the base centre on the board plane, its height, heading and tip.</summary>
    public struct DropPose
    {
        public Vector3 Position;   // base of the parcel, in the world
        public Vector2 Heading;    // board-plane facing (world x, z)
        public Quaternion Tilt;    // applied on top of the facing
    }

    /// <summary>
    /// How a parcel is drawn leaving a belt that leads nowhere. Which belt, and which way, is decided by the simulation
    /// before this exists; this only draws it. A pure function of time: no physics, no state, so pausing is simply not
    /// advancing the time.
    ///
    /// Onto open floor: it carries on along the belt until its centre is at the edge, tips about that edge until
    /// its leading corner meets the floor, rolls over onto its front, rocks once and lies still.
    ///
    /// Into something that stands in the way, a belt that does not take it or the board's rim: it carries on
    /// until its front reaches the edge, and rolls forward over the top of the obstacle onto its front. Every part of the
    /// parcel below that top stays behind the edge, so it never passes through what stopped it.
    ///
    /// Against the closed side of a junction: it runs until its front reaches the rail, nods against it and stands.
    /// </summary>
    public sealed class ParcelDrop
    {
        public const float Slide = 0.1f;        // cells beyond the edge at which the leading corner meets the floor
        public const float RollTime = 0.3f;     // seconds, floor
        public const float TripTime = 0.36f;    // seconds, obstacle
        public const float RockTime = 0.16f;
        public const float RockAngle = 7f;      // degrees
        public const float HoldTime = 0.35f;    // lying still before the result is shown

        private readonly ParcelPath _path;      // from the resting point towards the exit edge
        private readonly Vector2 _edge, _out;   // middle of the edge left by, and the way across it
        private readonly float _half, _speed;   // parcel half length; world units per second
        private readonly float _deck, _surface; // height of the belt deck and of what is landed on
        private readonly float _bottom;         // how far the parcel base already stands above the deck
        private readonly float _from, _to;      // distances along the path: start, and where the tipping begins
        private readonly bool _blocked;
        private readonly bool _stands;         // stopped upright: it nods and stays on the belt
        private float _lip, _lipFrom;          // a rail it runs up onto: its height, and where along the path it starts
        private const float LipRamp = 0.05f;   // cells over which the front is lifted onto it

        private readonly float _runTime, _tipTime, _tipAngle, _pivot; // _pivot: distance of the turning line beyond the edge

        public float Duration { get; }
        /// <summary>Seconds after which the parcel has begun to tip.</summary>
        public float TipsAt => _runTime;
        /// <summary>Seconds after which the parcel lies still.</summary>
        public float LandsAt => Duration - HoldTime;
        /// <summary>Something stands in the way, as opposed to open floor beyond the edge.</summary>
        public bool Blocked => _blocked;

        /// <param name="path">The way from the parcel's resting point on the belt to the edge it leaves by.</param>
        /// <param name="from">How far along that way the parcel is already drawn; may be beyond the edge.</param>
        /// <param name="minimum">The parcel runs at least this far before an obstacle stops it.</param>
        /// <param name="height">Landing surface: the floor, or the top of the obstacle.</param>
        private ParcelDrop(ParcelPath path, Vector2 edge, Vector2 outward, float halfLength, float speed, float deck,
            float bottom, float from, float height, bool blocked, float minimum, bool stands = false)
        {
            _stands = stands;
            _path = path;
            _edge = edge;
            _out = outward;
            _half = halfLength;
            _speed = Mathf.Max(speed, 0.1f);
            _deck = deck;
            _bottom = bottom;
            _surface = height;
            _from = from;
            _blocked = blocked;

            if (!blocked)
            {
                _to = Mathf.Max(path.Length, from);                       // centre at the edge, or already past it
                float past = Mathf.Max(0f, _to - path.Length);
                _runTime = (_to - from) / _speed;
                _tipTime = Slide / _speed;
                float nose = _half + past + Slide;                        // leading corner, beyond the edge
                _tipAngle = Mathf.Asin(Mathf.Clamp01((deck - height) / nose)) * Mathf.Rad2Deg;
                _pivot = nose * Mathf.Cos(_tipAngle * Mathf.Deg2Rad);
                Duration = _runTime + _tipTime + RollTime + RockTime + HoldTime;
                return;
            }

            // the first distance at which the front of the parcel reaches the edge
            float low = from, high = Mathf.Max(from, path.Length + _half);
            if (Front(from) >= 0f) high = from;
            for (int i = 0; i < 32 && high - low > 1e-5f; i++)
            {
                float middle = (low + high) * 0.5f;
                if (Front(middle) >= 0f) high = middle; else low = middle;
            }
            _to = Mathf.Max(high, minimum);
            _runTime = (_to - from) / _speed;
            _pivot = Mathf.Max(0f, Front(_to));
            Duration = _runTime + (stands ? RockTime : TripTime + RockTime) + HoldTime;
        }

        /// <summary>Off the end of the belt onto the floor, which lies below the deck.</summary>
        public static ParcelDrop OntoFloor(ParcelPath path, Vector2 edge, Vector2 outward, float halfLength, float speed,
            float deck, float floor, float from = 0f)
        {
            return new ParcelDrop(path, edge, outward, halfLength, speed, deck, 0f, from, floor, false, 0f);
        }

        /// <summary>Into an obstacle whose near face stands on the edge and whose top is at <paramref name="top"/>.</summary>
        public static ParcelDrop IntoObstacle(ParcelPath path, Vector2 edge, Vector2 outward, float halfLength, float speed,
            float deck, float top, float bottom = 0f, float from = 0f, float minimum = 0f)
        {
            return new ParcelDrop(path, edge, outward, halfLength, speed, deck, bottom, from, top, true, minimum);
        }

        /// <summary>
        /// Over a low rail and off the far side of it. The path runs to a rail of height <paramref name="lip"/> whose near
        /// face is <paramref name="face"/> along it and whose far face is the edge. The parcel's front is lifted onto the
        /// rail as it reaches it, and from there on it leaves as it would off a belt that high: onto the floor, or over
        /// the obstacle that stands beyond (top at <paramref name="height"/>).
        /// </summary>
        public static ParcelDrop OverRail(ParcelPath path, Vector2 edge, Vector2 outward, float halfLength, float speed,
            float deck, float lip, float face, float height, bool blocked)
        {
            var drop = new ParcelDrop(path, edge, outward, halfLength, speed, deck + lip, 0f, 0f, height,
                blocked, 0f);
            drop._lip = lip;
            drop._lipFrom = face - halfLength - LipRamp;
            return drop;
        }

        /// <summary>Up against a rail, whose near face stands on the edge, that the parcel does not go over.</summary>
        public static ParcelDrop AgainstRail(ParcelPath path, Vector2 edge, Vector2 outward, float halfLength, float speed,
            float deck, float top)
        {
            return new ParcelDrop(path, edge, outward, halfLength, speed, deck, 0f, 0f, top, true, 0f, true);
        }

        public DropPose At(float time)
        {
            time = Mathf.Clamp(time, 0f, Duration);
            if (time <= _runTime)
            {
                float distance = Mathf.Min(_to, _from + _speed * time);
                PathPose p = Along(distance);
                DropPose running = Upright(p.Position, p.Heading);
                if (_lip > 0f) running.Position.y -= _lip * (1f - Mathf.Clamp01((distance - _lipFrom) / LipRamp));
                return running;
            }
            if (_stands) return Nod(time - _runTime);
            return _blocked ? Trip(time - _runTime) : Tip(time - _runTime);
        }

        // Tipping over the deck edge, then rolling over the corner that has met the floor.
        private DropPose Tip(float time)
        {
            float past = Mathf.Max(0f, _to - _path.Length);
            if (time < _tipTime)
            {
                float u = time / _tipTime;
                float beyond = past + Slide * u;
                return About(_edge, _deck, _edge + _out * beyond, _deck, _tipAngle * u * u);
            }
            time -= _tipTime;

            float angle;
            if (time < RollTime)
            {
                float u = time / RollTime;
                float rest = 90f - _tipAngle;
                float opening = _tipTime > 0f ? 2f * _tipAngle / _tipTime * RollTime / rest : 1f; // carries the turn on
                float a = Mathf.Clamp(opening, 0f, 2f);
                angle = _tipAngle + rest * (a * u + (1f - a) * u * u);
            }
            else angle = Rocked(time - RollTime);

            Vector2 corner = _edge + _out * _pivot;                   // where the leading corner met the floor
            return About(corner, _surface, corner - _out * _half, _surface, angle);
        }

        // Rolling forward over a line along the top of the obstacle, squaring up to it on the way.
        private DropPose Trip(float time)
        {
            PathPose at = Along(_to);
            float u = Mathf.Clamp01(time / TripTime);
            float angle = time < TripTime ? 90f * (0.8f * u + 0.2f * u * u) : Rocked(time - TripTime);

            Vector2 across = new Vector2(-_out.y, _out.x);
            float square = Mathf.SmoothStep(0f, 1f, u);
            Vector2 heading = Turn(at.Heading, _out, square);
            float lateral = Vector2.Dot(at.Position - _edge, across) * (1f - square);
            Vector2 centre = _edge + _out * (_pivot - Reach(heading)) + across * lateral; // front on the turning line

            Vector2 line = _edge + _out * _pivot + across * lateral;
            DropPose pose = About(line, _surface, centre, _deck + _bottom, angle);
            pose.Heading = heading;
            return pose;
        }

        // Tips a little towards what stopped it, about the top of the rail, and settles back upright.
        private DropPose Nod(float time)
        {
            PathPose at = Along(_to);
            float angle = time < RockTime ? RockAngle * Mathf.Sin(Mathf.PI * time / RockTime) : 0f;
            DropPose pose = About(_edge, _surface, at.Position, _deck, angle);
            pose.Heading = at.Heading;
            return pose;
        }

        private float Rocked(float time)
        {
            return time < RockTime ? 90f - RockAngle * Mathf.Sin(Mathf.PI * time / RockTime) : 90f;
        }

        // The pose of a parcel standing at `centre`/`height`, turned nose-down by `angle` about the horizontal line
        // across the way out that passes through `line`/`lineHeight`.
        private DropPose About(Vector2 line, float lineHeight, Vector2 centre, float height, float angle)
        {
            Vector3 pivot = new Vector3(line.x, lineHeight, line.y);
            Vector3 axis = Vector3.Cross(Vector3.up, new Vector3(_out.x, 0f, _out.y));
            Quaternion tilt = Quaternion.AngleAxis(angle, axis);
            Vector3 upright = new Vector3(centre.x, height, centre.y);
            return new DropPose { Position = pivot + tilt * (upright - pivot), Heading = _out, Tilt = tilt };
        }

        private DropPose Upright(Vector2 centre, Vector2 heading)
        {
            return new DropPose { Position = new Vector3(centre.x, _deck + _bottom, centre.y), Heading = heading, Tilt = Quaternion.identity };
        }

        // The path, continued straight on beyond its end.
        private PathPose Along(float distance)
        {
            if (distance <= _path.Length) return _path.At(distance);
            PathPose end = _path.At(_path.Length);
            return new PathPose(end.Position + end.Heading * (distance - _path.Length), end.Heading);
        }

        // How far the footprint reaches along the way out, from its centre.
        private float Reach(Vector2 heading)
        {
            return _half * (Mathf.Abs(Vector2.Dot(heading, _out)) + Mathf.Abs(heading.x * _out.y - heading.y * _out.x));
        }

        // How far beyond the edge the front of the parcel is, this far along the path.
        private float Front(float distance)
        {
            PathPose p = Along(distance);
            return Vector2.Dot(p.Position - _edge, _out) + Reach(p.Heading);
        }

        private static Vector2 Turn(Vector2 from, Vector2 to, float t)
        {
            float angle = Mathf.LerpAngle(Mathf.Atan2(from.y, from.x) * Mathf.Rad2Deg, Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg, t)
                          * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }
    }
}
