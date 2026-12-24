using EscMark.Linux.Abstractions;
using EscMark.Workbench.Abstractions.Views.Chrome;

namespace EscMark.Linux.Typography;

/// <summary>
/// Rasterizes monochrome UI icons at exact physical pixel size using 2x2-supersampled 2D signed distance fields.
/// </summary>
internal sealed class SdfIconRasterizer : ISdfIconRasterizer
{
    /// <inheritdoc />
    public void Rasterize(ChromeIcon icon, int size, uint[] destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        float strokePx = Math.Clamp(size * 0.095f, 1.25f, 2.0f);
        float halfStroke = strokePx * 0.5f;
        float invSize = 1f / size;

        for (int py = 0; py < size; py++)
        {
            int rowOffset = py * size;
            for (int px = 0; px < size; px++)
            {
                float alphaSum = 0f;
                for (int sy = 0; sy < 2; sy++)
                {
                    float v = (py + (sy == 0 ? 0.25f : 0.75f)) * invSize;
                    for (int sx = 0; sx < 2; sx++)
                    {
                        float u = (px + (sx == 0 ? 0.25f : 0.75f)) * invSize;
                        alphaSum += EvaluateCoverage(icon, u, v, size, halfStroke);
                    }
                }

                byte a = (byte)MathF.Round(Math.Clamp(alphaSum * 0.25f, 0f, 1f) * 255f);
                destination[rowOffset + px] = ((uint)a << 24) | 0x00FFFFFFu;
            }
        }
    }

    private static float EvaluateCoverage(ChromeIcon icon, float u, float v, int size, float hs)
    {
        float sd = icon switch
        {
            ChromeIcon.Sidebar or ChromeIcon.ViewPreview or ChromeIcon.ViewSplitHorizontal or ChromeIcon.ViewSplitVertical or ChromeIcon.ViewEditor
                => EvaluateViewIcon(icon, u, v, size, hs),
            ChromeIcon.WindowMinimize or ChromeIcon.WindowMaximize or ChromeIcon.WindowClose or ChromeIcon.ChevronUp or ChromeIcon.ChevronDown
                => EvaluateChromeIcon(icon, u, v, size, hs),
            _ => EvaluateActionIcon(icon, u, v, size, hs),
        };

        return Math.Clamp(0.55f - sd, 0f, 1f);
    }

    private static float EvaluateViewIcon(ChromeIcon icon, float u, float v, int size, float hs) => icon switch
    {
        ChromeIcon.Sidebar => EvalSidebar(u, v, size, hs),
        ChromeIcon.ViewPreview => EvalPreview(u, v, size, hs),
        ChromeIcon.ViewSplitHorizontal => EvalSplitH(u, v, size, hs),
        ChromeIcon.ViewSplitVertical => EvalSplitV(u, v, size, hs),
        ChromeIcon.ViewEditor => EvalPencil(u, v, size, hs),
        _ => 10f,
    };

    private static float EvaluateChromeIcon(ChromeIcon icon, float u, float v, int size, float hs) => icon switch
    {
        ChromeIcon.WindowMinimize => Stroke(SdSegment(u, v, 0.18f, 0.54f, 0.82f, 0.54f) * size, hs),
        ChromeIcon.WindowMaximize => Stroke(MathF.Abs(SdRoundedBox(u - 0.5f, v - 0.5f, 0.34f, 0.34f, 0.08f)) * size, hs),
        ChromeIcon.WindowClose => MathF.Min(
            Stroke(SdSegment(u, v, 0.20f, 0.20f, 0.80f, 0.80f) * size, hs),
            Stroke(SdSegment(u, v, 0.80f, 0.20f, 0.20f, 0.80f) * size, hs)),
        ChromeIcon.ChevronUp => MathF.Min(
            Stroke(SdSegment(u, v, 0.22f, 0.64f, 0.50f, 0.34f) * size, hs),
            Stroke(SdSegment(u, v, 0.50f, 0.34f, 0.78f, 0.64f) * size, hs)),
        ChromeIcon.ChevronDown => MathF.Min(
            Stroke(SdSegment(u, v, 0.22f, 0.36f, 0.50f, 0.66f) * size, hs),
            Stroke(SdSegment(u, v, 0.50f, 0.66f, 0.78f, 0.36f) * size, hs)),
        _ => 10f,
    };

