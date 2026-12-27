using Unity.Scripting.LifecycleManagement;
using System.Collections.Generic;
using UnityEngine;

namespace VerdantRelics
{
    /// <summary>
    /// Generates and caches every sprite the game uses, painted from the Palette at startup.
    /// The cache is static on purpose (textures survive a scene reload); it holds no run state.
    /// </summary>
    [AutoStaticsCleanup] // statics reset on entering Play mode, even without a domain reload
    public static partial class Art
    {
        public const float PPU = 100f;
        static readonly Dictionary<string, Sprite> Cache = new();

        static Sprite Get(string key, System.Func<Sprite> make)
        {
            if (Cache.TryGetValue(key, out var s) && s != null) return s;
            s = make();
            s.name = key;
            s.texture.name = key;
            Cache[key] = s;
            return s;
        }

        // Shading helper: top-left key light, cool shadow bounce, rim near the edge.
        static Color Shade(Color baseC, float x, float y, float cx, float cy, float w, float h, float d, float rim = 0.12f)
        {
            float lx = (x - cx) / Mathf.Max(1f, w), ly = (y - cy) / Mathf.Max(1f, h);
            float light = Mathf.Clamp(0.5f + 0.55f * ly - 0.35f * lx, 0f, 1f);
            var lit = Color.Lerp(Color.Lerp(baseC, Palette.Shadow, 0.35f), Color.Lerp(baseC, Palette.SunCore, 0.18f), light);
            float edge = Mathf.Clamp01(1f + d / 3f); // 1 at the edge, 0 deeper inside
            return Color.Lerp(lit, Color.Lerp(baseC, Palette.Shadow, 0.6f), edge * rim * 4f);
        }

        // ------------------------------------------------------------------ Explorer
        public static Sprite Torso => Get("torso", () =>
        {
            var c = new PixelCanvas(56, 66);
            c.Shape((x, y) => Sdf.RoundBox(x, y, 28, 34, 22, 30, 11),
                (x, y, d) => Shade(Palette.Khaki, x, y, 28, 34, 22, 30, d), outlineWidth: 2.5f, outline: Palette.Shadow);
            // Belt
            c.Shape((x, y) => Sdf.RoundBox(x, y, 28, 9, 21, 4, 2), Palette.Boot);
            c.Shape((x, y) => Sdf.RoundBox(x, y, 33, 9, 4, 3.5f, 1), Palette.Relic);
            // Pocket + collar
            c.Shape((x, y) => Sdf.RoundBox(x, y, 36, 42, 6, 6, 2), Palette.KhakiDark.WithAlpha(0.8f));
            c.Shape((x, y) => Sdf.Triangle(x, y, new Vector2(18, 64), new Vector2(38, 64), new Vector2(28, 52)), Palette.Skin);
            return c.ToSprite(new Vector2(0.5f, 0.06f), PPU);
        });

        public static Sprite Head => Get("head", () =>
        {
            var c = new PixelCanvas(50, 50);
            c.Shape((x, y) => Sdf.SmoothUnion(Sdf.Circle(x, y, 24, 23, 19), Sdf.Circle(x, y, 40, 20, 6), 4f),
                (x, y, d) => Shade(Palette.Skin, x, y, 24, 23, 19, 19, d), outlineWidth: 2.5f, outline: Palette.Shadow);
            c.Shape((x, y) => Sdf.Circle(x, y, 33, 26, 2.6f), Palette.Shadow);                   // eye
            c.Shape((x, y) => Sdf.Circle(x, y, 33.8f, 26.8f, 0.9f), Palette.UiParchment);          // eye glint
            c.Shape((x, y) => Sdf.Capsule(x, y, 30, 15, 37, 14, 1.2f), Palette.KhakiDark);        // smile
            c.Shape((x, y) => Sdf.Ellipse(x, y, 27, 19, 4, 2.5f), Palette.Scarf.WithAlpha(0.25f)); // cheek
            return c.ToSprite(new Vector2(0.45f, 0.05f), PPU);
        });

