using System.IO;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace VerdantRelics.EditorTools
{
    /// <summary>
    /// Rebuilds Assets/Scenes/Main.unity, its materials and post-processing profile from code, so the
    /// scene setup is reviewable in git and reproducible. Menu: Verdant Relics ▸ Rebuild Main Scene.
    /// </summary>
    public static class SceneBuilder
    {
        const string Root = "Assets/_Game";
        const string ScenePath = "Assets/Scenes/Main.unity";
        const string UrpMaterials = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/";

        [MenuItem("Verdant Relics/Rebuild Main Scene")]
        public static string Build()
        {
            EnsureTmpEssentials();
            Directory.CreateDirectory(Root + "/Settings");

            var lit = AssetDatabase.LoadAssetAtPath<Material>(UrpMaterials + "Sprite-Lit-Default.mat");
            var unlit = AssetDatabase.LoadAssetAtPath<Material>(UrpMaterials + "Sprite-Unlit-Default.mat");
            if (lit == null || unlit == null) throw new System.Exception("URP 2D sprite materials not found.");
            var additive = EnsureAdditiveMaterial();
            var profile = EnsureVolumeProfile();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Camera + brain + post-processing
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 6.2f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.SkyTop;
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 200f;
            camGo.transform.position = new Vector3(8f, 3.2f, -10f);
            camGo.AddComponent<AudioListener>();
            var brain = camGo.AddComponent<CinemachineBrain>();
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 0.8f);
            var camData = cam.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camData.volumeLayerMask = 1; // Default layer — where the Global Volume lives

            // Gameplay camera: 2D follow (Position Composer) with impulse listener for shake
            var vcamGo = new GameObject("CM Gameplay");
            var vcam = vcamGo.AddComponent<CinemachineCamera>();
            vcam.Lens.OrthographicSize = 6.2f;
            vcam.Lens.NearClipPlane = 0.1f; vcam.Lens.FarClipPlane = 200f;
            var composer = vcamGo.AddComponent<CinemachinePositionComposer>();
            composer.CameraDistance = 10f;
            composer.Damping = new Vector3(0.7f, 0.35f, 0f);          // loose horizontal, tighter vertical
            composer.TargetOffset = new Vector3(0f, 1.2f, 0f);
            var comp = composer.Composition;
            comp.ScreenPosition = new Vector2(-0.08f, 0.18f);           // +y is DOWN in screen space: player sits low-left, room to see ahead
            comp.DeadZone.Enabled = true;
            comp.DeadZone.Size = new Vector2(0.1f, 0.22f);
            composer.Composition = comp;
            var look = composer.Lookahead;
            look.Enabled = true; look.Time = 0.6f; look.Smoothing = 8f; look.IgnoreY = true;
            composer.Lookahead = look;
            var listener = vcamGo.AddComponent<CinemachineImpulseListener>();
            listener.Gain = 1f;
            listener.ChannelMask = 1;
            listener.Use2DDistance = true;
            vcamGo.transform.position = camGo.transform.position;

            // Global 2D light: warm late-afternoon key
            var lightGo = new GameObject("Global Light 2D");
            var light = lightGo.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            light.color = Color.Lerp(Palette.SunCore, Palette.SkyHaze, 0.35f);
            light.intensity = 0.95f;

            // Global post-processing volume
            var volGo = new GameObject("Global Volume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 1f;
            vol.sharedProfile = profile;

            // Game bootstrap
            var gameGo = new GameObject("Game");
            var boot = gameGo.AddComponent<GameBootstrap>();
            boot.litMaterial = lit;
            boot.unlitMaterial = unlit;
            boot.additiveMaterial = additive;
            boot.gameplayCamera = vcam;

            // UI input: one EventSystem with the Input System module (project uses Input System only)
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            // Landscape only; desktop builds open on the title.
            PlayerSettings.productName = "Verdant Relics";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            // Highest quality tier for the desktop target
            QualitySettings.SetQualityLevel(QualitySettings.names.Length - 1, true);

            AssetDatabase.SaveAssets();
            return $"Built {ScenePath}";
        }

        static void EnsureTmpEssentials()
        {
            if (AssetDatabase.IsValidFolder("Assets/TextMesh Pro")) return;
            TMPro.TMP_PackageResourceImporter.ImportResources(true, false, false);
        }

        static Material EnsureAdditiveMaterial()
        {
            string path = Root + "/Settings/AdditiveGlow.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            var shader = Shader.Find("VerdantRelics/AdditiveSprite");
            if (shader == null) throw new System.Exception("Shader VerdantRelics/AdditiveSprite not found (did it compile?).");
            mat = new Material(shader) { name = "AdditiveGlow" };
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        static VolumeProfile EnsureVolumeProfile()
        {
            string path = Root + "/Settings/JungleVolume.asset";
            var existing = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (existing != null) AssetDatabase.DeleteAsset(path); // rebuilt from code every time
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            T Add<T>() where T : VolumeComponent
            {
                var c = profile.Add<T>(true);
                c.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(c, profile); // persist the override inside the asset
                return c;
            }

            var tone = Add<Tonemapping>();
            tone.mode.Override(TonemappingMode.ACES);

            var bloom = Add<Bloom>();
            bloom.threshold.Override(0.85f);
            bloom.intensity.Override(0.9f);
            bloom.scatter.Override(0.65f);
            bloom.tint.Override(Palette.SunCore);

            var vig = Add<Vignette>();
            vig.intensity.Override(0.3f);
            vig.smoothness.Override(0.45f);
            vig.color.Override(Palette.Shadow);

            var ca = Add<ColorAdjustments>();
            ca.postExposure.Override(0.25f);
            ca.contrast.Override(14f);
            ca.saturation.Override(10f);

            var wb = Add<WhiteBalance>();
            wb.temperature.Override(8f);

            var smh = Add<ShadowsMidtonesHighlights>();
            smh.shadows.Override(new Vector4(0.92f, 1.0f, 1.08f, 0f)); // teal shadow bounce
            smh.highlights.Override(new Vector4(1.06f, 1.02f, 0.94f, 0f)); // warm highlights

            var grain = Add<FilmGrain>();
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.12f);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }
    }
}
