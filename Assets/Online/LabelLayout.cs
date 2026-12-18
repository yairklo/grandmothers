using System;

// Pure layout solver for world-space player name tags (TeamLabels).
// Keeps every active label inside the playfield and separates overlapping pairs
// vertically so names never overlap each other or sit off-screen.
internal struct LabelBox
{
    public float x, y, width, height;
    public bool active;
}

internal static class LabelLayout
{
    public const float MinX = -46.5f, MaxX = 46.5f;
    public const float MinY = -26.0f, MaxY = 25.5f;
    public const float PadX = 0.4f, PadY = 0.35f;

    public static void Resolve(LabelBox[] boxes)
    {
        if (boxes == null || boxes.Length == 0) return;
        var order = new int[boxes.Length];
        int count = 0;
        for (int i = 0; i < boxes.Length; i++)
        {
            if (!boxes[i].active) continue;
            float halfW = boxes[i].width * 0.5f;
            float halfH = boxes[i].height * 0.5f;
            boxes[i].x = Clamp(boxes[i].x, MinX + halfW, MaxX - halfW);
            boxes[i].y = Clamp(boxes[i].y, MinY + halfH, MaxY - halfH);
            order[count++] = i;
        }
        if (count < 2) return;

        // Sort active labels bottom-to-top, breaking ties by slot index.
        for (int a = 1; a < count; a++)
        {
            int key = order[a], b = a - 1;
            while (b >= 0 && (boxes[order[b]].y > boxes[key].y ||
                (boxes[order[b]].y == boxes[key].y && order[b] > key)))
            {
                order[b + 1] = order[b];
                b--;
            }
            order[b + 1] = key;
        }

        // First: gentle symmetric separation for overlapping pairs away from screen edges.
        for (int pass = 0; pass < 4; pass++)
        {
            for (int a = 0; a < count; a++)
            {
                int i = order[a];
                for (int b = a + 1; b < count; b++)
                {
                    int j = order[b];
                    if (!OverlapX(boxes[i], boxes[j])) continue;
                    float reqY = (boxes[i].height + boxes[j].height) * 0.5f + PadY;
                    float overlap = reqY - (boxes[j].y - boxes[i].y);
                    if (overlap <= 0.001f) continue;
                    float half = overlap * 0.5f;
                    boxes[i].y = Math.Max(MinY + boxes[i].height * 0.5f, boxes[i].y - half);
                    boxes[j].y = Math.Min(MaxY - boxes[j].height * 0.5f, boxes[j].y + half);
                }
            }
        }

        // Forward sweep (bottom-to-top): push upper overlapping labels up.
        for (int a = 0; a < count; a++)
        {
            int j = order[a];
            float upLimit = MaxY - boxes[j].height * 0.5f;
            for (int b = 0; b < a; b++)
            {
                int i = order[b];
                if (!OverlapX(boxes[i], boxes[j])) continue;
                float minY = boxes[i].y + (boxes[i].height + boxes[j].height) * 0.5f + PadY;
                if (boxes[j].y < minY) boxes[j].y = Math.Min(upLimit, minY);
            }
        }

        // Backward sweep (top-to-bottom): if upper labels hit the ceiling, push lower ones down.
        for (int a = count - 1; a >= 0; a--)
        {
            int i = order[a];
            float downLimit = MinY + boxes[i].height * 0.5f;
            for (int b = count - 1; b > a; b--)
            {
                int j = order[b];
                if (!OverlapX(boxes[i], boxes[j])) continue;
                float maxY = boxes[j].y - (boxes[i].height + boxes[j].height) * 0.5f - PadY;
                if (boxes[i].y > maxY) boxes[i].y = Math.Max(downLimit, maxY);
            }
        }
    }

    private static bool OverlapX(LabelBox a, LabelBox b) =>
        Math.Abs(a.x - b.x) < (a.width + b.width) * 0.5f + PadX;

    private static float Clamp(float value, float min, float max) =>
        value < min ? min : value > max ? max : value;
}
