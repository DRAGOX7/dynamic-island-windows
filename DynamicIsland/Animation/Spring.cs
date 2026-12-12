using System;

namespace DynamicIsland.Animation
{
    /// <summary>
    /// Interruptible damped spring (mass = 1). Retargeting keeps the current value and velocity,
    /// so a morph can be reversed mid-flight without a jump. Parameters use Apple's
    /// designer-friendly "response" (seconds) and "damping ratio" (1 = no overshoot).
    /// </summary>
    public sealed class Spring
    {
        public double Value, Velocity, Target;
        double _k = 300, _c = 26;
        readonly double _epsilon;

        public Spring(double value = 0, double epsilon = 0.05)
        {
            Value = Target = value;
            _epsilon = epsilon;
        }

        public void Configure(double response, double dampingRatio)
        {
            double w = 2 * Math.PI / Math.Max(0.05, response);
            _k = w * w;
            _c = 2 * dampingRatio * w;
        }

        public bool IsSettled => Math.Abs(Target - Value) < _epsilon && Math.Abs(Velocity) < _epsilon * 10;

        public void Snap(double v) { Value = Target = v; Velocity = 0; }

        /// <summary>Advance by dt seconds. Returns true while still moving.</summary>
        public bool Step(double dt)
        {
            if (IsSettled) { Value = Target; Velocity = 0; return false; }
            // Semi-implicit Euler in small sub-steps: stable for stiff springs at any frame rate.
            const double h = 1.0 / 480;
            while (dt > 0)
            {
                double s = Math.Min(h, dt);
                double force = _k * (Target - Value) - _c * Velocity;
                Velocity += force * s;
                Value += Velocity * s;
                dt -= s;
            }
            return true;
        }
    }
}