        public static Sprite Hat => Get("hat", () =>
        {
            var c = new PixelCanvas(76, 36);
            c.Shape((x, y) => Sdf.Ellipse(x, y, 38, 9, 35, 6), (x, y, d) => Shade(Palette.KhakiDark, x, y, 38, 9, 35, 6, d),
                outlineWidth: 2.5f, outline: Palette.Shadow);
            c.Shape((x, y) => Sdf.RoundBox(x, y, 38, 20, 19, 12, 8), (x, y, d) => Shade(Palette.KhakiDark, x, y, 38, 20, 19, 12, d),
                outlineWidth: 2.5f, outline: Palette.Shadow);
            c.Shape((x, y) => Sdf.RoundBox(x, y, 38, 13, 19, 3, 1), Palette.Scarf);
            return c.ToSprite(new Vector2(0.5f, 0.15f), PPU);
        });

        public static Sprite Leg => Get("leg", () =>
        {
            var c = new PixelCanvas(26, 66);
            c.Shape((x, y) => Sdf.Capsule(x, y, 13, 56, 12, 16, 8, 6.5f),
                (x, y, d) => Shade(Palette.KhakiDark, x, y, 13, 36, 8, 30, d), outlineWidth: 2.5f, outline: Palette.Shadow);
            c.Shape((x, y) => Sdf.RoundBox(x, y, 15, 7, 10, 6, 3), (x, y, d) => Shade(Palette.Boot, x, y, 15, 7, 10, 6, d),
                outlineWidth: 2.5f, outline: Palette.Shadow);
            return c.ToSprite(new Vector2(0.5f, 0.9f), PPU);
        });

        public static Sprite Arm => Get("arm", () =>
        {
            var c = new PixelCanvas(22, 52);
            c.Shape((x, y) => Sdf.Capsule(x, y, 11, 44, 11, 14, 6.5f, 5f),
                (x, y, d) => Shade(Palette.Khaki, x, y, 11, 30, 6, 20, d), outlineWidth: 2.5f, outline: Palette.Shadow);
            c.Shape((x, y) => Sdf.Circle(x, y, 11, 9, 5.5f), (x, y, d) => Shade(Palette.Skin, x, y, 11, 9, 5, 5, d),
                outlineWidth: 2.5f, outline: Palette.Shadow);
            return c.ToSprite(new Vector2(0.5f, 0.88f), PPU);
        });

        public static Sprite Backpack => Get("pack", () =>
        {
            var c = new PixelCanvas(34, 46);
            c.Shape((x, y) => Sdf.RoundBox(x, y, 17, 23, 13, 19, 7), (x, y, d) => Shade(Palette.Bark, x, y, 17, 23, 13, 19, d),
                outlineWidth: 2.5f, outline: Palette.Shadow);
            c.Shape((x, y) => Sdf.RoundBox(x, y, 17, 32, 12, 5, 3), Palette.BarkLight);
            c.Shape((x, y) => Sdf.Ellipse(x, y, 17, 4, 15, 5), Palette.Scarf); // bedroll
            return c.ToSprite(new Vector2(0.5f, 0.5f), PPU);
        });

        public static Sprite ScarfTail => Get("scarf", () =>
        {
            var c = new PixelCanvas(40, 18);
            c.Shape((x, y) => Sdf.Triangle(x, y, new Vector2(3, 13), new Vector2(3, 4), new Vector2(38, 7)), Palette.Scarf,
                outlineWidth: 2f, outline: Palette.Shadow);
            return c.ToSprite(new Vector2(0.05f, 0.5f), PPU);
        });

