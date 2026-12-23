using System;
using System.Collections.Generic;

namespace BossLiveMapMod.V2
{
    // The map can contain hundreds of units. Reserve a small grid of cells
    // rather than comparing every name against every other marker.
    internal sealed class LabelGrid
    {
        private readonly HashSet<long> occupied = new HashSet<long>();
        private static int Column(float x) => (int)Math.Floor(x / 16);
        private static int Row(float y) => (int)Math.Floor(y / 8);
        private static long Cell(int x, int y) => ((long)x << 32) | (uint)y;

        public void Clear() => occupied.Clear();

        public void Reserve(float x, float y, float rx, float ry) =>
            Fill(Column(x - rx), Row(y - ry), Column(x + rx), Row(y + ry));

        public void ReserveIcon(float x, float y, bool portrait)
        {
            float radius = portrait ? 16f : 9f;
            Fill(Column(x - radius), Row(y - radius), Column(x + radius), Row(y + radius));
        }

        public bool TryLabel(float x, float top, float width, float height)
        {
            int left = Column(x - width * .5f);
            int right = Column(x + width * .5f);
            int bottom = Row(top - height);
            int upper = Row(top);
            for (int row = bottom; row <= upper; row++)
                for (int column = left; column <= right; column++)
                    if (occupied.Contains(Cell(column, row))) return false;
            Fill(left, bottom, right, upper);
            return true;
        }

        private void Fill(int left, int bottom, int right, int top)
        {
            for (int row = bottom; row <= top; row++)
                for (int column = left; column <= right; column++)
                    occupied.Add(Cell(column, row));
        }
    }
}
