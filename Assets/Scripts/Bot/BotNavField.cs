using System;

internal enum BotStep { None, Up, Down, Left, Right }

// A walking map of the field on the granny's own step grid: which spots her
// body fits in (walls, the river, bushes) and how many steps each spot is from
// the goal flag. The river only lets her through at the bridge, so the
// distances lead her to the bridge row before she reaches the river and along
// it across. Moving up or down inside a car lane costs extra, so she changes
// rows on the grass and crosses each road straight.
//
// Pure C#: BotGrannyInput fills it with Physics2D queries, Tools~/BotTests
// with a model of the scene.
internal sealed class BotNavField
{
    public const float Unreachable = float.PositiveInfinity;
    private const int Horizontal = 10, Vertical = 12, VerticalInLane = 60;

    private readonly float originX, originY, cell;
    private readonly int iMin, jMin, width, height;
    private readonly bool[] blocked;
    private readonly int[] verticalCost;
    private readonly bool[] goal;
    private readonly int[] dist;
    private int[] heap = new int[256], heapKey = new int[256];
    private int heapCount;

    public float GoalX { get; }
    public int Forward { get; }

    // origin: a spot she can stand on (her start); cell: her step length.
    public BotNavField(float originX, float originY, float cell, float minX, float maxX, float minY,
        float maxY, float goalX, int forward, Func<float, float, bool> isBlocked, Func<float, bool> inLane)
    {
        this.originX = originX;
        this.originY = originY;
        this.cell = cell;
        GoalX = goalX;
        Forward = forward;
        iMin = (int)Math.Floor((minX - originX) / cell);
        jMin = (int)Math.Floor((minY - originY) / cell);
        width = (int)Math.Ceiling((maxX - originX) / cell) - iMin + 1;
        height = (int)Math.Ceiling((maxY - originY) / cell) - jMin + 1;
        blocked = new bool[width * height];
        goal = new bool[width];
        verticalCost = new int[width];
        dist = new int[width * height];
        for (int i = 0; i < width; i++)
        {
            float x = X(i);
            goal[i] = forward * (x - goalX) >= 0;
            verticalCost[i] = inLane != null && inLane(x) ? VerticalInLane : Vertical;
            for (int j = 0; j < height; j++) blocked[j * width + i] = isBlocked(x, Y(j));
        }
        Recompute();
    }

    private float X(int i) => originX + (i + iMin) * cell;
    private float Y(int j) => originY + (j + jMin) * cell;
    private int I(float x) => (int)Math.Round((x - originX) / cell) - iMin;
    private int J(float y) => (int)Math.Round((y - originY) / cell) - jMin;
    private bool Inside(int i, int j) => i >= 0 && j >= 0 && i < width && j < height;

    public bool Passable(float x, float y)
    {
        int i = I(x), j = J(y);
        return Inside(i, j) && !blocked[j * width + i];
    }

    // Steps to the goal from here, or Unreachable.
    public float Distance(float x, float y)
    {
        int c = Nearest(x, y);
        return c < 0 || dist[c] == int.MaxValue ? Unreachable : dist[c] / (float)Horizontal;
    }

    // Mark a spot she bumped into but the map thought open, and re-route.
    public void Block(float x, float y)
    {
        int i = I(x), j = J(y);
        if (!Inside(i, j) || blocked[j * width + i]) return;
        blocked[j * width + i] = true;
        Recompute();
    }

    // The step that brings her closest to the goal, or None at (or cut off from) the goal.
    public BotStep BestMove(float x, float y)
    {
        int c = Nearest(x, y);
        if (c < 0 || dist[c] == 0 || dist[c] == int.MaxValue) return BotStep.None;
        int i = c % width, j = c / width;
        BotStep best = BotStep.None;
        int bestDist = dist[c];
        // Forward first, so ties go along the road rather than up or down it.
        Try(i + Forward, j, Forward > 0 ? BotStep.Right : BotStep.Left, ref best, ref bestDist);
        Try(i, j + 1, BotStep.Up, ref best, ref bestDist);
        Try(i, j - 1, BotStep.Down, ref best, ref bestDist);
        Try(i - Forward, j, Forward > 0 ? BotStep.Left : BotStep.Right, ref best, ref bestDist);
        return best;
    }

