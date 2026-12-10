using System;
using System.Collections.Generic;
using UnityEngine;

//The Notebook's shapes (rounded cards, outlines, marker strokes, pen circles, icons), drawn once in code as white
//sprites with soft (anti-aliased) edges and tinted by the Image that shows them. No texture files to import.
public static class NbSprites
{
    //Sprites are drawn at twice their size in UI units, so they stay crisp on high-DPI screens.
    private const float Scale = 2f;

    private static readonly Dictionary<string, Sprite> Cache = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache()
        => Cache.Clear();

    //A filled rounded rectangle, 9-sliced. Radius in UI units.
    public static Sprite Rounded(float radius)
        => Sliced($"rounded{radius}", radius, (x, y, s) => RoundedBox(x, y, s, s, radius));

    //The outline of a rounded rectangle, 9-sliced, drawn inside the edge (like a CSS border).
    public static Sprite RoundedOutline(float radius, float thickness)
        => Sliced($"outline{radius}_{thickness}", radius, (x, y, s) => Ring(RoundedBox(x, y, s, s, radius) + thickness / 2f, thickness));

    //A rounded rectangle with different corner radii (top-left, top-right, bottom-right, bottom-left), 9-sliced.
    public static Sprite RoundedCorners(float tl, float tr, float br, float bl, float thickness = 0f)
    {
        var max = Mathf.Max(Mathf.Max(tl, tr), Mathf.Max(br, bl));
        return Sliced($"corners{tl}_{tr}_{br}_{bl}_{thickness}", max, (x, y, s) =>
        {
            var d = RoundedBox4(x, y, s, s, tl, tr, br, bl);
            return thickness > 0f ? Ring(d + thickness / 2f, thickness) : d;
        });
    }

    //A soft shadow under sticky notes: a rounded rectangle blurred by `blur` units, 9-sliced.
    public static Sprite SoftShadow(float blur)
    {
        var key = $"shadow{blur}";
        if (Cache.TryGetValue(key, out var cached))
            return cached;

        var border = blur * 2f + 4f;
        var size = Mathf.CeilToInt((border * 2f + 2f) * Scale);
        var tex = NewTexture(size, size);
        var pixels = new Color32[size * size];
        var half = size / Scale / 2f;
        for (var py = 0; py < size; py++)
        for (var px = 0; px < size; px++)
        {
            var x = (px + 0.5f) / Scale - half;
            var y = (py + 0.5f) / Scale - half;
            var d = RoundedBox(x, y, half * 2f - blur * 2f, half * 2f - blur * 2f, 4f);
            var a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((d + blur) / (blur * 2f)));
            pixels[py * size + px] = new Color32(255, 255, 255, (byte)(a * 255));
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        var b = border * Scale;
        return Cache[key] = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f * Scale, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
    }

    //A highlighter stroke: slightly uneven ends and edges, 9-sliced so it can be stretched along a word.
    public static Sprite MarkerStroke()
    {
        const string key = "marker";
        if (Cache.TryGetValue(key, out var cached))
            return cached;

        const float w = 96f, h = 32f, slice = 14f;
        return Cache[key] = Draw(key, w, h, new Vector4(slice, 2, slice, 2), (x, y) =>
        {
            //Wobbly edges, thicker ends: the felt tip rests a moment at each end of the stroke.
            var wobble = 0.8f * Mathf.Sin(x * 0.31f + 1.3f) + 0.5f * Mathf.Sin(x * 0.73f);
            return RoundedBox4(x, y + wobble * 0.3f, w - 2f, h - 3f + wobble, 6f, 10f, 7f, 11f);
        });
    }

    //A hand-drawn pen ellipse ring for a w x h box (winner's name, word count, the 3-2-1 countdown).
    //The line wobbles a little and its ends overlap, as if drawn in one go.
    public static Sprite PenEllipse(float w, float h, float thickness)
    {
        var key = $"ellipse{w:0}_{h:0}_{thickness}";
        if (Cache.TryGetValue(key, out var cached))
            return cached;

        return Cache[key] = Draw(key, w, h, Vector4.zero, (x, y) =>
        {
            var rx = w / 2f - thickness - 1f;
            var ry = h / 2f - thickness - 1f;
            var angle = Mathf.Atan2(y / ry, x / rx);
            //The radius grows slightly around the loop, so the start and end of the line do not meet exactly.
            var grow = 1f + 0.035f * Mathf.Sin(angle * 2f + 0.6f) + 0.02f * (angle + Mathf.PI) / (2f * Mathf.PI);
            return Ring(EllipseDistance(x, y, rx * grow, ry * grow), thickness);
        });
    }

