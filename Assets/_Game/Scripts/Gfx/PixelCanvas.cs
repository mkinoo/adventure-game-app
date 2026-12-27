using System;
using UnityEngine;

namespace VerdantRelics
{
    /// <summary>
    /// Tiny CPU painter used to generate every sprite in the game at startup: anti-aliased signed
    /// distance shapes, gradients, outlines and noise. Coordinates are in pixels, origin bottom-left.
    /// </summary>
    public class PixelCanvas
    {
        public readonly int W, H;
        public readonly Color[] Px;

        public PixelCanvas(int w, int h, Color? clear = null)
        {
            W = w; H = h;
            Px = new Color[w * h];
            var c = clear ?? new Color(0, 0, 0, 0);
            for (int i = 0; i < Px.Length; i++) Px[i] = c;
        }

        public void Blend(int x, int y, Color c)
        {
            if (x < 0 || y < 0 || x >= W || y >= H || c.a <= 0f) return;
            int i = y * W + x;
            var d = Px[i];
            float a = c.a + d.a * (1f - c.a);
            if (a <= 0f) return;
            Px[i] = new Color(
                (c.r * c.a + d.r * d.a * (1f - c.a)) / a,
                (c.g * c.a + d.g * d.a * (1f - c.a)) / a,
                (c.b * c.a + d.b * d.a * (1f - c.a)) / a,
                a);
        }

        /// <summary>
        /// Paint a shape given as a signed distance (pixels, negative inside). The fill callback gets
        /// (x, y, distance) so it can shade by position or by distance to the edge (rim light).
        /// An optional outline is drawn outside the edge.
        /// </summary>
        public void Shape(Func<float, float, float> sdf, Func<float, float, float, Color> fill,
                          RectInt? bounds = null, float outlineWidth = 0f, Color outline = default)
        {
            var b = bounds ?? new RectInt(0, 0, W, H);
            int x0 = Mathf.Max(0, b.xMin), x1 = Mathf.Min(W, b.xMax);
            int y0 = Mathf.Max(0, b.yMin), y1 = Mathf.Min(H, b.yMax);
            for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                float d = sdf(px, py);
                if (outlineWidth > 0f)
                {
                    float od = d - outlineWidth;
                    float oa = Mathf.Clamp01(0.5f - od);
                    if (oa > 0f && d > -1f) Blend(x, y, outline.WithAlpha(outline.a * oa));
                }
                float a = Mathf.Clamp01(0.5f - d);
                if (a <= 0f) continue;
                var c = fill(px, py, d);
                c.a *= a;
                Blend(x, y, c);
            }
        }

        public void Shape(Func<float, float, float> sdf, Color color, RectInt? bounds = null,
                          float outlineWidth = 0f, Color outline = default)
            => Shape(sdf, (_, _, _) => color, bounds, outlineWidth, outline);

        public void VerticalGradient(Color bottom, Color top)
        {
            for (int y = 0; y < H; y++)
            {
                var c = Color.Lerp(bottom, top, y / (float)(H - 1));
                for (int x = 0; x < W; x++) Px[y * W + x] = c;
            }
        }

