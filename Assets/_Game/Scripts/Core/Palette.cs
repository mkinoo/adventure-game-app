using UnityEngine;

namespace VerdantRelics
{
    /// <summary>
    /// Art bible — the single source for every color in the game.
    ///
    /// Style: "Painterly jungle diorama: layered silhouettes receding into humid golden haze,
    ///         soft-edged shapes with a dark rim, relics that glow."
    /// Mood:  "Late-afternoon sun slanting through the canopy; warm shafts, cool teal shadow
    ///         bounce; the deeper the layer, the more it dissolves into haze."
    /// </summary>
    public static class Palette
    {
        static Color Hex(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }

        // Sky & atmosphere
        public static readonly Color SkyTop      = Hex("#16323F"); // deep teal zenith
        public static readonly Color SkyHaze     = Hex("#E9B96E"); // golden humid haze
        public static readonly Color SunCore     = Hex("#FFE7A8"); // sun disc / shafts

        // Depth layers (far -> near)
        public static readonly Color FarCanopy   = Hex("#5E8A6A");
        public static readonly Color MidCanopy   = Hex("#2F5D4B");
        public static readonly Color NearCanopy  = Hex("#1C3F33");
        public static readonly Color Foreground  = Hex("#0C2119");

        // Ground
        public static readonly Color Moss        = Hex("#7FA843"); // grass top
        public static readonly Color MossDark    = Hex("#4E7A2E");
        public static readonly Color Loam        = Hex("#5A3B26"); // soil
        public static readonly Color LoamDark    = Hex("#2E1D14");
        public static readonly Color Bark        = Hex("#4A3426");
        public static readonly Color BarkLight   = Hex("#7A5A3E");
        public static readonly Color Stone       = Hex("#8E8A73"); // temple ruins
        public static readonly Color StoneDark   = Hex("#4F4D40");

        // Liquids
        public static readonly Color Water       = Hex("#1F5A5E");
        public static readonly Color WaterLight  = Hex("#6FB7A8");
        public static readonly Color Tar         = Hex("#1B1511");
        public static readonly Color TarSheen    = Hex("#5C4A3A");

        // Characters
        public static readonly Color Khaki       = Hex("#D9A066"); // explorer primary
        public static readonly Color KhakiDark   = Hex("#9C6B3C");
        public static readonly Color Scarf       = Hex("#C2452D"); // explorer secondary
        public static readonly Color Skin        = Hex("#E2B48C");
        public static readonly Color Boot        = Hex("#3B2619");
        public static readonly Color Croc        = Hex("#4F6B2A");
        public static readonly Color CrocBelly   = Hex("#A7A65A");
        public static readonly Color Vine        = Hex("#3F6B2B");
        public static readonly Color Leaf        = Hex("#5E9A3A");

        // Shadow & accents
        public static readonly Color Shadow      = Hex("#0A1814");
        public static readonly Color Relic       = Hex("#F5C542"); // accent — everything that scores glows gold
        public static readonly Color RelicGem    = Hex("#4FE0C0");
        public static readonly Color Danger      = Hex("#FF6A3D"); // ember — telegraphs danger
        public static readonly Color Firefly     = Hex("#E8FF8A");

        // UI
        public static readonly Color UiInk       = Hex("#0E1E1A");
        public static readonly Color UiPanel     = Hex("#173229");
        public static readonly Color UiParchment = Hex("#F2E8CF");
        public static readonly Color UiMuted     = Hex("#A9B8A0");

        public static Color WithAlpha(this Color c, float a) { c.a = a; return c; }
    }
}