    //A stadium (pill) outline, 9-sliced: the pen loop around the letters being dragged over.
    public static Sprite PillOutline(float height, float thickness)
    {
        var r = height / 2f;
        return Sliced($"pill{height}_{thickness}", r, (x, y, s) => Ring(RoundedBox(x, y, s, s, r) + thickness / 2f, thickness), r * 2f + 4f);
    }

    public static Sprite Circle(float diameter)
        => Draw($"circle{diameter}", diameter, diameter, Vector4.zero, (x, y) => new Vector2(x, y).magnitude - (diameter / 2f - 0.5f));

    public static Sprite CircleOutline(float diameter, float thickness)
        => Draw($"circleOutline{diameter}_{thickness}", diameter, diameter, Vector4.zero,
                (x, y) => Ring(new Vector2(x, y).magnitude - (diameter / 2f - thickness / 2f - 0.5f), thickness));

    //A dashed rounded outline at exactly w x h (dashes do not survive 9-slicing).
    public static Sprite DashedOutline(float w, float h, float radius, float thickness, float dash, float gap)
    {
        var key = $"dashed{w:0}_{h:0}_{radius}_{thickness}_{dash}_{gap}";
        if (Cache.TryGetValue(key, out var cached))
            return cached;

        return Cache[key] = Draw(key, w, h, Vector4.zero, (x, y) =>
        {
            var d = Ring(RoundedBox(x, y, w, h, radius) + thickness / 2f, thickness);
            //Position along the edge: top and bottom edges use x, the sides use y.
            var along = Mathf.Abs(y) > h / 2f - radius ? x + w : y + h;
            var phase = Mathf.Repeat(along, dash + gap);
            return phase < dash ? d : Mathf.Max(d, 1f);
        });
    }

    //The bottom-right half of a square, cut along the diagonal (the "Match my device" preview).
    public static Sprite DiagonalHalf()
        => Draw("diagonalHalf", 64, 64, Vector4.zero, (x, y) => (y - x) * 0.7071f);

    //A tick for checkboxes.
    public static Sprite Check()
        => Draw("check", 24, 24, Vector4.zero, (x, y) =>
            Mathf.Min(Segment(x, y, -8f, 0.5f, -3f, -4.5f), Segment(x, y, -3f, -4.5f, 8f, 6f)) - 2f);

    //The refresh arrow (an open circle with an arrow head), as on the boards.
    public static Sprite Refresh()
        => Draw("refresh", 24, 24, Vector4.zero, (x, y) =>
        {
            var arcAngle = Mathf.Atan2(y, x) * Mathf.Rad2Deg;
            var ring = Mathf.Abs(new Vector2(x, y).magnitude - 8f) - 1f;
            //Leave the arc open at the top right, where the arrow head is.
            if (arcAngle > 10f && arcAngle < 50f)
                ring = Mathf.Max(ring, 1.5f);
            var head = Mathf.Min(Segment(x, y, 8f, 9f, 8f, 3f), Segment(x, y, 8f, 3f, 2f, 3f)) - 1f;
            return Mathf.Min(ring, head);
        });

    //The settings icon: three sliders.
    public static Sprite Sliders()
        => Draw("sliders", 24, 24, Vector4.zero, (x, y) =>
        {
            var d = float.MaxValue;
            foreach (var (cx, knob) in new[] { (-8f, -2f), (0f, 4f), (8f, -4f) })
            {
                d = Mathf.Min(d, Segment(x, y, cx, -9f, cx, 9f) - 1f);
                d = Mathf.Min(d, Segment(x, y, cx - 3f, knob, cx + 3f, knob) - 1f);
            }
            return d;
        });