    // The same for a granny whose steps are longer than this map's cells (Turbo
    // Hops): only where she lands counts. None if no hop brings her closer.
    public BotStep BestMove(float x, float y, float hop)
    {
        if (Math.Abs(hop - cell) < cell * 0.05f) return BestMove(x, y);
        int c = Nearest(x, y);
        if (c < 0 || dist[c] == 0 || dist[c] == int.MaxValue) return BotStep.None;
        BotStep best = BotStep.None;
        int bestDist = dist[c];
        Try(I(x + Forward * hop), J(y), Forward > 0 ? BotStep.Right : BotStep.Left, ref best, ref bestDist);
        Try(I(x), J(y + hop), BotStep.Up, ref best, ref bestDist);
        Try(I(x), J(y - hop), BotStep.Down, ref best, ref bestDist);
        Try(I(x - Forward * hop), J(y), Forward > 0 ? BotStep.Left : BotStep.Right, ref best, ref bestDist);
        return best;
    }

    private void Try(int i, int j, BotStep step, ref BotStep best, ref int bestDist)
    {
        if (!Inside(i, j)) return;
        int d = dist[j * width + i];
        if (blocked[j * width + i] || d >= bestDist) return;
        best = step;
        bestDist = d;
    }

    // Her cell, or the closest open one around it if physics left her between cells.
    private int Nearest(float x, float y)
    {
        int ci = I(x), cj = J(y);
        int best = -1;
        float bestD = float.MaxValue;
        for (int dj = -1; dj <= 1; dj++)
        for (int di = -1; di <= 1; di++)
        {
            int i = ci + di, j = cj + dj;
            if (!Inside(i, j) || blocked[j * width + i]) continue;
            float dx = X(i) - x, dy = Y(j) - y, d = dx * dx + dy * dy;
            if (d < bestD)
            {
                bestD = d;
                best = j * width + i;
            }
        }
        return best;
    }

    private void Recompute()
    {
        for (int k = 0; k < dist.Length; k++) dist[k] = int.MaxValue;
        heapCount = 0;
        for (int i = 0; i < width; i++)
        {
            if (!goal[i]) continue;
            for (int j = 0; j < height; j++)
            {
                int c = j * width + i;
                if (blocked[c]) continue;
                dist[c] = 0;
                Push(c);
            }
        }
        while (heapCount > 0)
        {
            int c = Pop(out int d);
            if (d > dist[c]) continue;
            int i = c % width, j = c / width;
            Relax(i + 1, j, d + Horizontal);
            Relax(i - 1, j, d + Horizontal);
            Relax(i, j + 1, d + verticalCost[i]);
            Relax(i, j - 1, d + verticalCost[i]);
        }
    }

    private void Relax(int i, int j, int d)
    {
        if (!Inside(i, j)) return;
        int c = j * width + i;
        if (blocked[c] || d >= dist[c]) return;
        dist[c] = d;
        Push(c);
    }

    // Binary min-heap of (distance, cell) pairs; entries made stale by a later,
    // shorter distance are skipped when popped.
    private void Push(int c)
    {
        if (heapCount == heap.Length)
        {
            Array.Resize(ref heap, heap.Length * 2);
            Array.Resize(ref heapKey, heap.Length);
        }
        int key = dist[c], k = heapCount++;
        while (k > 0)
        {
            int parent = (k - 1) / 2;
            if (heapKey[parent] <= key) break;
            heap[k] = heap[parent];
            heapKey[k] = heapKey[parent];
            k = parent;
        }
        heap[k] = c;
        heapKey[k] = key;
    }

    private int Pop(out int key)
    {
        int top = heap[0];
        key = heapKey[0];
        int last = heap[--heapCount], lastKey = heapKey[heapCount];
        int k = 0;
        while (true)
        {
            int child = 2 * k + 1;
            if (child >= heapCount) break;
            if (child + 1 < heapCount && heapKey[child + 1] < heapKey[child]) child++;
            if (heapKey[child] >= lastKey) break;
            heap[k] = heap[child];
            heapKey[k] = heapKey[child];
            k = child;
        }
        heap[k] = last;
        heapKey[k] = lastKey;
        return top;
    }
}
