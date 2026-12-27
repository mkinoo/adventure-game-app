using UnityEngine;

namespace VerdantRelics
{
    /// <summary>
    /// Procedural animation for the explorer: parts are painted sprites on a small hierarchy, driven by
    /// normalized speed (gait, lean, bob), state (jump, swing, stumble, death) and secondary motion
    /// (scarf lag, landing squash, idle breathing). Tunables are public for live tuning.
    /// </summary>
    public class PlayerVisual : MonoBehaviour
    {
        [Header("Gait")]
        public float stepFreq = 2.6f;
        public float legSwing = 38f;
        public float armSwing = 42f;
        public float bobAmp = 0.07f;
        public float leanDeg = 7f;
        [Header("Feel")]
        public float landSquash = 0.84f;
        public float breatheAmp = 0.018f;

        PlayerController _pc;
        Transform _root, _body, _head, _hat, _legF, _legB, _armF, _armB, _scarf, _pack;
        SpriteRenderer[] _renderers;
        float _phase, _gaitAmp, _squashT = 1f, _scarfAngle, _deathT;
        float _lastLandImpact;

        public Transform Root => _root;

        public void Build(PlayerController pc, Material lit)
        {
            _pc = pc;
            _root = new GameObject("Visual").transform;
            _root.SetParent(transform, false);

            _body = Part("Body", _root, null, new Vector3(0f, 0.62f), 0, lit);
            _legB = Part("LegBack", _body, Art.Leg, new Vector3(-0.05f, 0.02f), 38, lit, Palette.Shadow, 0.28f);
            _armB = Part("ArmBack", _body, Art.Arm, new Vector3(-0.02f, 0.5f), 37, lit, Palette.Shadow, 0.28f);
            _scarf = Part("Scarf", _body, Art.ScarfTail, new Vector3(-0.12f, 0.53f), 39, lit);
            _pack = Part("Pack", _body, Art.Backpack, new Vector3(-0.22f, 0.32f), 41, lit);
            Part("Torso", _body, Art.Torso, Vector3.zero, 42, lit);
            _legF = Part("LegFront", _body, Art.Leg, new Vector3(0.05f, 0.02f), 43, lit);
            _head = Part("Head", _body, Art.Head, new Vector3(0.02f, 0.58f), 44, lit);
            _hat = Part("Hat", _head, Art.Hat, new Vector3(0f, 0.33f), 45, lit);
            _armF = Part("ArmFront", _body, Art.Arm, new Vector3(0.02f, 0.5f), 46, lit);
            _scarf.localRotation = Quaternion.Euler(0, 0, 195f);
            _hat.localRotation = Quaternion.Euler(0, 0, 6f);

            _renderers = _root.GetComponentsInChildren<SpriteRenderer>();
            _pc.Landed += impact => { _lastLandImpact = impact; if (impact > 4f) _squashT = 0f; };
            _pc.Respawned += () => _deathT = 0f;
        }

        Transform Part(string name, Transform parent, Sprite sprite, Vector3 pos, int order, Material mat, Color? tint = null, float tintAmt = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            if (sprite != null)
            {
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.sharedMaterial = mat;
                sr.sortingOrder = order;
                // Far limbs sit slightly in shadow: depth without a second sprite set.
                sr.color = tint.HasValue ? Color.Lerp(Palette.UiParchment, tint.Value, tintAmt) : Palette.UiParchment;
            }
            return go.transform;
        }

