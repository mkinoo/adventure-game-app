using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace VerdantRelics
{
    /// <summary>
    /// Scene entry point. The Main scene holds only the camera rig, global light, post-processing
    /// volume, EventSystem and this component; everything else (art, level, player, audio, UI) is
    /// generated here at startup.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameBootstrap : MonoBehaviour
    {
        [Header("Materials (assigned by the scene builder)")]
        public Material litMaterial;       // URP 2D Sprite-Lit-Default
        public Material unlitMaterial;     // URP 2D Sprite-Unlit-Default
        public Material additiveMaterial;  // VerdantRelics/AdditiveSprite

        [Header("Camera")]
        public CinemachineCamera gameplayCamera;
        public float titlePanSpeed = 0.5f;

        [Header("Start")]
        public Vector2 playerSpawn = new(2f, 0.2f);

        public PlayerController Player { get; private set; }
        public LevelBuilder Level { get; private set; }
        public GameLoop Loop { get; private set; }

        Transform _titleTarget;
        float _stepTimer;

        void Awake()
        {
            Loop = gameObject.AddComponent<GameLoop>();
            var cam = Camera.main;
            if (gameplayCamera == null) gameplayCamera = FindAnyObjectByType<CinemachineCamera>();

            var fx = new GameObject("Fx").AddComponent<FxDirector>();
            fx.Build(unlitMaterial, additiveMaterial, cam.transform);

            var audio = new GameObject("Audio").AddComponent<AudioDirector>();
            audio.Build();

            Player = BuildPlayer();

            Level = new GameObject("Level").AddComponent<LevelBuilder>();
            Level.Build(Player, cam.transform, litMaterial, unlitMaterial, additiveMaterial);
            Loop.relicsTarget = Level.RelicCount;

            var ui = new GameObject("Shell").AddComponent<GameUI>();
            ui.Build(Loop, Level.RelicCount);

            var input = gameObject.AddComponent<GameInput>();
            input.player = Player;

            // Title backdrop: the live jungle, slowly panning
            _titleTarget = new GameObject("TitlePan").transform;
            _titleTarget.position = new Vector3(playerSpawn.x + 6f, playerSpawn.y, 0f); // same framing as gameplay
            if (gameplayCamera != null)
            {
                gameplayCamera.Follow = _titleTarget;
                gameplayCamera.ForceCameraPosition(new Vector3(_titleTarget.position.x, 3.4f, -10f), Quaternion.identity);
            }

            WireFeedback();
            Loop.StateChanged += s =>
            {
                if (s == RunState.Running && gameplayCamera != null) gameplayCamera.Follow = Player.transform;
            };
        }

        PlayerController BuildPlayer()
        {
            var go = new GameObject("Explorer");
            go.transform.position = playerSpawn;
            go.AddComponent<Rigidbody2D>();
            go.AddComponent<CapsuleCollider2D>();
            var pc = go.AddComponent<PlayerController>();
            var vis = go.AddComponent<PlayerVisual>();
            vis.Build(pc, litMaterial);

            // A soft warm fill that keeps the explorer readable in the shade
            var light = new GameObject("FillLight").AddComponent<Light2D>();
            light.transform.SetParent(go.transform, false);
            light.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            light.lightType = Light2D.LightType.Point;
            light.color = Palette.SunCore;
            light.intensity = 0.35f;
            light.pointLightOuterRadius = 4f;
            light.pointLightInnerRadius = 0.3f;
            light.falloffIntensity = 0.7f;
            return pc;
        }

        void WireFeedback()
        {
            var fx = FxDirector.Instance;
            var au = AudioDirector.Instance;
            var p = Player;

            p.Jumped += () => { au.Play(Synth.Jump, 0.8f); fx.Play(Fx.Dust, p.transform.position, 6); };
            p.Landed += impact =>
            {
                if (impact < 5f) return;
                au.Play(Synth.Land, Mathf.Clamp01(impact / 14f));
                fx.Play(Fx.Dust, p.transform.position, Mathf.RoundToInt(Mathf.Clamp(impact, 4f, 12f)));
                if (impact > 12f) fx.Shake(fx.shakeLand);
            };
            p.GrabbedVine += () => { au.Play(Synth.VineGrab); fx.Play(Fx.Leaves, p.HandPoint, 10); };
            p.Stumbled += () => { au.Play(Synth.Hurt); fx.Play(Fx.Dust, p.transform.position, 14); fx.Shake(fx.shakeHit); };
            p.Respawned += () => fx.Play(Fx.Sparkle, (Vector2)p.transform.position + Vector2.up, 20);
            // The camera holds still on a death instead of chasing the body down a pit
            p.Died += _ => { if (gameplayCamera != null) gameplayCamera.Follow = null; };
            p.Respawned += () => { if (gameplayCamera != null) gameplayCamera.Follow = p.transform; };
            p.Died += kind =>
            {
                Vector2 at = p.transform.position;
                switch (kind)
                {
                    case DeathKind.Water: au.Play(Synth.Splash); fx.Play(Fx.Splash, new Vector2(at.x, -0.2f), 28); break;
                    case DeathKind.Tar: au.Play(Synth.TarGloop); fx.Play(Fx.TarBlob, new Vector2(at.x, 0.1f), 22); break;
                    case DeathKind.Bite:
                        au.Play(Synth.Bite); fx.Play(Fx.Bite, at + Vector2.up * 0.4f, 18);
                        fx.Play(Fx.Splash, new Vector2(at.x, -0.2f), 18); break;
                    default: au.Play(Synth.Hurt); break;
                }
                fx.Shake(fx.shakeDeath);
            };

            Level.RelicCollected += r =>
            {
                au.Play(Synth.RelicChime, 1f, 0f);
                fx.Play(Fx.Sparkle, r.transform.position, 26);
                fx.Shake(0.08f);
            };
            Level.CrocSnapped += c =>
            {
                float d = Mathf.Abs(c.transform.position.x - p.transform.position.x);
                if (d < 10f) au.Play(Synth.Bite, Mathf.Lerp(0.5f, 0.1f, d / 10f), 0.1f);
            };
        }

        void Update()
        {
            if (Loop.State == RunState.Ready && _titleTarget != null)
            {
                var t = _titleTarget.position;
                t.x += titlePanSpeed * Time.deltaTime;
                if (t.x > Level.LevelLength * 0.45f) t.x = playerSpawn.x + 6f;
                _titleTarget.position = t;
            }

            // Footfalls: tiny dust puffs and soft steps while running on the ground
            if (Player.Grounded && Player.CurrentMode == PlayerController.Mode.Normal && Mathf.Abs(Player.Velocity.x) > 2f)
            {
                _stepTimer -= Time.deltaTime;
                if (_stepTimer <= 0f)
                {
                    _stepTimer = 0.19f;
                    AudioDirector.Instance.Play(Synth.Step, 0.35f, 0.15f);
                    FxDirector.Instance.Play(Fx.Dust, Player.transform.position, 2);
                }
            }
        }
    }
}
