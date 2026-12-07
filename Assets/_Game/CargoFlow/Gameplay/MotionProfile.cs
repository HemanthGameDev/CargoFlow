using UnityEngine;

namespace CargoFlow.Gameplay
{
    /// <summary>
    /// How far along one move a parcel is drawn at each moment. Units: distance in cells, time u in ticks, so speed is
    /// cells per tick.
    ///
    /// An ordinary move (Create) covers exactly its length in exactly one tick: the parcel arrives with the speed it ended
    /// the previous move with, changes speed evenly over the first RampShare of the tick and then holds it. Consecutive
    /// straight cells (length 1, start speed 1) are therefore at exactly constant speed; where lengths differ (corners are
    /// shorter) speed changes gradually and never jumps. A parcel that did not move on the previous tick has no speed to
    /// keep and sets off at the held speed. A delivery made while the run goes on also brakes to rest over ArrivalShare.
    ///
    /// The delivery that wins the run (Settle) has no later tick to keep up with: the parcel holds its speed, never
    /// speeding up, and brakes evenly over SettleShare, which can end shortly after one tick.
    /// </summary>
    public readonly struct MotionProfile
    {
        public const float RampShare = 0.3f;
        public const float ArrivalShare = 0.1f;
        public const float SettleShare = 0.35f;

        private readonly float _start;
        private readonly float _held;
        private readonly float _ramp;
        private readonly float _brake;

        public float Length { get; }
        /// <summary>Time the move takes, in ticks. 1 except for a settling move.</summary>
        public float Duration { get; }
        public float StartSpeed => _start;
        public float EndSpeed => _brake > 0f ? 0f : _held;

        private MotionProfile(float length, float start, float held, float ramp, float brake, float duration)
        {
            Length = length;
            _start = start;
            _held = held;
            _ramp = ramp;
            _brake = brake;
            Duration = duration;
        }

        public static MotionProfile Create(float length, float? startSpeed, bool arrives)
        {
            float brake = arrives ? ArrivalShare : 0f;
            if (!startSpeed.HasValue)
            {
                float speed = length / (1f - brake * 0.5f);
                return new MotionProfile(length, speed, speed, 0f, brake, 1f);
            }
            float start = startSpeed.Value;
            float held = (length - RampShare * start * 0.5f) / (1f - RampShare * 0.5f - brake * 0.5f);
            return new MotionProfile(length, start, held, RampShare, brake, 1f);
        }

        /// <summary>
        /// A move that ends at rest and still takes exactly one tick, so that other parcels moving on the same tick are
        /// not kept waiting for it. Used where there is more than one parcel.
        /// </summary>
        public static MotionProfile Halt(float length, float? startSpeed)
        {
            if (!startSpeed.HasValue)
            {
                float speed = length / (1f - SettleShare * 0.5f);
                return new MotionProfile(length, speed, speed, 0f, SettleShare, 1f);
            }
            float start = startSpeed.Value;
            float held = (length - RampShare * start * 0.5f) / (1f - RampShare * 0.5f - SettleShare * 0.5f);
            return new MotionProfile(length, start, held, RampShare, SettleShare, 1f);
        }

        public static MotionProfile Settle(float length, float? startSpeed)
        {
            // a parcel standing still has no speed to hold: it sets off and stops again
            if (startSpeed.HasValue && startSpeed.Value <= 0.001f) return Halt(length, 0f);
            float speed = startSpeed ?? 1f;
            float brake = Mathf.Min(SettleShare, 2f * length / speed); // a very short move brakes all the way
            return new MotionProfile(length, speed, speed, 0f, brake, length / speed + brake * 0.5f);
        }

        public float DistanceAt(float u)
        {
            if (u <= 0f) return 0f;
            if (u >= Duration) return Length;
            if (u < _ramp) return _start * u + (_held - _start) * u * u / (2f * _ramp);

            float ramped = _ramp * (_start + _held) * 0.5f;
            float brakeFrom = Duration - _brake;
            if (u <= brakeFrom) return ramped + _held * (u - _ramp);

            float x = u - brakeFrom;
            return ramped + _held * (brakeFrom - _ramp) + _held * (x - x * x / (2f * _brake));
        }
    }
}