        void LateUpdate()
        {
            if (_pc == null) return;
            float dt = Time.deltaTime;
            var v = _pc.Velocity;
            float speedN = Mathf.Clamp01(Mathf.Abs(v.x) / _pc.runSpeed);
            float t = Time.time;

            _root.localScale = new Vector3(_pc.Facing, 1f, 1f);

            float legF = 0, legB = 0, armF = 0, armB = 0, lean = 0, bob = 0, headTilt = 0;
            switch (_pc.CurrentMode)
            {
                case PlayerController.Mode.Normal when _pc.Grounded:
                {
                    _gaitAmp = Mathf.MoveTowards(_gaitAmp, speedN, dt / 0.3f * 1.5f); // settle, never freeze
                    _phase += dt * stepFreq * Mathf.Lerp(0.6f, 1f, speedN) * Mathf.PI * 2f;
                    float s = Mathf.Sin(_phase);
                    legF = s * legSwing * _gaitAmp;
                    legB = -s * legSwing * _gaitAmp;
                    armF = -s * armSwing * _gaitAmp;
                    armB = s * armSwing * _gaitAmp;
                    bob = Mathf.Abs(Mathf.Cos(_phase)) * bobAmp * _gaitAmp;
                    lean = -leanDeg * _gaitAmp;
                    // idle breathing + arm sway
                    float idle = 1f - _gaitAmp;
                    armF += Mathf.Sin(t * 1.6f) * 4f * idle;
                    armB += Mathf.Sin(t * 1.6f + 0.8f) * 4f * idle;
                    headTilt = Mathf.Sin(t * 0.9f) * 3f * idle;
                    break;
                }
                case PlayerController.Mode.Normal:
                {
                    _gaitAmp = Mathf.MoveTowards(_gaitAmp, 0f, dt * 3f);
                    bool rising = v.y > 0.5f;
                    legF = rising ? 40f : 15f;
                    legB = rising ? -25f : -10f;
                    armF = rising ? 150f : 70f;
                    armB = rising ? 120f : -60f;
                    lean = -Mathf.Clamp(v.x * _pc.Facing, -6f, 6f) * 1.2f;
                    break;
                }
                case PlayerController.Mode.Swinging:
                {
                    float sway = Mathf.Sin(t * 3f) * 10f;
                    armF = 168f; armB = 178f;
                    legF = 15f + sway; legB = -10f + sway * 1.3f;
                    lean = Mathf.Clamp(-v.x * 2f, -18f, 18f);
                    break;
                }
                case PlayerController.Mode.Stumbling:
                    lean = 22f;
                    armF = 120f + Mathf.Sin(t * 30f) * 25f;
                    armB = 100f + Mathf.Cos(t * 30f) * 25f;
                    legF = 30f; legB = -20f;
                    break;
                case PlayerController.Mode.Dead:
                    _deathT += dt;
                    armF = 160f + Mathf.Sin(t * 22f) * 22f;
                    armB = 150f + Mathf.Cos(t * 22f) * 22f;
                    legF = Mathf.Sin(t * 18f) * 20f; legB = -legF;
                    lean = _pc.LastDeath == DeathKind.Pit ? _deathT * 400f : Mathf.Sin(t * 8f) * 8f;
                    break;
            }

            _legF.localRotation = Quaternion.Euler(0, 0, legF);
            _legB.localRotation = Quaternion.Euler(0, 0, legB);
            _armF.localRotation = Quaternion.Euler(0, 0, armF);
            _armB.localRotation = Quaternion.Euler(0, 0, armB);
            _head.localRotation = Quaternion.Euler(0, 0, headTilt - lean * 0.3f);

            // Landing squash & stretch
            _squashT = Mathf.Min(1f, _squashT + dt / 0.16f);
            float squash = Mathf.Lerp(landSquash, 1f, Ease.OutBack(_squashT));
            float stretch = (_pc.CurrentMode == PlayerController.Mode.Normal && !_pc.Grounded) ? 1f + Mathf.Clamp(v.y * 0.006f, -0.04f, 0.06f) : 1f;
            float breathe = 1f + Mathf.Sin(t * Mathf.PI) * breatheAmp * (1f - _gaitAmp);
            _body.localScale = new Vector3(1f / Mathf.Sqrt(squash * stretch), squash * stretch * breathe, 1f);
            _body.localPosition = new Vector3(0f, 0.62f * squash + bob, 0f);
            _body.localRotation = Quaternion.Euler(0, 0, lean);

            // Scarf: lags behind motion, flutters with speed (secondary motion)
            float targetScarf = 195f - Mathf.Clamp(Mathf.Abs(v.x) * 4f + Mathf.Max(0f, -v.y) * 3f, 0f, 45f)
                                + Mathf.Sin(t * (6f + speedN * 10f)) * (4f + 8f * speedN);
            _scarfAngle = Mathf.Lerp(_scarfAngle == 0 ? targetScarf : _scarfAngle, targetScarf, 1f - Mathf.Exp(-dt / 0.08f));
            _scarf.localRotation = Quaternion.Euler(0, 0, _scarfAngle);
            _pack.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(_phase) * 3f * _gaitAmp);

            // Invulnerability blink
            float alpha = _pc.Invulnerable && _pc.CurrentMode != PlayerController.Mode.Dead
                ? (Mathf.Repeat(Time.time * 12f, 1f) < 0.5f ? 0.35f : 1f) : 1f;
            foreach (var r in _renderers) { var c = r.color; c.a = alpha; r.color = c; }
        }
    }
}