    private static float EvaluateActionIcon(ChromeIcon icon, float u, float v, int size, float hs) => icon switch
    {
        ChromeIcon.Search => EvalSearch(u, v, size, hs),
        ChromeIcon.Links => EvalLink(u, v, size, hs),
        ChromeIcon.Theme => EvalContrast(u, v, size, hs),
        ChromeIcon.DarkMode => EvalMoon(u, v, size, hs),
        ChromeIcon.LightMode => EvalSun(u, v, size, hs),
        ChromeIcon.Help => EvalHelp(u, v, size, hs),
        ChromeIcon.Save => EvalSave(u, v, size, hs),
        ChromeIcon.Copy => EvalCopy(u, v, size, hs),
        ChromeIcon.Check => EvalCheck(u, v, size, hs),
        ChromeIcon.TableFormat => EvalTableFormat(u, v, size, hs),
        _ => 10f,
    };

    private static float EvalSidebar(float u, float v, int size, float hs)
    {
        float box = Stroke(MathF.Abs(SdRoundedBox(u - 0.5f, v - 0.5f, 0.40f, 0.34f, 0.10f)) * size, hs);
        float divider = Stroke(SdSegment(u, v, 0.37f, 0.18f, 0.37f, 0.82f) * size, hs * 0.9f);
        float line1 = Stroke(SdSegment(u, v, 0.19f, 0.38f, 0.28f, 0.38f) * size, hs * 0.75f);
        float line2 = Stroke(SdSegment(u, v, 0.19f, 0.54f, 0.28f, 0.54f) * size, hs * 0.75f);
        return MathF.Min(MathF.Min(box, divider), MathF.Min(line1, line2));
    }

    private static float EvalPreview(float u, float v, int size, float hs)
    {
        float box = Stroke(MathF.Abs(SdRoundedBox(u - 0.5f, v - 0.5f, 0.38f, 0.34f, 0.10f)) * size, hs);
        float l1 = Stroke(SdSegment(u, v, 0.26f, 0.36f, 0.74f, 0.36f) * size, hs * 0.85f);
        float l2 = Stroke(SdSegment(u, v, 0.26f, 0.52f, 0.74f, 0.52f) * size, hs * 0.85f);
        float l3 = Stroke(SdSegment(u, v, 0.26f, 0.68f, 0.56f, 0.68f) * size, hs * 0.85f);
        return MathF.Min(MathF.Min(box, l1), MathF.Min(l2, l3));
    }

    private static float EvalSplitH(float u, float v, int size, float hs)
        => MathF.Min(
            Stroke(MathF.Abs(SdRoundedBox(u - 0.5f, v - 0.5f, 0.40f, 0.34f, 0.10f)) * size, hs),
            Stroke(SdSegment(u, v, 0.50f, 0.18f, 0.50f, 0.82f) * size, hs * 0.9f));

    private static float EvalSplitV(float u, float v, int size, float hs)
        => MathF.Min(
            Stroke(MathF.Abs(SdRoundedBox(u - 0.5f, v - 0.5f, 0.40f, 0.34f, 0.10f)) * size, hs),
            Stroke(SdSegment(u, v, 0.12f, 0.50f, 0.88f, 0.50f) * size, hs * 0.9f));

