using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace VerdantRelics
{
    /// <summary>Trigger volume that ends the player's life (pit bottoms, water, swamp).</summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class KillZone : MonoBehaviour
    {
        public DeathKind kind = DeathKind.Pit;
        public event Action<Vector2> Entered;

        void OnTriggerEnter2D(Collider2D other)
        {
            var p = other.GetComponentInParent<PlayerController>();
            if (p == null || p.CurrentMode == PlayerController.Mode.Dead) return;
            Entered?.Invoke(p.transform.position);
            p.Die(kind);
        }
    }

    /// <summary>
    /// A swinging vine: an analytic pendulum drawn as a chain of leafy segments. The player grabs any
    /// point on its lower half while airborne; jumping releases with the vine's tangential velocity.
    /// </summary>
    public class Vine : MonoBehaviour
    {
        public float length = 6f;
        public float amplitudeDeg = 42f;
        public float period = 3.3f;
        public float phase;

        Transform[] _segs;
        PlayerController _player;
        float _gripT = 0.92f, _angle, _angVel, _grabFlex;

        public Vector2 Anchor => transform.position;
        public Vector2 GripPoint => PointAt(_gripT);
        public Vector2 GripVelocity
        {
            get
            {
                float r = length * _gripT;
                // tangent of (sin a, -cos a) * r  => (cos a, sin a) * r * da/dt
                return new Vector2(Mathf.Cos(_angle), Mathf.Sin(_angle)) * (r * _angVel);
            }
        }

        public void Build(PlayerController player, Material lit)
        {
            _player = player;
            int n = Mathf.CeilToInt(length / 0.55f);
            _segs = new Transform[n];
            for (int i = 0; i < n; i++)
            {
                var go = new GameObject("VineSeg" + i);
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = Art.VineSegment;
                sr.sharedMaterial = lit;
                sr.sortingOrder = 30;
                sr.flipX = i % 2 == 1;
                _segs[i] = go.transform;
            }
            // Canopy knot hiding the anchor
            var knot = new GameObject("Knot");
            knot.transform.SetParent(transform, false);
            var ksr = knot.AddComponent<SpriteRenderer>();
            ksr.sprite = Art.LeafClump(2);
            ksr.sharedMaterial = lit;
            ksr.color = Palette.Leaf;
            ksr.sortingOrder = 31;
            knot.transform.localPosition = new Vector3(0f, -0.4f, 0f);
            knot.transform.localScale = Vector3.one * 0.8f;
        }

        Vector2 PointAt(float t)
        {
            // slight bend: lower part lags the angle (looks like rope, not a rod)
            float a = _angle - _angVel * 0.12f * t * t;
            float r = length * t;
            return Anchor + new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * r;
        }

        void FixedUpdate()
        {
            float w = Mathf.PI * 2f / period;
            float amp = amplitudeDeg * Mathf.Deg2Rad;
            float tt = Time.time * w + phase;
            _angle = amp * Mathf.Sin(tt);
            _angVel = amp * w * Mathf.Cos(tt);

            if (_player != null && _player.CanGrabVine)
            {
                // find closest point on lower 55% of the vine to the player's hands
                Vector2 hand = _player.HandPoint;
                float bestD = 0.75f, bestT = -1f;
                for (float t = 0.45f; t <= 1.001f; t += 0.05f)
                {
                    float d = Vector2.Distance(PointAt(t), hand);
                    if (d < bestD) { bestD = d; bestT = t; }
                }
                if (bestT > 0f)
                {
                    _gripT = Mathf.Max(0.6f, bestT);
                    _player.GrabVine(this);
                    _grabFlex = 1f;
                }
            }
        }

        public void Released() { _grabFlex = 0.6f; }

        void LateUpdate()
        {
            if (_segs == null) return;
            _grabFlex = Mathf.MoveTowards(_grabFlex, 0f, Time.deltaTime * 2f);
            for (int i = 0; i < _segs.Length; i++)
            {
                float t0 = i / (float)_segs.Length, t1 = (i + 1) / (float)_segs.Length;
                Vector2 a = PointAt(t0), b = PointAt(t1);
                Vector2 d = b - a;
                _segs[i].position = new Vector3(a.x, a.y, 0f);
                _segs[i].rotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg + 90f);
                _segs[i].localScale = new Vector3(1f + 0.1f * _grabFlex, d.magnitude / 0.62f, 1f);
            }
        }
    }

    /// <summary>
    /// Crocodile in the swamp. Its head is a platform; on a cycle the jaw opens (telegraphed by a
    /// glowing eye) — standing on it then is fatal.
    /// </summary>
    public class Croc : MonoBehaviour
    {
        public float closedTime = 2.2f;
        public float openTime = 1.3f;
        public float warnTime = 0.6f;
        public float offset;

        public bool IsOpen { get; private set; }
        public bool IsWarning { get; private set; }
        public event Action<Croc> Snapped;

        PlayerController _player;
        BoxCollider2D _head;
        Transform _upperJaw, _visual;
        Light2D _eyeLight;
        float _jaw;

        public void Build(PlayerController player, Material lit)
        {
            _player = player;
            _visual = new GameObject("Visual").transform;
            _visual.SetParent(transform, false);

            var back = Sprite("Back", Art.CrocBack, new Vector3(-1.3f, -0.18f), 6, lit);
            back.localScale = new Vector3(0.9f, 0.9f, 1f);
            Sprite("LowerJaw", Art.CrocLowerJaw, new Vector3(-0.35f, -0.02f), 7, lit);
            _upperJaw = Sprite("UpperJaw", Art.CrocUpperJaw, new Vector3(-0.35f, 0.02f), 8, lit);

            var eye = new GameObject("EyeGlow");
            eye.transform.SetParent(_upperJaw, false);
            eye.transform.localPosition = new Vector3(0.3f, 0.32f, 0f);
            _eyeLight = eye.AddComponent<Light2D>();
            _eyeLight.lightType = Light2D.LightType.Point;
            _eyeLight.color = Palette.Danger;
            _eyeLight.pointLightOuterRadius = 1.1f;
            _eyeLight.pointLightInnerRadius = 0.05f;
            _eyeLight.intensity = 0f;
            _eyeLight.falloffIntensity = 0.7f;

            _head = gameObject.AddComponent<BoxCollider2D>();
            _head.size = new Vector2(1.7f, 0.3f);
            _head.offset = new Vector2(0.45f, 0.08f);
        }

        Transform Sprite(string n, Sprite s, Vector3 p, int order, Material mat)
        {
            var go = new GameObject(n);
            go.transform.SetParent(_visual, false);
            go.transform.localPosition = p;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s; sr.sharedMaterial = mat; sr.sortingOrder = order;
            return go.transform;
        }

        void Update()
        {
            float cycle = closedTime + openTime;
            float tc = Mathf.Repeat(Time.time + offset, cycle);
            bool open = tc > closedTime;
            IsWarning = !open && tc > closedTime - warnTime;
            if (open && !IsOpen) Snapped?.Invoke(this);
            IsOpen = open;

            _jaw = Mathf.MoveTowards(_jaw, open ? 1f : 0f, Time.deltaTime * (open ? 6f : 4f));
            _upperJaw.localRotation = Quaternion.Euler(0, 0, Ease.OutCubic(_jaw) * 38f + (IsWarning ? Mathf.Sin(Time.time * 40f) * 2f : 0f));
            _eyeLight.intensity = IsWarning || open ? 1.8f + Mathf.Sin(Time.time * 20f) * 0.4f : 0.15f;
            _visual.localPosition = new Vector3(0f, Mathf.Sin(Time.time * 1.3f + offset) * 0.03f, 0f); // bob

            if (IsOpen && _jaw > 0.35f && _player != null && _player.Grounded && _player.GroundCollider == _head)
                _player.Die(DeathKind.Bite);
        }
    }

    /// <summary>Log rolling along the ground; touching it costs points and knocks the player back.</summary>
    public class RollingLog : MonoBehaviour
    {
        public float speed = 3.2f;
        public float minX, maxX;
        public float radius = 0.48f;
        public event Action<Vector2> HitPlayer;

        Rigidbody2D _rb;
        Transform _visual;

        public void Build(Material lit)
        {
            _rb = gameObject.AddComponent<Rigidbody2D>();
            _rb.bodyType = RigidbodyType2D.Kinematic;
            _rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            var col = gameObject.AddComponent<CircleCollider2D>();
            col.radius = radius * 0.85f;
            col.isTrigger = true;
            _visual = new GameObject("Visual").transform;
            _visual.SetParent(transform, false);
            var sr = _visual.gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = Art.LogEnd;
            sr.sharedMaterial = lit;
            sr.sortingOrder = 20;
        }

        void FixedUpdate()
        {
            var p = _rb.position + Vector2.left * (speed * Time.fixedDeltaTime);
            if (p.x < minX) p.x = maxX;
            p.y = radius + Mathf.Abs(Mathf.Sin(p.x * 2.1f)) * 0.06f; // little bounce over the ground
            _rb.MovePosition(p);
        }

        void LateUpdate()
        {
            _visual.Rotate(0, 0, speed * Time.deltaTime / radius * Mathf.Rad2Deg);
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            var p = other.GetComponentInParent<PlayerController>();
            if (p == null || p.Invulnerable || p.CurrentMode != PlayerController.Mode.Normal) return;
            HitPlayer?.Invoke(transform.position);
            p.Stumble(transform.position.x);
        }
    }

    /// <summary>Tar pit whose deadly surface swells and shrinks; cross when it's small or swing over.</summary>
    public class TarPit : MonoBehaviour
    {
        public float maxHalfWidth = 3.6f;
        public float minHalfWidth = 0.25f;
        public float period = 7f;
        public Collider2D groundUnder;

        public float HalfWidth { get; private set; }
        PlayerController _player;
        SpriteRenderer _surface;
        Transform _sheen;

        public void Build(PlayerController player, Material lit)
        {
            _player = player;
            var go = new GameObject("TarSurface");
            go.transform.SetParent(transform, false);
            _surface = go.AddComponent<SpriteRenderer>();
            _surface.sprite = Art.WaterBody(true);
            _surface.sharedMaterial = lit;
            _surface.drawMode = SpriteDrawMode.Tiled;
            _surface.sortingOrder = 4;
            var s = new GameObject("Sheen");
            s.transform.SetParent(transform, false);
            var ssr = s.AddComponent<SpriteRenderer>();
            ssr.sprite = Art.SoftDot;
            ssr.sharedMaterial = lit;
            ssr.color = Palette.TarSheen.WithAlpha(0.7f);
            ssr.sortingOrder = 5;
            _sheen = s.transform;
        }

        void Update()
        {
            float k = 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.PI * 2f / period);
            HalfWidth = Mathf.Lerp(minHalfWidth, maxHalfWidth, Ease.InOutSine(k));
            _surface.size = new Vector2(HalfWidth * 2f, 0.55f);
            _surface.transform.localPosition = new Vector3(-HalfWidth, 0.06f, 0f);
            _sheen.localPosition = new Vector3(Mathf.Sin(Time.time * 0.7f) * HalfWidth * 0.5f, 0.02f, 0f);
            _sheen.localScale = new Vector3(HalfWidth * 0.9f, 0.18f, 1f);

            if (_player != null && _player.Grounded && _player.GroundCollider == groundUnder &&
                Mathf.Abs(_player.transform.position.x - transform.position.x) < HalfWidth - 0.15f)
                _player.Die(DeathKind.Tar);
        }
    }

    /// <summary>Floating relic: bobs, glows, sparkles; collected on touch.</summary>
    public class Relic : MonoBehaviour
    {
        public event Action<Relic> Collected;
        Transform _visual;
        Light2D _light;
        float _seed;
        bool _taken;

        public void Build(Material lit, Material additive)
        {
            _seed = transform.position.x * 0.37f;
            var col = gameObject.AddComponent<CircleCollider2D>();
            col.radius = 0.55f;
            col.isTrigger = true;

            _visual = new GameObject("Visual").transform;
            _visual.SetParent(transform, false);
            var glow = new GameObject("Glow");
            glow.transform.SetParent(_visual, false);
            var gsr = glow.AddComponent<SpriteRenderer>();
            gsr.sprite = Art.SoftDot;
            gsr.sharedMaterial = additive;
            gsr.color = Palette.Relic.WithAlpha(0.55f);
            gsr.sortingOrder = 24;
            glow.transform.localScale = Vector3.one * 2.4f;

            var sr = new GameObject("Idol").AddComponent<SpriteRenderer>();
            sr.transform.SetParent(_visual, false);
            sr.sprite = Art.RelicIdol;
            sr.sharedMaterial = lit;
            sr.sortingOrder = 25;

            _light = gameObject.AddComponent<Light2D>();
            _light.lightType = Light2D.LightType.Point;
            _light.color = Palette.Relic;
            _light.intensity = 1.2f;
            _light.pointLightOuterRadius = 3.2f;
            _light.pointLightInnerRadius = 0.2f;
            _light.falloffIntensity = 0.75f;
        }

        void Update()
        {
            if (_taken) return;
            float t = Time.time + _seed;
            _visual.localPosition = new Vector3(0f, Mathf.Sin(t * 2f) * 0.15f, 0f);
            _visual.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 1.3f) * 6f);
            _light.intensity = 1.1f + Mathf.Sin(t * 3f) * 0.25f;
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (_taken) return;
            var p = other.GetComponentInParent<PlayerController>();
            if (p == null || p.CurrentMode == PlayerController.Mode.Dead) return;
            if (GameLoop.Instance != null && GameLoop.Instance.State != RunState.Running) return;
            _taken = true;
            Collected?.Invoke(this);
            GameLoop.Instance?.CollectRelic();
            StartCoroutine(Ease.Tween(0.25f, k =>
            {
                _visual.localScale = Vector3.one * Mathf.Lerp(1.3f, 0f, k);
                _light.intensity = Mathf.Lerp(3f, 0f, k);
            }, Ease.OutCubic, unscaled: false));
            Destroy(gameObject, 0.3f);
        }
    }
}
