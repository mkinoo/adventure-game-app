using Unity.Scripting.LifecycleManagement;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

namespace VerdantRelics
{
    public enum Fx { Dust, Sparkle, Splash, TarBlob, Leaves, Confetti, Bite, Ember }

    /// <summary>
    /// One pooled ParticleSystem per effect kind (Emit-driven, never instantiated per event), plus
    /// ambient fireflies/motes and camera impulses. Every color comes from the Palette.
    /// </summary>
    [AutoStaticsCleanup] // statics reset on entering Play mode, even without a domain reload
    public partial class FxDirector : MonoBehaviour
    {
        public static FxDirector Instance { get; private set; }

        [Header("Tunables")]
        public float shakeLand = 0.15f;
        public float shakeHit = 0.45f;
        public float shakeDeath = 0.7f;

        readonly Dictionary<Fx, ParticleSystem> _systems = new();
        CinemachineImpulseSource _impulse;

        public void Build(Material alpha, Material additive, Transform cameraTransform)
        {
            Instance = this;
            // Particles sample the material's main texture: give them the soft dot instead of a white quad.
            alpha = new Material(alpha) { name = "FxAlpha", mainTexture = Art.SoftDot.texture };
            additive = new Material(additive) { name = "FxAdditive", mainTexture = Art.SoftDot.texture };
            _impulse = gameObject.AddComponent<CinemachineImpulseSource>();
            _impulse.ImpulseDefinition.ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform;
            _impulse.ImpulseDefinition.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump;
            _impulse.ImpulseDefinition.ImpulseDuration = 0.25f;
            _impulse.ImpulseDefinition.ImpulseChannel = 1;
            _impulse.DefaultVelocity = new Vector3(0.2f, -1f, 0f);

            Make(Fx.Dust, alpha, 0.45f, 1.6f, new Vector2(0.18f, 0.42f), Palette.Loam, Palette.Moss, 0.3f, 61, 0.25f);
            Make(Fx.Sparkle, additive, 0.7f, 3.2f, new Vector2(0.12f, 0.3f), Palette.Relic, Palette.SunCore, -0.1f, 62, 0.35f);
            Make(Fx.Splash, alpha, 0.6f, 4.5f, new Vector2(0.14f, 0.3f), Palette.WaterLight, Palette.UiParchment, 1.6f, 62, 0.2f, cone: true);
            Make(Fx.TarBlob, alpha, 0.8f, 3f, new Vector2(0.14f, 0.32f), Palette.Tar, Palette.TarSheen, 1.4f, 62, 0.2f, cone: true);
            Make(Fx.Leaves, alpha, 1.1f, 2.4f, new Vector2(0.12f, 0.24f), Palette.Leaf, Palette.Moss, 0.25f, 62, 0.4f);
            Make(Fx.Confetti, additive, 1.4f, 7f, new Vector2(0.1f, 0.24f), Palette.Relic, Palette.RelicGem, 0.9f, 63, 0.3f, cone: true);
            Make(Fx.Bite, alpha, 0.5f, 3.5f, new Vector2(0.15f, 0.3f), Palette.Danger, Palette.Scarf, 0.8f, 62, 0.2f);
            Make(Fx.Ember, additive, 0.6f, 1.5f, new Vector2(0.1f, 0.2f), Palette.Danger, Palette.Relic, -0.2f, 62, 0.3f);

            BuildAmbient(additive, alpha, cameraTransform);
        }

        void Make(Fx kind, Material mat, float life, float speed, Vector2 size, Color a, Color b, float gravity,
                  int order, float radius, bool cone = false)
        {
            var go = new GameObject("Fx_" + kind);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startColor = new ParticleSystem.MinMaxGradient(a, b);
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 300;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

            var em = ps.emission;
            em.enabled = false;

            var shape = ps.shape;
            shape.enabled = true;
            if (cone)
            {
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 28f;
                shape.radius = radius;
                shape.rotation = new Vector3(-90f, 0f, 0f);
            }
            else
            {
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = radius;
            }

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1), new Keyframe(0.6f, 0.8f), new Keyframe(1, 0)));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 0.6f), new GradientAlphaKey(0, 1) });
            col.color = g;

            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.dampen = 0.12f;
            limit.limit = 20f;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.sortingOrder = order;
            r.renderMode = ParticleSystemRenderMode.Billboard;

            ps.Play();
            _systems[kind] = ps;
        }

        void BuildAmbient(Material additive, Material alpha, Transform cam)
        {
            // Fireflies: slow drifting glowing points, the "inhabited" seller — above the bloom threshold on purpose.
            var ff = new GameObject("Fireflies");
            ff.transform.SetParent(cam, false);
            ff.transform.localPosition = new Vector3(0f, 0f, 10f);
            var ps = ff.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
            main.startColor = new ParticleSystem.MinMaxGradient(Palette.Firefly, Palette.Relic);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 60;
            var em = ps.emission; em.rateOverTime = 5f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(26f, 9f, 1f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.5f; noise.frequency = 0.4f; noise.scrollSpeed = 0.2f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.2f), new GradientAlphaKey(0.3f, 0.5f), new GradientAlphaKey(1, 0.75f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var r = ff.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = additive; r.sortingOrder = 70;
            ps.Play();

            // Motes: dust drifting down the light shafts' direction, barely visible.
            var mo = new GameObject("Motes");
            mo.transform.SetParent(cam, false);
            mo.transform.localPosition = new Vector3(0f, 2f, 10f);
            var mps = mo.AddComponent<ParticleSystem>();
            mps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var mm = mps.main;
            mm.loop = true;
            mm.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
            mm.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.25f);
            mm.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
            mm.startColor = Palette.SunCore.WithAlpha(0.45f);
            mm.simulationSpace = ParticleSystemSimulationSpace.World;
            mm.maxParticles = 80;
            mm.gravityModifier = 0.003f;
            var mem = mps.emission; mem.rateOverTime = 8f;
            var msh = mps.shape; msh.shapeType = ParticleSystemShapeType.Box; msh.scale = new Vector3(26f, 12f, 1f);
            var mcol = mps.colorOverLifetime; mcol.enabled = true; mcol.color = g;
            var mr = mo.GetComponent<ParticleSystemRenderer>(); mr.sharedMaterial = alpha; mr.sortingOrder = 69;
            mps.Play();
        }

        public void Play(Fx kind, Vector2 pos, int count)
        {
            if (!_systems.TryGetValue(kind, out var ps)) return;
            var ep = new ParticleSystem.EmitParams { position = new Vector3(pos.x, pos.y, 0f), applyShapeToPosition = true };
            ps.Emit(ep, count);
        }

        public void Shake(float force)
        {
            if (_impulse != null && force > 0f) _impulse.GenerateImpulse(force);
        }

        void OnDestroy() { if (Instance == this) Instance = null; }
    }
}
