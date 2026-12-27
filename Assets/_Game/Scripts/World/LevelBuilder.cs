using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace VerdantRelics
{
    /// <summary>
    /// Builds the jungle: a hand-ordered sequence of hazard stretches ("segments"), each dressed with
    /// trees, foliage and light, over a parallax backdrop. Exposes world events for FX/audio.
    /// </summary>
    public class LevelBuilder : MonoBehaviour
    {
        public const float SegW = 26f;

        public enum Seg { Start, VinePit, Logs, Swamp, TarVine, DoublePit, FastLogs, FastSwamp, WideVinePit, Temple }

        public Seg[] plan =
        {
            Seg.Start, Seg.VinePit, Seg.Logs, Seg.Swamp, Seg.TarVine,
            Seg.DoublePit, Seg.FastLogs, Seg.FastSwamp, Seg.WideVinePit, Seg.Temple
        };

        public float LevelLength { get; private set; }
        public int RelicCount { get; private set; }
        public readonly List<float> Checkpoints = new();

        public event Action<Relic> RelicCollected;
        public event Action<Vector2, DeathKind> KillZoneEntered;
        public event Action<Vector2> LogHit;
        public event Action<Croc> CrocSnapped;

        PlayerController _player;
        Transform _cam;
        Material _lit, _unlit, _add;
        System.Random _rnd;
        readonly List<(float a, float b, bool water)> _gaps = new();
        Transform _world, _dress;

        public void Build(PlayerController player, Transform cam, Material lit, Material unlit, Material additive, int seed = 7)
        {
            _player = player; _cam = cam; _lit = lit; _unlit = unlit; _add = additive;
            _rnd = new System.Random(seed);
            LevelLength = plan.Length * SegW;
            _world = new GameObject("World").transform; _world.SetParent(transform, false);
            _dress = new GameObject("Dressing").transform; _dress.SetParent(transform, false);

            BuildBackdrop();
            for (int i = 0; i < plan.Length; i++)
            {
                float s = i * SegW;
                Checkpoints.Add(s + 2.5f);
                BuildSegment(plan[i], s);
            }
            BuildGroundSpans();
            for (int i = 0; i < plan.Length; i++) DressSegment(i * SegW, plan[i]);
            BuildBounds();
        }

        float R(float a, float b) => a + (float)_rnd.NextDouble() * (b - a);

        bool IsSolid(float x, float margin = 0f)
        {
            if (x < -6f || x > LevelLength + 6f) return false;
            foreach (var g in _gaps) if (x > g.a - margin && x < g.b + margin) return false;
            return true;
        }

        // ------------------------------------------------------------------ Segments
        void BuildSegment(Seg seg, float s)
        {
            switch (seg)
            {
                case Seg.Start:
                    break;
                case Seg.VinePit:
                    Pit(s + 9.5f, s + 16.5f);
                    AddVine(new Vector2(s + 13f, 8.7f), 6.2f, 3.3f, 0f);
                    AddRelic(new Vector2(s + 21f, 1.3f));
                    break;
                case Seg.Logs:
                    AddLog(s, s + 22f, 3.0f);
                    AddLog(s, s + 11f, 3.0f);
                    AddRelic(new Vector2(s + 13f, 3.3f));
                    break;
                case Seg.Swamp:
                    Swamp(s + 7f, s + 17f, new[] { 8.6f, 11f, 13.4f, 15.8f }, s, 2.3f, 1.3f);
                    AddRelic(new Vector2(s + 21f, 1.3f));
                    break;
                case Seg.TarVine:
                {
                    var tp = new GameObject("TarPit").AddComponent<TarPit>();
                    tp.transform.SetParent(_world, false);
                    tp.transform.position = new Vector3(s + 13f, 0f, 0f);
                    tp.maxHalfWidth = 4.2f;
                    tp.Build(_player, _lit);
                    _pendingTar.Add(tp);
                    AddVine(new Vector2(s + 13f, 8.7f), 6.4f, 3.4f, 1.2f);
                    AddRelic(new Vector2(s + 13f, 1.9f));
                    break;
                }
                case Seg.DoublePit:
                    Pit(s + 7f, s + 10.2f);
                    Pit(s + 15f, s + 18.2f);
                    break;
                case Seg.FastLogs:
                    AddLog(s, s + 23f, 3.8f);
                    AddLog(s, s + 15f, 3.8f);
                    AddLog(s, s + 7f, 3.8f);
                    AddRelic(new Vector2(s + 20f, 1.3f));
                    break;
                case Seg.FastSwamp:
                    Swamp(s + 6f, s + 18f, new[] { 7.6f, 10f, 12.4f, 14.8f }, s, 1.8f, 1.2f);
                    break;
                case Seg.WideVinePit:
                    Pit(s + 9f, s + 17.2f);
                    AddVine(new Vector2(s + 13.1f, 8.8f), 6.4f, 3.0f, 2.1f);
                    AddRelic(new Vector2(s + 21.5f, 1.3f));
                    break;
                case Seg.Temple:
                    BuildTemple(s);
                    break;
            }
        }

        readonly List<TarPit> _pendingTar = new();

        void Pit(float a, float b)
        {
            _gaps.Add((a, b, false));
            var pit = Sprite("PitShadow", Art.PitGradient, new Vector3((a + b) / 2f, 0.02f), -105, _unlit, _world);
            pit.transform.localScale = new Vector3((b - a + 0.4f) / 0.375f, 1f, 1f);
            Kill(new Vector2((a + b) / 2f, -3.2f), new Vector2(b - a + 1f, 3f), DeathKind.Pit);
        }

        void Swamp(float a, float b, float[] crocLocalX, float s, float closed, float open)
        {
            _gaps.Add((a, b, true));
            var pit = Sprite("SwampShadow", Art.PitGradient, new Vector3((a + b) / 2f, 0f), -105, _unlit, _world);
            pit.transform.localScale = new Vector3((b - a + 0.4f) / 0.375f, 1f, 1f);
            var water = Sprite("Water", Art.WaterBody(false), new Vector3(a - 0.3f, -0.22f), 5, _lit, _world);
            water.drawMode = SpriteDrawMode.Tiled;
            water.size = new Vector2(b - a + 0.6f, 1.6f); // exactly one tile deep: the surface highlight never repeats
            var front = Sprite("WaterFront", Art.WaterBody(false), new Vector3(a - 0.3f, -0.3f), 9, _lit, _world);
            front.drawMode = SpriteDrawMode.Tiled;
            front.size = new Vector2(b - a + 0.6f, 1.5f);
            front.color = Palette.UiParchment.WithAlpha(0.55f);
            front.gameObject.AddComponent<WaterRipple>();
            Kill(new Vector2((a + b) / 2f, -1.7f), new Vector2(b - a + 1f, 2.5f), DeathKind.Water);

            for (int i = 0; i < crocLocalX.Length; i++)
            {
                var croc = new GameObject("Croc" + i).AddComponent<Croc>();
                croc.transform.SetParent(_world, false);
                croc.transform.position = new Vector3(s + crocLocalX[i], -0.12f, 0f);
                croc.closedTime = closed;
                croc.openTime = open;
                croc.offset = i * (closed + open) * 0.37f;
                croc.Build(_player, _lit);
                croc.Snapped += c => CrocSnapped?.Invoke(c);
            }
        }

        void AddVine(Vector2 anchor, float length, float period, float phase)
        {
            var v = new GameObject("Vine").AddComponent<Vine>();
            v.transform.SetParent(_world, false);
            v.transform.position = anchor;
            v.length = length; v.period = period; v.phase = phase;
            v.Build(_player, _lit);
        }

        void AddLog(float segStart, float x, float speed)
        {
            var log = new GameObject("Log").AddComponent<RollingLog>();
            log.transform.SetParent(_world, false);
            log.transform.position = new Vector3(x, 0.5f, 0f);
            log.minX = segStart + 1.5f;
            log.maxX = segStart + SegW - 1.5f;
            log.speed = speed;
            log.Build(_lit);
            log.HitPlayer += p => LogHit?.Invoke(p);
        }

        void AddRelic(Vector2 p)
        {
            var r = new GameObject("Relic").AddComponent<Relic>();
            r.transform.SetParent(_world, false);
            r.transform.position = p;
            r.Build(_lit, _add);
            r.Collected += x => RelicCollected?.Invoke(x);
            RelicCount++;
        }

        void Kill(Vector2 center, Vector2 size, DeathKind kind)
        {
            var go = new GameObject("Kill_" + kind);
            go.transform.SetParent(_world, false);
            go.transform.position = center;
            var box = go.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = size;
            var kz = go.AddComponent<KillZone>();
            kz.kind = kind;
            kz.Entered += p => KillZoneEntered?.Invoke(p, kind);
        }

        void BuildTemple(float s)
        {
            for (int i = 0; i < 4; i++)
            {
                float px = s + 5f + i * 5.4f;
                var p = Sprite("Pillar", Art.StonePillar, new Vector3(px, -0.2f), -420 + i, _lit, _dress);
                float sc = i % 3 == 0 ? 1.25f : 1.05f;
                p.transform.localScale = new Vector3(sc, sc * (i == 2 ? 0.7f : 1f), 1f);
                p.color = Color.Lerp(Palette.UiParchment, Palette.MidCanopy, 0.25f);
                if (i == 2) p.transform.rotation = Quaternion.Euler(0, 0, -8f); // a fallen-in pillar
            }
            var altar = Sprite("Altar", Art.AltarBlock, new Vector3(s + 13f, 0f), -20, _lit, _world);
            var col = altar.gameObject.AddComponent<BoxCollider2D>();
            col.size = new Vector2(3.1f, 1.12f);
            col.offset = new Vector2(0f, 0.56f);
            var glow = new GameObject("AltarLight").AddComponent<Light2D>();
            glow.transform.SetParent(_world, false);
            glow.transform.position = new Vector3(s + 13f, 2.2f, 0f);
            glow.lightType = Light2D.LightType.Point;
            glow.color = Palette.RelicGem;
            glow.intensity = 0.7f;
            glow.pointLightOuterRadius = 6f;
            glow.falloffIntensity = 0.6f;
            AddRelic(new Vector2(s + 13f, 2.1f));
        }

        // ------------------------------------------------------------------ Ground
        void BuildGroundSpans()
        {
            _gaps.Sort((x, y) => x.a.CompareTo(y.a));
            float start = -8f;
            foreach (var g in _gaps)
            {
                Ground(start, g.a, start > -8f, true);
                start = g.b;
            }
            Ground(start, LevelLength + 8f, start > -8f, false);

            // Tar pits sit on the ground span that contains them
            foreach (var tp in _pendingTar)
                foreach (var span in _spans)
                    if (tp.transform.position.x > span.a && tp.transform.position.x < span.b) tp.groundUnder = span.col;
        }

        readonly List<(float a, float b, Collider2D col)> _spans = new();

        void Ground(float a, float b, bool lipLeft, bool lipRight)
        {
            float w = b - a;
            var go = new GameObject("Ground");
            go.transform.SetParent(_world, false);
            go.transform.position = new Vector3(a, 0f, 0f);
            var box = go.AddComponent<BoxCollider2D>();
            box.size = new Vector2(w, 10f);
            box.offset = new Vector2(w / 2f, -5f);
            box.sharedMaterial = new PhysicsMaterial2D("Ground") { friction = 0.2f };
            _spans.Add((a, b, box));

            var soil = Sprite("Soil", Art.Soil, new Vector3(0f, -0.3f), -100, _lit, go.transform);
            soil.drawMode = SpriteDrawMode.Tiled;
            soil.size = new Vector2(w, 10f);
            var grass = Sprite("Grass", Art.GrassStrip, Vector3.zero, -90, _lit, go.transform);
            grass.drawMode = SpriteDrawMode.Tiled;
            grass.size = new Vector2(w, 0.8f);

            if (lipLeft)
            {
                var l = Sprite("LipL", Art.CliffLip, new Vector3(0.02f, -0.15f), -95, _lit, go.transform);
                l.transform.localScale = new Vector3(-1f, 1f, 1f);
            }
            if (lipRight) Sprite("LipR", Art.CliffLip, new Vector3(w - 0.02f, -0.15f), -95, _lit, go.transform);
        }

        void BuildBounds()
        {
            foreach (float x in new[] { -4f, LevelLength + 4f })
            {
                var wall = new GameObject("Bound");
                wall.transform.SetParent(_world, false);
                wall.transform.position = new Vector3(x, 5f, 0f);
                wall.AddComponent<BoxCollider2D>().size = new Vector2(1f, 30f);
                // A wall of giant trunks so the edge reads as jungle, not void
                for (int k = 0; k < 3; k++)
                {
                    var t = Sprite("EdgeTrunk", Art.Trunk(k % 2), new Vector3(x + (x < 0 ? -1f - k * 1.6f : 1f + k * 1.6f), -0.4f), -30 - k, _lit, _dress);
                    t.transform.localScale = Vector3.one * (1.5f + k * 0.2f);
                    t.color = Color.Lerp(Palette.UiParchment, Palette.Shadow, 0.25f + k * 0.15f);
                }
            }
        }

        // ------------------------------------------------------------------ Dressing
        void DressSegment(float s, Seg seg)
        {
            // Background trunks (lit, in shadow)
            int trunks = seg == Seg.Temple ? 1 : 3;
            for (int i = 0; i < trunks; i++)
            {
                float x = s + (i + R(0.15f, 0.85f)) * SegW / trunks;
                var t = Sprite("Trunk", Art.Trunk(_rnd.Next(2)), new Vector3(x, -0.6f), -500 + i, _lit, _dress);
                float sc = R(0.85f, 1.25f);
                t.transform.localScale = new Vector3(sc * (_rnd.Next(2) == 0 ? 1 : -1), sc, 1f);
                t.color = Color.Lerp(Palette.UiParchment, Palette.MidCanopy, R(0.2f, 0.45f));
            }

            // Decorative hanging vines from the canopy
            for (int i = 0; i < 3; i++)
            {
                var hv = Sprite("Hang", Art.HangingVine, new Vector3(s + R(0f, SegW), R(11.5f, 13.5f)), -480, _unlit, _dress);
                hv.color = Color.Lerp(Palette.NearCanopy, Palette.SkyHaze, 0.12f);
                hv.transform.localScale = Vector3.one * R(0.9f, 1.5f);
            }

            // Back bushes along the ground line
            for (int i = 0; i < 5; i++)
            {
                float x = s + R(0f, SegW);
                if (!IsSolid(x, 0.8f)) continue;
                var b = Sprite("BushBack", Art.LeafClump(_rnd.Next(3)), new Vector3(x, -0.15f), -60, _lit, _dress);
                b.color = Color.Lerp(Palette.Leaf, Palette.MidCanopy, R(0.2f, 0.6f));
                b.transform.localScale = Vector3.one * R(0.5f, 0.9f);
            }

            // Front bushes overlap the ground edge (depth), kept clear of hazards
            for (int i = 0; i < 2; i++)
            {
                float x = s + R(1f, SegW - 1f);
                if (!IsSolid(x, 2.5f)) continue;
                var b = Sprite("BushFront", Art.LeafClump(_rnd.Next(3)), new Vector3(x, -0.75f), 80, _lit, _dress);
                b.color = Color.Lerp(Palette.Moss, Palette.NearCanopy, R(0.3f, 0.6f));
                b.transform.localScale = Vector3.one * R(0.45f, 0.65f);
            }

            // Light shafts with a pool of warm light where they land
            int shafts = seg == Seg.Temple ? 3 : 1 + _rnd.Next(2);
            for (int i = 0; i < shafts; i++)
            {
                float x = s + (i + R(0.2f, 0.8f)) * SegW / shafts;
                var sh = Sprite("Shaft", Art.LightShaft, new Vector3(x, 14f), -650, _add, _dress);
                sh.color = Palette.SunCore.WithAlpha(R(0.10f, 0.18f));
                sh.transform.rotation = Quaternion.Euler(0, 0, 18f);
                sh.transform.localScale = new Vector3(R(1.6f, 2.6f), 1.5f, 1f);
                sh.gameObject.AddComponent<ShaftFlicker>();

                var pool = new GameObject("SunPool").AddComponent<Light2D>();
                pool.transform.SetParent(_dress, false);
                pool.transform.position = new Vector3(x + 4.6f, 0.8f, 0f);
                pool.lightType = Light2D.LightType.Point;
                pool.color = Palette.SunCore;
                pool.intensity = 0.55f;
                pool.pointLightOuterRadius = 4.5f;
                pool.pointLightInnerRadius = 0.5f;
                pool.falloffIntensity = 0.65f;
            }

            // Foreground silhouettes slide past faster than the world (negative parallax)
            for (int i = 0; i < 2; i++)
            {
                float x = s + (i + R(0f, 0.6f)) * SegW / 2f;
                var fg = Sprite("FG", Art.LeafClump(_rnd.Next(3)), Vector3.zero, 200 + i, _unlit, _dress);
                fg.color = Color.Lerp(Palette.Foreground, Palette.NearCanopy, 0.35f);
                fg.transform.localScale = Vector3.one * R(1.3f, 1.9f);
                var px = fg.gameObject.AddComponent<Parallax>();
                px.cam = _cam;
                px.factor = new Vector2(-0.3f, 0.2f);
                px.basePosition = new Vector2(x * 1.3f, R(-5.2f, -4.4f));
                // canopy fringe at the top edge
                var top = Sprite("FGTop", Art.LeafClump(_rnd.Next(3)), Vector3.zero, 199, _unlit, _dress);
                top.color = Color.Lerp(Palette.Foreground, Palette.NearCanopy, 0.4f);
                top.transform.localScale = new Vector3(R(1.4f, 2f), -R(1.1f, 1.5f), 1f);
                var tpx = top.gameObject.AddComponent<Parallax>();
                tpx.cam = _cam;
                tpx.factor = new Vector2(-0.12f, 0.9f);
                tpx.basePosition = new Vector2((x + 7f) * 1.12f, 7.4f);
            }
        }

        // ------------------------------------------------------------------ Backdrop
        void BuildBackdrop()
        {
            var sky = Sprite("Sky", Art.Sky, new Vector3(0f, 0f, 0f), -1000, _unlit, _cam);
            sky.transform.localPosition = new Vector3(0f, 1.5f, 60f);
            sky.transform.localScale = new Vector3(9f, 1.2f, 1f);

            // Sun glow high in the haze
            var sun = Sprite("Sun", Art.SoftDot, Vector3.zero, -990, _add, _cam);
            sun.transform.localPosition = new Vector3(-5f, 4.5f, 60f);
            sun.transform.localScale = Vector3.one * 9f;
            sun.color = Palette.SunCore.WithAlpha(0.55f);

            Layer(0, new Vector2(0.88f, 0.75f), 1.3f, 1.5f, -900);
            Haze(new Vector2(0.88f, 0.75f), 2.2f, 0.45f, -880);
            Layer(1, new Vector2(0.68f, 0.55f), 0.2f, 1.65f, -800);
            Haze(new Vector2(0.68f, 0.55f), 1.0f, 0.3f, -780);
            Layer(2, new Vector2(0.42f, 0.32f), -1.4f, 1.85f, -700);
        }

        void Layer(int index, Vector2 factor, float bottom, float scale, int order)
        {
            const float typicalCamY = 3.2f;
            var sr = Sprite("Layer" + index, Art.JungleLayer(index), Vector3.zero, order, _unlit, transform);
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.transform.localScale = Vector3.one * scale;
            float worldWidth = LevelLength * (1f - factor.x) + 70f;
            sr.size = new Vector2(worldWidth / scale, sr.sprite.bounds.size.y);
            var px = sr.gameObject.AddComponent<Parallax>();
            px.cam = _cam;
            px.factor = factor;
            px.basePosition = new Vector2(-35f, bottom - typicalCamY * factor.y);
        }

        void Haze(Vector2 factor, float y, float alpha, int order)
        {
            const float typicalCamY = 3.2f;
            var sr = Sprite("Haze", Art.HazeBand, Vector3.zero, order, _unlit, transform);
            sr.color = Palette.SkyHaze.WithAlpha(alpha);
            sr.transform.localScale = new Vector3((LevelLength * (1f - factor.x) + 80f) / 0.25f, 1.1f, 1f);
            var px = sr.gameObject.AddComponent<Parallax>();
            px.cam = _cam;
            px.factor = factor;
            px.basePosition = new Vector2(-40f, y - typicalCamY * factor.y);
        }

        SpriteRenderer Sprite(string name, Sprite sprite, Vector3 pos, int order, Material mat, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = parent == _cam ? parent.position + pos : pos;
            if (parent != _cam && parent != _world && parent != _dress && parent != transform) go.transform.localPosition = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sharedMaterial = mat;
            sr.sortingOrder = order;
            return sr;
        }

        void Update()
        {
            // Checkpoints: the furthest segment start the player has reached on solid ground
            if (_player == null || !_player.Grounded) return;
            float px = _player.transform.position.x;
            for (int i = Checkpoints.Count - 1; i >= 0; i--)
            {
                if (px >= Checkpoints[i])
                {
                    if (Checkpoints[i] > _player.RespawnX) _player.RespawnX = Checkpoints[i];
                    break;
                }
            }
        }
    }

    /// <summary>Gentle drift of the front water layer so the swamp surface feels alive.</summary>
    public class WaterRipple : MonoBehaviour
    {
        Vector3 _base;
        void Start() => _base = transform.localPosition;
        void Update() => transform.localPosition = _base + new Vector3(Mathf.Sin(Time.time * 0.6f) * 0.25f, Mathf.Sin(Time.time * 1.7f) * 0.025f, 0f);
    }

    /// <summary>Slow breathing of a light shaft's alpha, like leaves passing in front of the sun.</summary>
    public class ShaftFlicker : MonoBehaviour
    {
        SpriteRenderer _sr; float _a, _seed;
        void Start() { _sr = GetComponent<SpriteRenderer>(); _a = _sr.color.a; _seed = transform.position.x; }
        void Update()
        {
            float k = 0.75f + 0.25f * Mathf.Sin(Time.time * 0.5f + _seed) * Mathf.Sin(Time.time * 0.23f + _seed * 2f);
            var c = _sr.color; c.a = _a * k; _sr.color = c;
        }
    }
}