        // ------------------------------------------------------------------ Ground
        /// <summary>Grass strip; tiles horizontally. Surface line at pivot.</summary>
        public static Sprite GrassStrip => Get("grass", () =>
        {
            const int w = 256, h = 80, surface = 48;
            var c = new PixelCanvas(w, h);
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)w;
                float top = surface + 4f * Noise.PeriodicFbm(u, 8, 3, 7);
                for (int y = 0; y < h; y++)
                {
                    float d = y - top;
                    if (d > 0.5f) continue;
                    float depth = Mathf.Clamp01((top - y) / surface);
                    var col = Color.Lerp(Palette.Moss, Palette.Loam, Mathf.SmoothStep(0.15f, 0.55f, depth));
                    col = Color.Lerp(col, Palette.SunCore, Mathf.Clamp01(1f - (top - y) / 6f) * 0.25f); // sunlit lip
                    col *= 0.92f + 0.08f * Noise.TiledFbm(u, y / (float)h, 16, 2, 3);
                    col.a = Mathf.Clamp01(0.5f - d);
                    c.Blend(x, y, col);
                }
            }
            // Blades
            var rnd = new System.Random(11);
            for (int i = 0; i < 70; i++)
            {
                float bx = (float)rnd.NextDouble() * w, len = 10 + (float)rnd.NextDouble() * 22, lean = ((float)rnd.NextDouble() - 0.5f) * 10f;
                var col = Color.Lerp(Palette.MossDark, Palette.Moss, (float)rnd.NextDouble());
                for (int k = -1; k <= 1; k++) // wrap for tiling
                {
                    float ox = bx + k * w;
                    c.Shape((x, y) => Sdf.Capsule(x, y, ox, surface - 2, ox + lean, surface + len, 2.2f, 0.4f), col,
                        new RectInt((int)ox - 12, surface - 4, 26, (int)len + 8));
                }
            }
            return Sprite.Create(c.ToTexture(TextureWrapMode.Repeat), new Rect(0, 0, w, h), new Vector2(0f, surface / (float)h), PPU, 0, SpriteMeshType.FullRect);
        });

        /// <summary>Soil body; tiles both ways. Pivot top-left.</summary>
        public static Sprite Soil => Get("soil", () =>
        {
            const int w = 256, h = 256;
            var c = new PixelCanvas(w, h);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float n = Noise.TiledFbm(x / (float)w, y / (float)h, 6, 4, 5);
                float strata = 0.5f + 0.5f * Mathf.Sin((y / (float)h) * Mathf.PI * 8f + n * 3f);
                var col = Color.Lerp(Palette.LoamDark, Palette.Loam, 0.35f + 0.45f * n + 0.1f * strata);
                c.Px[y * w + x] = col;
            }
            var rnd = new System.Random(3);
            for (int i = 0; i < 26; i++) // pebbles
            {
                float px = (float)rnd.NextDouble() * (w - 20) + 10, py = (float)rnd.NextDouble() * (h - 20) + 10, r = 2 + (float)rnd.NextDouble() * 5;
                c.Shape((x, y) => Sdf.Ellipse(x, y, px, py, r * 1.4f, r), (x, y, d) => Shade(Palette.StoneDark, x, y, px, py, r, r, d),
                    new RectInt((int)(px - r * 2), (int)(py - r * 2), (int)(r * 4), (int)(r * 4)));
            }
            return Sprite.Create(c.ToTexture(TextureWrapMode.Repeat), new Rect(0, 0, w, h), new Vector2(0f, 1f), PPU, 0, SpriteMeshType.FullRect);
        });

        /// <summary>Darkness gradient for pit walls/interiors (top transparent -> bottom shadow).</summary>
        public static Sprite PitGradient => Get("pit", () =>
        {
            var c = new PixelCanvas(8, 128);
            for (int y = 0; y < 128; y++)
            {
                float t = y / 127f;
                var col = Color.Lerp(Palette.Shadow, Palette.LoamDark, Mathf.Pow(t, 2f));
                for (int x = 0; x < 8; x++) c.Px[y * 8 + x] = col;
            }
            return c.ToSprite(new Vector2(0.5f, 1f), 128f / 6f);
        });

        public static Sprite CliffLip => Get("lip", () =>
        {
            var c = new PixelCanvas(48, 220);
            c.Shape((x, y) => Sdf.RoundBox(x, y, 18, 110, 16, 112, 10), (x, y, d) =>
            {
                var col = Color.Lerp(Palette.LoamDark, Palette.Loam, Mathf.Clamp01(y / 220f) * 0.8f);
                return Color.Lerp(col, Palette.Shadow, Mathf.Clamp01(x / 48f));
            });
            for (int i = 0; i < 4; i++) // roots
            {
                float ry = 200 - i * 37;
                c.Shape((x, y) => Sdf.Capsule(x, y, 30, ry, 44, ry - 26, 2.4f, 0.8f), Palette.Bark);
            }
            return c.ToSprite(new Vector2(0f, 1f), PPU);
        });

        // ------------------------------------------------------------------ Trees & foliage
        public static Sprite Trunk(int variant) => Get("trunk" + variant, () =>
        {
            const int w = 140, h = 1200;
            var c = new PixelCanvas(w, h);
            int seed = 40 + variant * 9;
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)h;
                float sway = 8f * Mathf.Sin(v * Mathf.PI * 1.3f + variant);
                float half = Mathf.Lerp(52f, 34f, v) + (y < 70 ? (70 - y) * 0.8f : 0f); // root flare
                float cx = w * 0.5f + sway;
                for (int x = 0; x < w; x++)
                {
                    float dx = x + 0.5f - cx;
                    float d = Mathf.Abs(dx) - half;
                    if (d > 0.5f) continue;
                    float s = dx / half; // -1..1 across the trunk
                    float ridges = Noise.Value2D(x * 0.35f, y * 0.02f, seed) * 0.6f + Noise.Value2D(x * 0.1f, y * 0.006f, seed + 3) * 0.4f;
                    float light = Mathf.Clamp01(0.75f - 0.75f * s); // lit from the left
                    var col = Color.Lerp(Palette.Shadow, Palette.Bark, 0.35f + 0.65f * light);
                    col = Color.Lerp(col, Palette.BarkLight, ridges * 0.45f * light);
                    if (ridges > 0.72f) col = Color.Lerp(col, Palette.Shadow, 0.5f); // bark crevices
                    // moss patches on the lit side
                    float moss = Noise.Value2D(x * 0.05f, y * 0.02f, seed + 7);
                    if (moss > 0.62f && s < 0.2f) col = Color.Lerp(col, Palette.MossDark, 0.55f);
                    col.a = Mathf.Clamp01(0.5f - d);
                    c.Blend(x, y, col);
                }
            }
            return c.ToSprite(new Vector2(0.5f, 0.02f), PPU);
        });

        /// <summary>A clump of leaves. Tint chooses the depth layer.</summary>
        public static Sprite LeafClump(int variant) => Get("clump" + variant, () =>
        {
            const int w = 320, h = 220;
            var c = new PixelCanvas(w, h);
            var rnd = new System.Random(100 + variant);
            for (int i = 0; i < 46; i++)
            {
                float t = i / 46f;
                float cx = 40 + (float)rnd.NextDouble() * (w - 80);
                float cy = 30 + (float)rnd.NextDouble() * (h - 70) * (1f - 0.5f * Mathf.Abs(cx / w - 0.5f));
                float len = 30 + (float)rnd.NextDouble() * 34, ang = (float)rnd.NextDouble() * Mathf.PI * 2f;
                float ex = cx + Mathf.Cos(ang) * len, ey = cy + Mathf.Sin(ang) * len * 0.7f;
                float shade = 0.55f + 0.45f * (cy / h) * (float)rnd.NextDouble() + 0.2f * t;
                var col = Color.Lerp(Palette.Shadow, Color.white, Mathf.Clamp01(shade));
                c.Shape((x, y) => Sdf.Capsule(x, y, cx, cy, ex, ey, 10f, 2f), (x, y, d) =>
                        Color.Lerp(col, col * 0.75f, Mathf.Clamp01(1f + d / 4f)),
                    new RectInt((int)Mathf.Min(cx, ex) - 14, (int)Mathf.Min(cy, ey) - 14, (int)Mathf.Abs(ex - cx) + 28, (int)Mathf.Abs(ey - cy) + 28));
            }
            return c.ToSprite(new Vector2(0.5f, 0.1f), PPU);
        });

        public static Sprite HangingVine => Get("hangvine", () =>
        {
            const int w = 40, h = 400;
            var c = new PixelCanvas(w, h);
            c.Shape((x, y) => Mathf.Abs(x - (20 + 5f * Mathf.Sin(y * 0.03f))) - 2.2f, Palette.Vine);
            for (int i = 0; i < 12; i++)
            {
                float ly = 20 + i * 31, side = (i % 2 == 0) ? 1 : -1;
                float lx = 20 + 5f * Mathf.Sin(ly * 0.03f);
                c.Shape((x, y) => Sdf.Capsule(x, y, lx, ly, lx + side * 14, ly - 8, 5f, 1.5f), Palette.Leaf,
                    new RectInt((int)lx - 20, (int)ly - 20, 40, 40));
            }
            return c.ToSprite(new Vector2(0.5f, 1f), PPU);
        });

        // ------------------------------------------------------------------ Parallax backdrop
        /// <summary>Sky gradient with the sun's glow. Unlit, follows the camera.</summary>
        public static Sprite Sky => Get("sky", () =>
        {
            const int w = 64, h = 256;
            var c = new PixelCanvas(w, h);
            for (int y = 0; y < h; y++)
            {
                float t = y / (h - 1f);
                var col = Color.Lerp(Palette.SkyHaze, Palette.SkyTop, Mathf.SmoothStep(0.15f, 1f, t));
                for (int x = 0; x < w; x++) c.Px[y * w + x] = col;
            }
            return c.ToSprite(new Vector2(0.5f, 0.5f), h / 20f);
        });

        /// <summary>
        /// A horizontally tiling jungle depth layer: canopy line, trunks and hanging vines, dissolving
        /// into haze toward the bottom. Higher index = nearer & darker.
        /// </summary>
        public static Sprite JungleLayer(int layer) => Get("layer" + layer, () =>
        {
            const int w = 1024, h = 512;
            var c = new PixelCanvas(w, h);
            Color baseC = layer switch { 0 => Palette.FarCanopy, 1 => Palette.MidCanopy, _ => Palette.NearCanopy };
            float haze = layer switch { 0 => 0.55f, 1 => 0.32f, _ => 0.12f };
            Color col = Color.Lerp(baseC, Palette.SkyHaze, haze);
            int seed = 200 + layer * 37;

            // Canopy mass hanging from the top + undergrowth mass rising from the bottom
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)w;
                float canopy = h * (0.72f - 0.10f * layer) + 60f * Noise.PeriodicFbm(u, 6 + layer * 2, 4, seed);
                float bush = h * (0.18f + 0.05f * layer) + 40f * Noise.PeriodicFbm(u, 10 + layer * 3, 4, seed + 5);
                for (int y = 0; y < h; y++)
                {
                    float a = 0f;
                    a = Mathf.Max(a, Mathf.Clamp01(y - canopy + 0.5f));
                    a = Mathf.Max(a, Mathf.Clamp01(bush - y + 0.5f));
                    if (a <= 0f) continue;
                    float t = y / (float)h;
                    var cc = Color.Lerp(col, Color.Lerp(col, Palette.SunCore, 0.15f), Mathf.Clamp01((y - canopy) / 40f) * (y > canopy ? 0f : 1f));
                    cc = Color.Lerp(cc, Color.Lerp(col, Palette.Shadow, 0.25f), t * 0.6f);
                    cc.a = a;
                    c.Blend(x, y, cc);
                }
            }

            // Trunks
            var rnd = new System.Random(seed);
            int trunks = 5 + layer * 2;
            for (int i = 0; i < trunks; i++)
            {
                float tx = (i + (float)rnd.NextDouble() * 0.6f) * w / trunks;
                float tw = (10f + layer * 9f) * (0.7f + (float)rnd.NextDouble() * 0.6f);
                var tc = Color.Lerp(Color.Lerp(baseC, Palette.Bark, 0.35f), Palette.SkyHaze, haze * 0.9f);
                for (int k = -1; k <= 1; k++)
                {
                    float ox = tx + k * w;
                    c.Shape((x, y) => Mathf.Abs(x - ox - 3f * Mathf.Sin(y * 0.01f + i)) - tw * (1f + 0.3f * (1f - y / (float)h)), (x, y, d) =>
                        Color.Lerp(tc, Color.Lerp(tc, Palette.SunCore, 0.2f), Mathf.Clamp01(-(x - ox) / tw)),
                        new RectInt((int)(ox - tw * 2 - 6), 0, (int)(tw * 4 + 12), h));
                }
            }

            // Hanging vines from the canopy (near layers only)
            if (layer >= 1)
            {
                for (int i = 0; i < 10 + layer * 4; i++)
                {
                    float vx = (float)rnd.NextDouble() * w, len = 60 + (float)rnd.NextDouble() * 160;
                    float top = h * (0.72f - 0.10f * layer) + 20f;
                    for (int k = -1; k <= 1; k++)
                    {
                        float ox = vx + k * w;
                        c.Shape((x, y) => Sdf.Capsule(x, y, ox, top, ox + 6f, top - len, 2f + layer, 1f), col,
                            new RectInt((int)ox - 10, (int)(top - len) - 6, 26, (int)len + 12));
                    }
                }
            }

            // Haze dissolve toward the bottom so layers stack into fog
            for (int y = 0; y < h; y++)
            {
                float fog = Mathf.Clamp01(1f - y / (h * 0.35f)) * (0.85f - layer * 0.2f);
                for (int x = 0; x < w; x++)
                {
                    int idx = y * w + x;
                    var p = c.Px[idx];
                    if (p.a <= 0f) continue;
                    var f = Color.Lerp(p, Palette.SkyHaze, fog);
                    f.a = p.a;
                    c.Px[idx] = f;
                }
            }
            return Sprite.Create(c.ToTexture(TextureWrapMode.Repeat), new Rect(0, 0, w, h), new Vector2(0f, 0f), PPU / 1.6f, 0, SpriteMeshType.FullRect);
        });

        /// <summary>Soft vertical light shaft (white; tinted by renderer color).</summary>
        public static Sprite LightShaft => Get("shaft", () =>
        {
            const int w = 96, h = 512;
            var c = new PixelCanvas(w, h);
            for (int y = 0; y < h; y++)
            {
                float t = y / (h - 1f);
                for (int x = 0; x < w; x++)
                {
                    float s = Mathf.Abs((x + 0.5f) / w - 0.5f) * 2f;
                    float a = Mathf.Pow(1f - s, 2f) * Mathf.SmoothStep(0f, 0.7f, t) * Mathf.SmoothStep(1f, 0.85f, t);
                    c.Px[y * w + x] = new Color(1, 1, 1, a);
                }
            }
            return c.ToSprite(new Vector2(0.5f, 1f), PPU / 2f);
        });

        /// <summary>Radial soft dot (white; tinted). Used for glows and particles.</summary>
        public static Sprite SoftDot => Get("dot", () =>
        {
            const int s = 64;
            var c = new PixelCanvas(s, s);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = (x + 0.5f) / s - 0.5f, dy = (y + 0.5f) / s - 0.5f;
                float r = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
                float a = Mathf.Clamp01(1f - r);
                c.Px[y * s + x] = new Color(1, 1, 1, a * a);
            }
            return c.ToSprite(new Vector2(0.5f, 0.5f), s);
        });

        /// <summary>Horizontal haze band (white; tinted).</summary>
        public static Sprite HazeBand => Get("haze", () =>
        {
            var c = new PixelCanvas(8, 128);
            for (int y = 0; y < 128; y++)
            {
                float t = y / 127f;
                float a = Mathf.Sin(t * Mathf.PI);
                for (int x = 0; x < 8; x++) c.Px[y * 8 + x] = new Color(1, 1, 1, a * a);
            }
            return c.ToSprite(new Vector2(0f, 0.5f), 128f / 4f, TextureWrapMode.Clamp);
        });

        // ------------------------------------------------------------------ Hazards & pickups
        public static Sprite WaterBody(bool tar) => Get(tar ? "tar" : "water", () =>
        {
            const int w = 256, h = 160;
            var c = new PixelCanvas(w, h);
            Color top = tar ? Palette.TarSheen : Palette.WaterLight, deep = tar ? Palette.Tar : Palette.Water;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float t = 1f - y / (h - 1f);
                float n = Noise.TiledFbm(x / (float)w, y / (float)h, 4, 3, tar ? 9 : 4);
                var col = Color.Lerp(Color.Lerp(top, deep, 0.45f), Color.Lerp(deep, Palette.Shadow, 0.5f), Mathf.Pow(t, 0.6f));
                col = Color.Lerp(col, top, Mathf.Clamp01(n - 0.62f) * (tar ? 1.2f : 2.2f) * (1f - t));
                c.Px[y * w + x] = col;
            }
            // surface highlight
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)w;
                float yy = h - 4 + 2f * Noise.PeriodicFbm(u, 8, 2, 1);
                for (int y = h - 10; y < h; y++)
                {
                    float a = Mathf.Clamp01(1f - Mathf.Abs(y - yy) / 2.5f);
                    c.Blend(x, y, Color.Lerp(top, Palette.SunCore, tar ? 0.1f : 0.5f).WithAlpha(a * 0.9f));
                }
            }
            return Sprite.Create(c.ToTexture(TextureWrapMode.Repeat), new Rect(0, 0, w, h), new Vector2(0f, 1f), PPU, 0, SpriteMeshType.FullRect);
        });

        public static Sprite CrocBack => Get("crocback", () =>
        {
            var c = new PixelCanvas(260, 60);
            c.Shape((x, y) => Sdf.Ellipse(x, y, 130, 16, 125, 22), (x, y, d) => Shade(Palette.Croc, x, y, 130, 16, 125, 22, d),
                outlineWidth: 2.5f, outline: Palette.Shadow);
            for (int i = 0; i < 9; i++) // scutes
            {
                float sx = 40 + i * 22;
                c.Shape((x, y) => Sdf.Triangle(x, y, new Vector2(sx - 8, 30), new Vector2(sx + 8, 30), new Vector2(sx, 44)),
                    (x, y, d) => Shade(Palette.Croc, x, y, sx, 36, 8, 8, d), outlineWidth: 2f, outline: Palette.Shadow);
            }
            return c.ToSprite(new Vector2(0.5f, 0.3f), PPU);
        });

        /// <summary>Upper jaw incl. eye; pivot at the hinge (left end).</summary>
        public static Sprite CrocUpperJaw => Get("crocjawU", () =>
        {
            var c = new PixelCanvas(170, 64);
            c.Shape((x, y) => Sdf.SmoothUnion(Sdf.RoundBox(x, y, 88, 22, 80, 12, 10), Sdf.Circle(x, y, 34, 34, 18), 10f),
                (x, y, d) => Shade(Palette.Croc, x, y, 80, 28, 80, 20, d), outlineWidth: 2.5f, outline: Palette.Shadow);
            for (int i = 0; i < 7; i++) // teeth
            {
                float tx = 70 + i * 13;
                c.Shape((x, y) => Sdf.Triangle(x, y, new Vector2(tx - 4, 12), new Vector2(tx + 4, 12), new Vector2(tx, 3)), Palette.UiParchment);
            }
            c.Shape((x, y) => Sdf.Circle(x, y, 36, 44, 8), Palette.CrocBelly, outlineWidth: 2f, outline: Palette.Shadow);
            c.Shape((x, y) => Sdf.Ellipse(x, y, 38, 44, 2.5f, 6), Palette.Shadow);
            return c.ToSprite(new Vector2(0.06f, 0.25f), PPU);
        });

        public static Sprite CrocLowerJaw => Get("crocjawL", () =>
        {
            var c = new PixelCanvas(170, 40);
            c.Shape((x, y) => Sdf.RoundBox(x, y, 86, 20, 78, 11, 9), (x, y, d) => Shade(Palette.CrocBelly, x, y, 86, 20, 78, 11, d),
                outlineWidth: 2.5f, outline: Palette.Shadow);
            c.Shape((x, y) => Sdf.RoundBox(x, y, 92, 28, 66, 3, 2), Palette.Scarf.WithAlpha(0.7f)); // mouth interior
            return c.ToSprite(new Vector2(0.06f, 0.7f), PPU);
        });

        /// <summary>Log end-on: bark ring and growth rings. Rotates as it rolls.</summary>
        public static Sprite LogEnd => Get("log", () =>
        {
            const int s = 100;
            var c = new PixelCanvas(s, s);
            c.Shape((x, y) => Sdf.Circle(x, y, 50, 50, 46), (x, y, d) =>
            {
                float r = Mathf.Sqrt((x - 50) * (x - 50) + (y - 50) * (y - 50));
                if (r > 39) return Shade(Palette.Bark, x, y, 50, 50, 46, 46, d);
                float ring = 0.5f + 0.5f * Mathf.Sin(r * 0.9f + Noise.Value2D(x * 0.1f, y * 0.1f, 2) * 2f);
                return Color.Lerp(Palette.BarkLight, Palette.Khaki, ring * 0.6f);
            }, outlineWidth: 2.5f, outline: Palette.Shadow);
            c.Shape((x, y) => Sdf.Capsule(x, y, 50, 50, 70, 64, 2f), Palette.Bark.WithAlpha(0.8f)); // crack shows rotation
            return c.ToSprite(new Vector2(0.5f, 0.5f), PPU / 0.9f);
        });

        public static Sprite RelicIdol => Get("relic", () =>
        {
            var c = new PixelCanvas(70, 84);
            // golden setting
            c.Shape((x, y) => Sdf.SmoothUnion(Sdf.RoundBox(x, y, 35, 30, 20, 24, 8), Sdf.Circle(x, y, 35, 62, 16), 6f),
                (x, y, d) => Shade(Palette.Relic, x, y, 35, 44, 22, 34, d, 0.18f), outlineWidth: 2.5f, outline: Palette.Shadow);
            // gem
            c.Shape((x, y) => Sdf.Triangle(x, y, new Vector2(35, 74), new Vector2(25, 60), new Vector2(45, 60)), Palette.RelicGem);
            c.Shape((x, y) => Sdf.Triangle(x, y, new Vector2(25, 60), new Vector2(45, 60), new Vector2(35, 48)), Color.Lerp(Palette.RelicGem, Palette.Shadow, 0.3f));
            // eyes + base band
            c.Shape((x, y) => Sdf.Ellipse(x, y, 28, 32, 3, 2), Palette.Shadow);
            c.Shape((x, y) => Sdf.Ellipse(x, y, 42, 32, 3, 2), Palette.Shadow);
            c.Shape((x, y) => Sdf.RoundBox(x, y, 35, 12, 22, 5, 2), Color.Lerp(Palette.Relic, Palette.Danger, 0.35f));
            c.Shape((x, y) => Sdf.Circle(x, y, 28, 66, 3), Palette.UiParchment.WithAlpha(0.8f)); // glint
            return c.ToSprite(new Vector2(0.5f, 0.5f), PPU / 0.8f);
        });

        public static Sprite VineSegment => Get("vineseg", () =>
        {
            var c = new PixelCanvas(30, 64);
            c.Shape((x, y) => Sdf.Capsule(x, y, 15, 62, 15, 2, 3.2f), (x, y, d) => Shade(Palette.Vine, x, y, 15, 32, 3, 30, d));
            c.Shape((x, y) => Sdf.Capsule(x, y, 15, 34, 27, 26, 4.5f, 1.2f), Palette.Leaf);
            return c.ToSprite(new Vector2(0.5f, 1f), PPU);
        });

        public static Sprite StonePillar => Get("pillar", () =>
        {
            const int w = 120, h = 520;
            var c = new PixelCanvas(w, h);
            for (int b = 0; b < 8; b++) // stacked blocks
            {
                float by = 30 + b * 60, bw = 46 - (b % 2) * 3;
                c.Shape((x, y) => Sdf.RoundBox(x, y, 60, by, bw, 28, 6), (x, y, d) =>
                {
                    var col = Shade(Palette.Stone, x, y, 60, by, bw, 28, d);
                    float n = Noise.Value2D(x * 0.15f, y * 0.15f, b);
                    return Color.Lerp(col, Palette.StoneDark, n * 0.35f);
                }, outlineWidth: 2.5f, outline: Palette.Shadow);
            }
            // capital
            c.Shape((x, y) => Sdf.RoundBox(x, y, 60, 500, 58, 16, 4), (x, y, d) => Shade(Palette.Stone, x, y, 60, 500, 58, 16, d),
                outlineWidth: 2.5f, outline: Palette.Shadow);
            // moss drape
            c.Shape((x, y) => Sdf.Ellipse(x, y, 40, 480, 26, 22), Palette.MossDark.WithAlpha(0.85f));
            return c.ToSprite(new Vector2(0.5f, 0f), PPU);
        });
        public static Sprite AltarBlock => Get("altar", () =>
        {
            const int w = 320, h = 120;
            var c = new PixelCanvas(w, h);
            c.Shape((x, y) => Sdf.RoundBox(x, y, 160, 52, 150, 50, 8), (x, y, d) =>
            {
                var col = Shade(Palette.Stone, x, y, 160, 52, 150, 50, d);
                float n = Noise.Value2D(x * 0.12f, y * 0.12f, 77);
                return Color.Lerp(col, Palette.StoneDark, n * 0.3f);
            }, outlineWidth: 2.5f, outline: Palette.Shadow);
            c.Shape((x, y) => Sdf.RoundBox(x, y, 160, 106, 158, 10, 4), (x, y, d) => Shade(Palette.Stone, x, y, 160, 106, 158, 10, d),
                outlineWidth: 2.5f, outline: Palette.Shadow);
            for (int i = 0; i < 5; i++) // carved glyphs
            {
                float gx = 50 + i * 55;
                c.Shape((x, y) => Mathf.Abs(Sdf.Circle(x, y, gx, 52, 13)) - 2.5f, Palette.StoneDark);
                c.Shape((x, y) => Sdf.Circle(x, y, gx, 52, 4), Palette.Relic.WithAlpha(0.75f));
            }
            return c.ToSprite(new Vector2(0.5f, 0f), PPU);
        });
    }
}
