namespace GrannyChaos
{
    /// <summary>Who a curse pickup hits. No UnityEngine, so Tools~/LogicTests can check it.</summary>
    internal static class CurseTarget
    {
        /// <summary>
        /// Index of the granny nearest to <paramref name="collector"/> who is on another side, or -1 if there is
        /// none. Only the first <paramref name="count"/> entries (the grannies in play) are looked at.
        /// </summary>
        public static int NearestOpponent(int collector, int count, int[] side, float[] x, float[] y)
        {
            int nearest = -1;
            float nearestDistance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                if (i == collector || side[i] == side[collector]) continue;
                float dx = x[i] - x[collector], dy = y[i] - y[collector], distance = dx * dx + dy * dy;
                if (distance >= nearestDistance) continue;
                nearestDistance = distance;
                nearest = i;
            }
            return nearest;
        }
    }
}