    //A left arrow for "← Back" and "← Leave" (Kalam has no arrow, and a drawn one matches the pen).
    public static Sprite ArrowLeft()
        => Draw("arrowLeft", 20, 20, Vector4.zero, (x, y) =>
            Mathf.Min(Segment(x, y, -7f, 0f, 7f, 0f), Mathf.Min(Segment(x, y, -7f, 0f, -1.5f, 5.5f), Segment(x, y, -7f, 0f, -1.5f, -5.5f))) - 1.1f);

    //Graph paper: one 28 x 28 cell with its grid line on the top and left edges, to be tiled (RawImage uvRect).
    public static Texture2D GridTile(Color paper, Color line, int cell = 28)
    {
        var size = Mathf.RoundToInt(cell * Scale);
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "GridTile",
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Bilinear,
        };

        var lineWidth = Mathf.RoundToInt(Scale);
        var pixels = new Color32[size * size];
        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
            pixels[y * size + x] = x < lineWidth || y >= size - lineWidth ? line : paper;

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    //---- drawing ----

    //Distance functions take UI-unit coordinates centred on the sprite and return a signed distance
    //(negative inside). Coverage is 1 - distance, clamped, so edges are anti-aliased over one pixel.
    private delegate float Sdf(float x, float y);

    private static Sprite Sliced(string key, float corner, Func<float, float, float, float> sdf, float minSize = 0f)
    {
        if (Cache.TryGetValue(key, out var cached))
            return cached;

        var border = Mathf.Ceil(corner) + 1f;
        var size = Mathf.Max(border * 2f + 2f, minSize);
        return Cache[key] = Draw(key, size, size, new Vector4(border, border, border, border), (x, y) => sdf(x, y, size));
    }

    private static Sprite Draw(string key, float w, float h, Vector4 border, Sdf sdf)
    {
        if (Cache.TryGetValue(key, out var cached))
            return cached;

        var pw = Mathf.CeilToInt(w * Scale);
        var ph = Mathf.CeilToInt(h * Scale);
        var tex = NewTexture(pw, ph);
        tex.name = key;
        var pixels = new Color32[pw * ph];

        for (var py = 0; py < ph; py++)
        for (var px = 0; px < pw; px++)
        {
            var x = (px + 0.5f) / Scale - w / 2f;
            var y = (py + 0.5f) / Scale - h / 2f;
            var coverage = Mathf.Clamp01(0.5f - sdf(x, y) * Scale);
            pixels[py * pw + px] = new Color32(255, 255, 255, (byte)(coverage * 255f));
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        var sprite = Sprite.Create(tex, new Rect(0, 0, pw, ph), new Vector2(0.5f, 0.5f), 100f * Scale, 0, SpriteMeshType.FullRect, border * Scale);
        sprite.name = key;
        return Cache[key] = sprite;
    }

    private static Texture2D NewTexture(int w, int h)
        => new(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };

    private static float Ring(float d, float thickness)
        => Mathf.Abs(d) - thickness / 2f;

    private static float RoundedBox(float x, float y, float w, float h, float r)
    {
        r = Mathf.Min(r, Mathf.Min(w, h) / 2f);
        var qx = Mathf.Abs(x) - w / 2f + r;
        var qy = Mathf.Abs(y) - h / 2f + r;
        return new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
    }

    //y grows upwards (texture space), so "top" corners are those with y > 0.
    private static float RoundedBox4(float x, float y, float w, float h, float tl, float tr, float br, float bl)
    {
        var r = x < 0f ? (y > 0f ? tl : bl) : (y > 0f ? tr : br);
        return RoundedBox(x, y, w, h, r);
    }

    private static float EllipseDistance(float x, float y, float rx, float ry)
    {
        //Good enough for thin rings: the implicit distance scaled by the gradient length.
        var k0 = new Vector2(x / rx, y / ry).magnitude;
        var k1 = new Vector2(x / (rx * rx), y / (ry * ry)).magnitude;
        return k1 < 1e-5f ? -Mathf.Min(rx, ry) : k0 * (k0 - 1f) / k1;
    }

    private static float Segment(float x, float y, float ax, float ay, float bx, float by)
    {
        var p = new Vector2(x - ax, y - ay);
        var ab = new Vector2(bx - ax, by - ay);
        var t = Mathf.Clamp01(Vector2.Dot(p, ab) / ab.sqrMagnitude);
        return (p - ab * t).magnitude;
    }
}
