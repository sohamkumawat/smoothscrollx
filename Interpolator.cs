using System;

namespace SmoothScrollX
{
    public static class Interpolator
    {
        // t is 0.0 to 1.0
        public static double EaseOutCubic(double t)
        {
            return 1 - Math.Pow(1 - t, 3);
        }

        public static double EaseOutQuad(double t)
        {
            return 1 - (1 - t) * (1 - t);
        }

        public static double EaseOutQuart(double t)
        {
            return 1 - Math.Pow(1 - t, 4);
        }
    }
}