        public Texture2D ToTexture(TextureWrapMode wrap = TextureWrapMode.Clamp, FilterMode filter = FilterMode.Bilinear)
        {
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = wrap, filterMode = filter };
            // Premultiply-free straight alpha; bleed edge colors into transparent pixels to avoid dark fringes.
            for (int i = 0; i < Px.Length; i++)
                if (Px[i].a <= 0.001f) Px[i] = new Color(Px[i].r, Px[i].g, Px[i].b, 0f);
            t.SetPixels(Px);
            t.Apply(false, true);
            return t;
        }

        public Sprite ToSprite(Vector2 pivot01, float ppu = 100f, TextureWrapMode wrap = TextureWrapMode.Clamp)
        {
            var tex = ToTexture(wrap);
            return Sprite.Create(tex, new Rect(0, 0, W, H), pivot01, ppu, 0, SpriteMeshType.FullRect);
        }
    }

    /// <summary>Signed-distance primitives (pixels).</summary>
    public static class Sdf
    {
        public static float Circle(float x, float y, float cx, float cy, float r)
            => Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r;

        public static float Ellipse(float x, float y, float cx, float cy, float rx, float ry)
        {
            // Cheap approximation: scaled circle distance, good enough for soft shapes.
            float dx = (x - cx) / rx, dy = (y - cy) / ry;
            float k = Mathf.Sqrt(dx * dx + dy * dy);
            return (k - 1f) * Mathf.Min(rx, ry);
        }

        public static float Capsule(float x, float y, float ax, float ay, float bx, float by, float r)
            => Capsule(x, y, ax, ay, bx, by, r, r);

        /// <summary>Tapered capsule: radius ra at A, rb at B.</summary>
        public static float Capsule(float x, float y, float ax, float ay, float bx, float by, float ra, float rb)
        {
            float pax = x - ax, pay = y - ay, bax = bx - ax, bay = by - ay;
            float h = Mathf.Clamp01((pax * bax + pay * bay) / (bax * bax + bay * bay));
            float dx = pax - bax * h, dy = pay - bay * h;
            return Mathf.Sqrt(dx * dx + dy * dy) - Mathf.Lerp(ra, rb, h);
        }

        public static float RoundBox(float x, float y, float cx, float cy, float hw, float hh, float r, float angleDeg = 0f)
        {
            float px = x - cx, py = y - cy;
            if (angleDeg != 0f)
            {
                float a = -angleDeg * Mathf.Deg2Rad, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                float rx = px * ca - py * sa; py = px * sa + py * ca; px = rx;
            }
            float qx = Mathf.Abs(px) - hw + r, qy = Mathf.Abs(py) - hh + r;
            float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        public static float Triangle(float x, float y, Vector2 a, Vector2 b, Vector2 c)
        {
            // Exact triangle SDF (iq).
            Vector2 p = new Vector2(x, y);
            Vector2 e0 = b - a, e1 = c - b, e2 = a - c;
            Vector2 v0 = p - a, v1 = p - b, v2 = p - c;
            Vector2 pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Vector2.Dot(e0, e0));
            Vector2 pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Vector2.Dot(e1, e1));
            Vector2 pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Vector2.Dot(e2, e2));
            float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
            Vector2 d = Vector2.Min(Vector2.Min(
                new Vector2(Vector2.Dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x)),
                new Vector2(Vector2.Dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x))),
                new Vector2(Vector2.Dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x)));
            return -Mathf.Sqrt(d.x) * Mathf.Sign(d.y);
        }

        public static float Union(float a, float b) => Mathf.Min(a, b);
        public static float Subtract(float a, float b) => Mathf.Max(a, -b);

        public static float SmoothUnion(float a, float b, float k)
        {
            float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
            return Mathf.Lerp(b, a, h) - k * h * (1f - h);
        }
    }

    /// <summary>Deterministic value noise; 1D periodic variant for horizontally tiling silhouettes.</summary>
    public static class Noise
    {
        static float Hash(int n)
        {
            n = (n << 13) ^ n;
            return 1f - ((n * (n * n * 15731 + 789221) + 1376312589) & 0x7fffffff) / 1073741824f;
        }

        static float Hash2(int x, int y) => Hash(x * 374761393 + y * 668265263);

        /// <summary>1D value noise in [-1,1], periodic with integer period.</summary>
        public static float Periodic1D(float x, int period, int seed)
        {
            int i = Mathf.FloorToInt(x);
            float f = x - i;
            float u = f * f * (3f - 2f * f);
            int a = ((i % period) + period) % period, b = (((i + 1) % period) + period) % period;
            return Mathf.Lerp(Hash(a + seed * 131), Hash(b + seed * 131), u);
        }

        /// <summary>Fractal periodic noise; base frequency = octaves of the period.</summary>
        public static float PeriodicFbm(float t01, int basePeriod, int octaves, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            int period = basePeriod;
            for (int o = 0; o < octaves; o++)
            {
                sum += Periodic1D(t01 * period, period, seed + o * 17) * amp;
                norm += amp; amp *= 0.5f; period *= 2;
            }
            return sum / norm;
        }

        public static float Value2D(float x, float y, int seed)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            float ux = fx * fx * (3f - 2f * fx), uy = fy * fy * (3f - 2f * fy);
            float a = Hash2(ix + seed, iy), b = Hash2(ix + 1 + seed, iy);
            float c = Hash2(ix + seed, iy + 1), d = Hash2(ix + 1 + seed, iy + 1);
            return Mathf.Lerp(Mathf.Lerp(a, b, ux), Mathf.Lerp(c, d, ux), uy);
        }

        /// <summary>2D value noise that tiles over the given integer periods.</summary>
        public static float TiledValue2D(float x, float y, int px, int py, int seed)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            float ux = fx * fx * (3f - 2f * fx), uy = fy * fy * (3f - 2f * fy);
            int x0 = ((ix % px) + px) % px, x1 = (x0 + 1) % px;
            int y0 = ((iy % py) + py) % py, y1 = (y0 + 1) % py;
            float a = Hash2(x0 + seed, y0), b = Hash2(x1 + seed, y0);
            float c = Hash2(x0 + seed, y1), d = Hash2(x1 + seed, y1);
            return Mathf.Lerp(Mathf.Lerp(a, b, ux), Mathf.Lerp(c, d, ux), uy);
        }

        public static float TiledFbm(float u, float v, int period, int octaves, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            int p = period;
            for (int o = 0; o < octaves; o++)
            {
                sum += TiledValue2D(u * p, v * p, p, p, seed + o * 31) * amp;
                norm += amp; amp *= 0.5f; p *= 2;
            }
            return sum / norm;
        }
    }
}
