using System;
using System.Collections.Generic;

namespace Sim
{
    public static class Sight
    {
        private const long Scale = 8;

        private const long NudgeX = 1;

        private const long NudgeY = 2;

        private const long NudgeZ = -3;

        public static bool Clear(HexMap map, Hex from, Hex to)
        {
            if (map is null)
            {
                throw new ArgumentNullException(nameof(map));
            }

            int standing = map.LevelAt(from);
            int steps = from.DistanceTo(to);

            for (int step = 1; step < steps; step++)
            {
                Hex.ToOddRowOffset(Between(from, to, steps, step), out int column, out int row);

                if (column >= 0
                    && row >= 0
                    && column < map.Width
                    && row < map.Height
                    && map.LevelAt(column, row) > standing)
                {
                    return false;
                }
            }

            return true;
        }

        public static IReadOnlyList<Hex> Line(Hex from, Hex to)
        {
            int steps = from.DistanceTo(to);
            var between = new List<Hex>(steps > 1 ? steps - 1 : 0);

            for (int step = 1; step < steps; step++)
            {
                between.Add(Between(from, to, steps, step));
            }

            return between;
        }

        private static Hex Between(Hex from, Hex to, int steps, int step)
        {
            long denominator = steps * Scale;
            long x = Scaled(from.CubeX, to.CubeX, steps, step) + NudgeX;
            long y = Scaled(from.CubeY, to.CubeY, steps, step) + NudgeY;
            long z = Scaled(from.CubeZ, to.CubeZ, steps, step) + NudgeZ;

            long roundX = Nearest(x, denominator);
            long roundY = Nearest(y, denominator);
            long roundZ = Nearest(z, denominator);

            long errorX = Magnitude(x - (roundX * denominator));
            long errorY = Magnitude(y - (roundY * denominator));
            long errorZ = Magnitude(z - (roundZ * denominator));

            if (errorX > errorY && errorX > errorZ)
            {
                roundX = -roundY - roundZ;
            }
            else if (errorY > errorZ)
            {
                roundY = -roundX - roundZ;
            }
            else
            {
                roundZ = -roundX - roundY;
            }

            return new Hex((int)roundX, (int)roundZ);
        }

        private static long Scaled(int from, int to, int steps, int step) =>
            (((long)from * (steps - step)) + ((long)to * step)) * Scale;

        private static long Nearest(long numerator, long denominator) =>
            FloorDivide((2 * numerator) + denominator, 2 * denominator);

        private static long FloorDivide(long numerator, long denominator)
        {
            long quotient = numerator / denominator;

            if (numerator % denominator != 0 && (numerator < 0) != (denominator < 0))
            {
                quotient--;
            }

            return quotient;
        }

        private static long Magnitude(long value) => value < 0 ? -value : value;
    }
}
