using System;
using System.Drawing;

namespace MuseLaunchpad
{
    // Damped spring with continuous presentation values. Only the launcher's own
    // controls animate; official Muse windows keep their native Windows behavior.
    internal sealed class Spring
    {
        public double Value;
        public double Velocity;
        public double Target;
        public double Stiffness;
        public double Damping;

        public Spring(double value, double stiffness, double damping)
        {
            Value = Target = value;
            Stiffness = stiffness;
            Damping = damping;
        }

        public bool Step(double seconds)
        {
            if (Math.Abs(Value - Target) < 0.0005 && Math.Abs(Velocity) < 0.01)
            {
                Value = Target;
                Velocity = 0;
                return false;
            }
            int steps = 4;
            double h = Math.Min(seconds, 0.034) / steps;
            for (int i = 0; i < steps; i++)
            {
                double acceleration = -Stiffness * (Value - Target) - Damping * Velocity;
                Velocity += acceleration * h;
                Value += Velocity * h;
            }
            return true;
        }

        public void Snap(double value)
        {
            Value = Target = value;
            Velocity = 0;
        }
    }

    internal static class Fx
    {
        public static double Clamp(double v, double lo, double hi) { return v < lo ? lo : (v > hi ? hi : v); }
        public static double Clamp01(double v) { return Clamp(v, 0, 1); }
        public static double Lerp(double a, double b, double t) { return a + (b - a) * t; }
        public static double Smooth(double t) { t = Clamp01(t); return t * t * (3 - 2 * t); }
        public static double EaseOutCubic(double t) { t = Clamp01(t); double u = 1 - t; return 1 - u * u * u; }
        public static double EaseInCubic(double t) { t = Clamp01(t); return t * t * t; }
        public static double EaseInOutCubic(double t) { t = Clamp01(t); return t < .5 ? 4 * t * t * t : 1 - Math.Pow(-2 * t + 2, 3) / 2; }
        public static double EaseOutQuint(double t) { t = Clamp01(t); return 1 - Math.Pow(1 - t, 5); }
        public static Color Mix(Color a, Color b, double t)
        {
            t = Clamp01(t);
            return Color.FromArgb((int)Math.Round(a.A + (b.A - a.A) * t), (int)Math.Round(a.R + (b.R - a.R) * t), (int)Math.Round(a.G + (b.G - a.G) * t), (int)Math.Round(a.B + (b.B - a.B) * t));
        }
        public static Color Alpha(Color c, double alpha)
        {
            return Color.FromArgb((int)Math.Round(255 * Clamp01(alpha)), c.R, c.G, c.B);
        }
        public static Color Fade(Color c, double alpha)
        {
            return Color.FromArgb((int)Math.Round(c.A * Clamp01(alpha)), c.R, c.G, c.B);
        }
    }
}