    private static float EvalPencil(float u, float v, int size, float hs)
    {
        float s1 = Stroke(SdSegment(u, v, 0.22f, 0.66f, 0.66f, 0.22f) * size, hs * 0.9f);
        float s2 = Stroke(SdSegment(u, v, 0.34f, 0.78f, 0.78f, 0.34f) * size, hs * 0.9f);
        float cap = Stroke(SdSegment(u, v, 0.66f, 0.22f, 0.78f, 0.34f) * size, hs * 0.9f);
        float tip1 = Stroke(SdSegment(u, v, 0.22f, 0.66f, 0.16f, 0.84f) * size, hs * 0.9f);
        float tip2 = Stroke(SdSegment(u, v, 0.34f, 0.78f, 0.16f, 0.84f) * size, hs * 0.9f);
        float rule = Stroke(SdSegment(u, v, 0.52f, 0.84f, 0.86f, 0.84f) * size, hs * 0.9f);
        return MathF.Min(MathF.Min(MathF.Min(s1, s2), MathF.Min(cap, rule)), MathF.Min(tip1, tip2));
    }

    private static float EvalSearch(float u, float v, int size, float hs)
        => MathF.Min(
            Stroke(MathF.Abs(SdCircle(u - 0.44f, v - 0.44f, 0.27f)) * size, hs),
            Stroke(SdSegment(u, v, 0.64f, 0.64f, 0.86f, 0.86f) * size, hs * 1.05f));

    private static float EvalLink(float u, float v, int size, float hs)
    {
        float leftLoop = u > 0.38f && MathF.Abs(v - 0.50f) < 0.12f
            ? 10f
            : Stroke(MathF.Abs(SdRoundedBox(u - 0.30f, v - 0.50f, 0.22f, 0.17f, 0.16f)) * size, hs);
        float rightLoop = u < 0.62f && MathF.Abs(v - 0.50f) < 0.12f
            ? 10f
            : Stroke(MathF.Abs(SdRoundedBox(u - 0.70f, v - 0.50f, 0.22f, 0.17f, 0.16f)) * size, hs);
        float bridge = Stroke(SdSegment(u, v, 0.36f, 0.50f, 0.64f, 0.50f) * size, hs * 0.95f);
        return MathF.Min(MathF.Min(leftLoop, rightLoop), bridge);
    }

    private static float EvalMoon(float u, float v, int size, float hs)
    {
        float crescent = MathF.Max(SdCircle(u - 0.50f, v - 0.52f, 0.35f), -SdCircle(u - 0.67f, v - 0.35f, 0.29f));
        return Stroke(MathF.Abs(crescent) * size, hs * 0.95f);
    }

    private static float EvalSun(float u, float v, int size, float hs)
    {
        float d = Stroke(MathF.Abs(SdCircle(u - 0.50f, v - 0.50f, 0.18f)) * size, hs);
        for (int i = 0; i < 8; i++)
        {
            float angle = i * (MathF.PI * 0.25f);
            float cos = MathF.Cos(angle);
            float sin = MathF.Sin(angle);
            float ray = Stroke(SdSegment(u, v, 0.50f + (cos * 0.31f), 0.50f + (sin * 0.31f), 0.50f + (cos * 0.42f), 0.50f + (sin * 0.42f)) * size, hs * 0.9f);
            if (ray < d)
            {
                d = ray;
            }
        }

        return d;
    }

    private static float EvalContrast(float u, float v, int size, float hs)
        => MathF.Min(
            Stroke(MathF.Abs(SdCircle(u - 0.50f, v - 0.50f, 0.36f)) * size, hs),
            MathF.Max(SdCircle(u - 0.50f, v - 0.50f, 0.34f), u - 0.50f) * size);

    private static float EvalHelp(float u, float v, int size, float hs)
    {
        float circle = Stroke(MathF.Abs(SdCircle(u - 0.50f, v - 0.50f, 0.39f)) * size, hs * 0.95f);
        float arc = v > 0.43f && u < 0.50f ? 10f : Stroke(MathF.Abs(SdCircle(u - 0.50f, v - 0.39f, 0.12f)) * size, hs * 0.85f);
        float stem = Stroke(SdSegment(u, v, 0.50f, 0.51f, 0.50f, 0.59f) * size, hs * 0.85f);
        float dot = SdCircle(u - 0.50f, v - 0.72f, 0.045f) * size;
        return MathF.Min(MathF.Min(circle, arc), MathF.Min(stem, dot));
    }

