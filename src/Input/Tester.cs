using System;

namespace KickDesk
{
    internal sealed class TestKeyCounts
    {
        internal int Downs, Ups, Min, Max;
        internal long Total;
        int start;
        bool held;

        internal bool Accept(bool down, bool repeat, int time = 0)
        {
            if ((down && repeat) || held == down)
                return false;
            held = down;
            if (down)
            {
                Downs++;
                start = time;
            }
            else
            {
                int elapsed = Math.Max(0, unchecked(time - start));
                Min = Ups == 0 ? elapsed : Math.Min(Min, elapsed);
                Max = Math.Max(Max, elapsed);
                Total += elapsed;
                Ups++;
            }
            return true;
        }

        internal void Blur()
        {
            held = false;
        }
    }
}
