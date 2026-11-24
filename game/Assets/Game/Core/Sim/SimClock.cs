using System;

namespace LivingNation.Core.Sim
{
    // Converts real frame time into a whole number of fixed simulation ticks.
    // Every system advances by the same fixed tick, so results do not depend on frame rate.
    public sealed class SimClock
    {
        private double accumulator;

        public readonly int TicksPerSecond;
        public readonly double TickSeconds;
        public readonly int MaxTicksPerAdvance;
        public int Speed { get; private set; }
        public bool Paused { get; private set; }

        public SimClock(int ticksPerSecond, int maxTicksPerAdvance)
        {
            if (ticksPerSecond < 1) throw new ArgumentException("Ticks per second must be positive.");
            if (maxTicksPerAdvance < 1) throw new ArgumentException("Max ticks per advance must be positive.");
            TicksPerSecond = ticksPerSecond;
            TickSeconds = 1.0 / ticksPerSecond;
            MaxTicksPerAdvance = maxTicksPerAdvance;
            Speed = 1;
        }

        public static bool IsSupportedSpeed(int speed) { return speed == 1 || speed == 2 || speed == 4 || speed == 5; }

        public void SetSpeed(int speed)
        {
            if (!IsSupportedSpeed(speed)) throw new ArgumentException("Supported speeds are 1, 2, 4 (legacy), and 5.");
            Speed = speed;
            Paused = false;
        }

        public void SetPaused(bool paused) { Paused = paused; }
        public void TogglePause() { Paused = !Paused; }

        // Returns how many ticks to execute for this real-time step. Long hitches are capped
        // per frame, while the remaining simulation time stays in the accumulator.
        public int Advance(double realSeconds)
        {
            if (Paused || !(realSeconds > 0) || double.IsInfinity(realSeconds)) return 0;
            accumulator += realSeconds * Speed;
            int ticks = (int)Math.Min(MaxTicksPerAdvance, Math.Floor(accumulator / TickSeconds + 1e-9));
            accumulator -= ticks * TickSeconds;
            if (accumulator < 0) accumulator = 0;
            return ticks;
        }

        public double PendingSeconds { get { return accumulator; } }
        public void RestoreState(double pending,int speed,bool paused)
        {
            if(!WorldDefinition.Finite(pending)||pending<0||pending>1000000||!IsSupportedSpeed(speed))throw new ArgumentException("Invalid saved clock.");
            accumulator=pending;Speed=speed;Paused=paused;
        }
        // Fraction of the next tick already elapsed; presentation uses it to interpolate.
        public float Alpha
        {
            get
            {
                double value = accumulator / TickSeconds;
                return value < 0 ? 0f : value > 1 ? 1f : (float)value;
            }
        }
    }
}