    private static float EvalSave(float u, float v, int size, float hs)
    {
        float outer = Stroke(MathF.Abs(SdRoundedBox(u - 0.50f, v - 0.50f, 0.36f, 0.36f, 0.08f)) * size, hs);
        float topSlot = Stroke(MathF.Abs(SdRoundedBox(u - 0.46f, v - 0.27f, 0.16f, 0.11f, 0.03f)) * size, hs * 0.8f);
        float bottomArea = Stroke(MathF.Abs(SdRoundedBox(u - 0.50f, v - 0.69f, 0.21f, 0.14f, 0.04f)) * size, hs * 0.8f);
        return MathF.Min(outer, MathF.Min(topSlot, bottomArea));
    }

    private static float EvalCopy(float u, float v, int size, float hs)
    {
        float front = Stroke(MathF.Abs(SdRoundedBox(u - 0.59f, v - 0.59f, 0.25f, 0.27f, 0.08f)) * size, hs * 0.92f);
        float back = u > 0.32f && v > 0.30f ? 10f : Stroke(MathF.Abs(SdRoundedBox(u - 0.39f, v - 0.39f, 0.25f, 0.27f, 0.08f)) * size, hs * 0.92f);
        return MathF.Min(front, back);
    }

    private static float EvalCheck(float u, float v, int size, float hs)
        => MathF.Min(
            Stroke(SdSegment(u, v, 0.18f, 0.54f, 0.41f, 0.76f) * size, hs * 1.05f),
            Stroke(SdSegment(u, v, 0.41f, 0.76f, 0.84f, 0.28f) * size, hs * 1.05f));

    private static float EvalTableFormat(float u, float v, int size, float hs)
    {
        float box = Stroke(MathF.Abs(SdRoundedBox(u - 0.5f, v - 0.5f, 0.37f, 0.33f, 0.08f)) * size, hs * 0.92f);
        float hLine = Stroke(SdSegment(u, v, 0.15f, 0.40f, 0.85f, 0.40f) * size, hs * 0.85f);
        float v1 = Stroke(SdSegment(u, v, 0.40f, 0.19f, 0.40f, 0.81f) * size, hs * 0.85f);
        float v2 = Stroke(SdSegment(u, v, 0.65f, 0.19f, 0.65f, 0.81f) * size, hs * 0.85f);
        return MathF.Min(MathF.Min(box, hLine), MathF.Min(v1, v2));
    }

    private static float Stroke(float distPx, float halfStrokePx) => distPx - halfStrokePx;

    private static float SdCircle(float x, float y, float r) => MathF.Sqrt((x * x) + (y * y)) - r;

    private static float SdRoundedBox(float px, float py, float bx, float by, float r)
    {
        float qx = MathF.Abs(px) - bx + r;
        float qy = MathF.Abs(py) - by + r;
        float outside = MathF.Sqrt((MathF.Max(qx, 0f) * MathF.Max(qx, 0f)) + (MathF.Max(qy, 0f) * MathF.Max(qy, 0f)));
        float inside = MathF.Min(MathF.Max(qx, qy), 0f);
        return outside + inside - r;
    }

    private static float SdSegment(float px, float py, float ax, float ay, float bx, float by)
    {
        float pax = px - ax;
        float pay = py - ay;
        float bax = bx - ax;
        float bay = by - ay;
        float denom = (bax * bax) + (bay * bay);
        float h = denom > 1e-6f ? Math.Clamp(((pax * bax) + (pay * bay)) / denom, 0f, 1f) : 0f;
        float dx = pax - (bax * h);
        float dy = pay - (bay * h);
        return MathF.Sqrt((dx * dx) + (dy * dy));
    }
}
