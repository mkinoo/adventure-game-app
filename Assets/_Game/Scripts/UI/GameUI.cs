using Unity.Scripting.LifecycleManagement;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.OnScreen;

namespace VerdantRelics
{
    /// <summary>
    /// Builds and drives the whole shell from code: Title → HUD → Pause → Ended, with 0.3 s fades,
    /// milestone moments and touch controls. Every screen hangs off GameLoop's events; nothing here
    /// owns run state.
    /// </summary>
    [AutoStaticsCleanup] // statics reset on entering Play mode, even without a domain reload
    public partial class GameUI : MonoBehaviour
    {
        public static GameUI Instance { get; private set; }

        GameLoop _loop;
        Canvas _canvas;
        CanvasGroup _title, _hud, _pause, _end, _touch, _fade;
        UnityEngine.UI.Image _flash;
        RectTransform _safe;
        TextMeshProUGUI _relicCount, _timer, _score, _toast, _endBanner, _endStats, _endHint;
        readonly List<UnityEngine.UI.Image> _relicIcons = new();
        readonly List<UnityEngine.UI.Image> _lifeIcons = new();
        UnityEngine.UI.Button _pauseResume, _endAgain;
        int _shownScore;
        Coroutine _scoreRoutine;
        bool _touchEnabled;

        public SafeAreaFitter SafeArea { get; private set; }
        public UnityEngine.UI.Button PauseButton { get; private set; }
        public CanvasGroup TitleGroup => _title;
        public CanvasGroup HudGroup => _hud;
        public CanvasGroup PauseGroup => _pause;
        public CanvasGroup EndGroup => _end;

        /// <summary>The one switch for on-screen controls; defaults to Application.isMobilePlatform.</summary>
        public bool TouchControlsEnabled
        {
            get => _touchEnabled;
            set { _touchEnabled = value; if (_touch) SetGroup(_touch, value && _loop != null && _loop.State == RunState.Running); }
        }

        public void Build(GameLoop loop, int relicTarget)
        {
            Instance = this;
            _loop = loop;

            var cgo = new GameObject("UI", typeof(RectTransform));
            cgo.transform.SetParent(transform, false);
            _canvas = cgo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 10;
            var scaler = cgo.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            cgo.AddComponent<UnityEngine.UI.GraphicRaycaster>();

            // Full-bleed layers (outside the safe area): scrims live inside each screen, fades on top.
            _safe = UiKit.Stretch("SafeArea", cgo.transform);
            SafeArea = _safe.gameObject.AddComponent<SafeAreaFitter>();

            BuildTitle(cgo.transform);
            BuildHud(relicTarget);
            BuildTouch();
            BuildPause(cgo.transform);
            BuildEnd(cgo.transform);

            var flash = UiKit.Stretch("Flash", cgo.transform);
            _flash = UiKit.Image(flash, null, Palette.Relic.WithAlpha(0f));
            var fade = UiKit.Stretch("Fade", cgo.transform);
            UiKit.Image(fade, null, Palette.UiInk, raycast: true);
            _fade = fade.gameObject.AddComponent<CanvasGroup>();
            _fade.alpha = 1f;
            _fade.blocksRaycasts = false;

            loop.StateChanged += OnState;
            loop.RelicsChanged += OnRelic;
            loop.LivesChanged += OnLives;
            loop.ScoreChanged += OnScore;
            loop.RestartRequested += skip => StartCoroutine(RestartRoutine(skip));

            SetGroup(_title, true); SetGroup(_hud, false); SetGroup(_pause, false); SetGroup(_end, false); SetGroup(_touch, false);
            TouchControlsEnabled = Application.isMobilePlatform;
            StartCoroutine(UiAnim.Fade(_fade, 0f, 0.6f)); // fade in from ink on every scene load
            OnLives(loop.Lives);
            _score.text = "0";
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        static void SetGroup(CanvasGroup g, bool on)
        {
            if (g == null) return;
            g.alpha = on ? 1f : 0f;
            g.interactable = on;
            g.blocksRaycasts = on;
            g.gameObject.SetActive(on);
        }

        IEnumerator Show(CanvasGroup g, bool on, float dur = 0.3f)
        {
            if (on)
            {
                g.gameObject.SetActive(true);
                g.interactable = true; g.blocksRaycasts = true;
                yield return UiAnim.Fade(g, 1f, dur);
            }
            else
            {
                g.interactable = false; g.blocksRaycasts = false;
                yield return UiAnim.Fade(g, 0f, dur);
                g.gameObject.SetActive(false);
            }
        }

        // ------------------------------------------------------------ State → screens
        void OnState(RunState s)
        {
            switch (s)
            {
                case RunState.Running:
                    if (_title.gameObject.activeSelf) StartCoroutine(Show(_title, false));
                    if (_pause.gameObject.activeSelf) StartCoroutine(Show(_pause, false, 0.2f));
                    StartCoroutine(Show(_hud, true));
                    if (_touchEnabled) StartCoroutine(Show(_touch, true));
                    AudioDirector.Instance?.SetDucked(false);
                    EventSystem.current?.SetSelectedGameObject(null);
                    break;
                case RunState.Paused:
                    StartCoroutine(Show(_pause, true, 0.2f));
                    AudioDirector.Instance?.SetDucked(true);
                    EventSystem.current?.SetSelectedGameObject(_pauseResume.gameObject);
                    break;
                case RunState.Won:
                case RunState.Lost:
                    StartCoroutine(EndMoment(s == RunState.Won));
                    break;
            }
        }

        IEnumerator EndMoment(bool won)
        {
            if (_touch.gameObject.activeSelf) StartCoroutine(Show(_touch, false));
            // flash → sting → banner → payoff → hold
            StartCoroutine(Flash(won ? Palette.Relic : Palette.Danger, 0.6f));
            AudioDirector.Instance?.Play(won ? Synth.WinSting : Synth.LoseSting, 1f, 0f);
            if (won && FxDirector.Instance != null)
            {
                var cam = Camera.main.transform.position;
                FxDirector.Instance.Play(Fx.Confetti, new Vector2(cam.x - 4f, cam.y - 3f), 40);
                FxDirector.Instance.Play(Fx.Confetti, new Vector2(cam.x + 4f, cam.y - 3f), 40);
            }
            yield return new WaitForSecondsRealtime(won ? 0.9f : 1.3f);

            _endBanner.text = won ? "RELICS RECOVERED" : (_loop.TimeLeft <= 0f ? "NIGHT FALLS" : "THE JUNGLE WINS");
            _endBanner.color = won ? Palette.Relic : Palette.Danger;
            _endStats.text = $"<size=70%><color=#{ColorUtility.ToHtmlStringRGB(Palette.UiMuted)}>RELICS</color></size>  {_loop.RelicsCollected}/{_loop.relicsTarget}" +
                             $"     <size=70%><color=#{ColorUtility.ToHtmlStringRGB(Palette.UiMuted)}>TIME LEFT</color></size>  {FormatTime(_loop.TimeLeft)}" +
                             $"     <size=70%><color=#{ColorUtility.ToHtmlStringRGB(Palette.UiMuted)}>SCORE</color></size>  0";
            StartCoroutine(Show(_end, true, 0.3f));
            var banner = _endBanner.transform;
            banner.localScale = Vector3.zero;
            yield return Ease.Tween(0.35f, k => banner.localScale = Vector3.one * Ease.OutBack(k), x => x);
            // payoff: score counts up
            int target = _loop.Score;
            yield return Ease.Tween(0.8f, k =>
            {
                int v = Mathf.RoundToInt(target * k);
                _endStats.text = _endStats.text.Substring(0, _endStats.text.LastIndexOf("</size>  ") + 9) + v.ToString("N0");
            }, Ease.OutCubic);
            EventSystem.current?.SetSelectedGameObject(_endAgain.gameObject);
        }

        IEnumerator Flash(Color c, float alpha)
        {
            yield return Ease.Tween(0.12f, k => _flash.color = c.WithAlpha(Mathf.Lerp(alpha, 0f, k)), Ease.OutCubic);
        }

        IEnumerator RestartRoutine(bool skipTitle)
        {
            _fade.blocksRaycasts = true;
            yield return UiAnim.Fade(_fade, 1f, 0.3f);
            _loop.LoadFresh(skipTitle);
        }

        // ------------------------------------------------------------ HUD reactions
        void OnRelic(int count)
        {
            _relicCount.text = $"{count}<size=60%><color=#{ColorUtility.ToHtmlStringRGB(Palette.UiMuted)}>/{_loop.relicsTarget}</color></size>";
            StartCoroutine(UiAnim.Pop(_relicCount.transform, 1.35f, 0.25f));
            if (count - 1 >= 0 && count - 1 < _relicIcons.Count)
            {
                var icon = _relicIcons[count - 1];
                icon.color = Color.white;
                StartCoroutine(UiAnim.Pop(icon.transform, 1.6f, 0.3f));
            }
            if (count < _loop.relicsTarget) StartCoroutine(Flash(Palette.Relic, 0.18f));
        }

        void OnLives(int lives)
        {
            for (int i = 0; i < _lifeIcons.Count; i++)
            {
                bool alive = i < lives;
                var c = alive ? Color.white : Palette.UiInk.WithAlpha(0.6f);
                if (_lifeIcons[i].color != c && !alive) StartCoroutine(UiAnim.Pop(_lifeIcons[i].transform, 1.4f, 0.25f));
                _lifeIcons[i].color = c;
            }
        }

        void OnScore(int score, int delta)
        {
            if (_scoreRoutine != null) StopCoroutine(_scoreRoutine);
            int from = _shownScore;
            _scoreRoutine = StartCoroutine(Ease.Tween(0.4f, k => { _shownScore = Mathf.RoundToInt(Mathf.Lerp(from, score, k)); _score.text = _shownScore.ToString("N0"); }, Ease.OutCubic));
            _toast.text = delta > 0 ? $"+{delta:N0}" : $"{delta:N0}";
            _toast.color = delta > 0 ? Palette.Relic : Palette.Danger;
            StopCoroutine(nameof(Toast));
            StartCoroutine(nameof(Toast));
        }

        IEnumerator Toast()
        {
            var rt = _toast.rectTransform;
            yield return Ease.Tween(0.9f, k =>
            {
                rt.anchoredPosition = new Vector2(0, -150 - 30 * k);
                _toast.alpha = k < 0.7f ? 1f : 1f - (k - 0.7f) / 0.3f;
                rt.localScale = Vector3.one * (k < 0.15f ? Mathf.Lerp(0.6f, 1.15f, k / 0.15f) : Mathf.Lerp(1.15f, 1f, (k - 0.15f) / 0.85f));
            }, x => x);
            _toast.alpha = 0f;
        }

        void Update()
        {
            if (_loop == null || _timer == null) return;
            float t = _loop.TimeLeft;
            _timer.text = FormatTime(t);
            bool low = t < 30f && _loop.State == RunState.Running;
            _timer.color = low ? Color.Lerp(Palette.UiParchment, Palette.Danger, 0.5f + 0.5f * Mathf.Sin(Time.time * 8f)) : Palette.UiParchment;
        }

        static string FormatTime(float t)
        {
            int s = Mathf.CeilToInt(t);
            return $"{s / 60}:{s % 60:00}";
        }

        // ------------------------------------------------------------ Builders
        void BuildTitle(Transform canvas)
        {
            var root = UiKit.Stretch("Title", canvas);
            _title = root.gameObject.AddComponent<CanvasGroup>();

            // soft vignette scrim so the live backdrop stays visible but text reads
            var scrim = UiKit.Stretch("Scrim", root);
            UiKit.Image(scrim, UiKit.Shadow, Palette.UiInk.WithAlpha(0.45f), sliced: true);
            scrim.offsetMin = new Vector2(-200, -200); scrim.offsetMax = new Vector2(200, 200);

            var safe = UiKit.Stretch("TitleSafe", root);
            safe.gameObject.AddComponent<SafeAreaFitter>();

            var name = UiKit.Text("GameName", safe, "VERDANT RELICS", UiKit.Title, Palette.Relic, spacing: 12f, outline: 0.22f);
            name.rectTransform.anchorMin = new Vector2(0, 0.6f); name.rectTransform.anchorMax = new Vector2(1, 0.6f);
            name.rectTransform.sizeDelta = new Vector2(0, 200);
            name.fontMaterial.SetFloat("_UnderlayOffsetY", -0.6f);
            name.fontMaterial.SetFloat("_UnderlaySoftness", 0.5f);
            name.fontMaterial.SetColor("_UnderlayColor", Palette.Shadow.WithAlpha(0.8f));
            name.fontMaterial.EnableKeyword("UNDERLAY_ON");

            var sub = UiKit.Text("Tagline", safe, "Recover the seven lost relics before nightfall", UiKit.Label, Palette.UiParchment, bold: false, spacing: 2f, outline: 0.2f);
            sub.rectTransform.anchorMin = new Vector2(0, 0.48f); sub.rectTransform.anchorMax = new Vector2(1, 0.48f);
            sub.rectTransform.sizeDelta = new Vector2(0, 60);

            var prompt = UiKit.Text("Prompt", safe, "PRESS SPACE OR TAP TO BEGIN", UiKit.Body, Palette.UiParchment, spacing: 10f, outline: 0.25f);
            prompt.rectTransform.anchorMin = new Vector2(0, 0.25f); prompt.rectTransform.anchorMax = new Vector2(1, 0.25f);
            prompt.rectTransform.sizeDelta = new Vector2(0, 60);
            prompt.gameObject.AddComponent<PromptPulse>();

            var hint = UiKit.Text("Controls", safe, "MOVE  A D / ARROWS      JUMP · SWING  SPACE      DROP FROM VINE  S / DOWN      PAUSE  ESC", UiKit.Caption, Palette.UiMuted, spacing: 4f, outline: 0.25f);
            hint.rectTransform.anchorMin = new Vector2(0, 0.07f); hint.rectTransform.anchorMax = new Vector2(1, 0.07f);
            hint.rectTransform.sizeDelta = new Vector2(0, 40);

            // tap anywhere: an invisible full-screen button (Raycast Receiver draws nothing)
            var tap = UiKit.Stretch("TapToStart", root);
            tap.SetAsFirstSibling();
            var rr = tap.gameObject.AddComponent<UnityEngine.UI.RaycastReceiver>();
            var btn = tap.gameObject.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = rr;
            btn.transition = UnityEngine.UI.Selectable.Transition.None;
            btn.onClick.AddListener(() => { AudioDirector.Instance?.Play(Synth.Click); _loop.StartRun(); });
        }

        void BuildHud(int relicTarget)
        {
            var root = UiKit.Stretch("HUD", _safe);
            _hud = root.gameObject.AddComponent<CanvasGroup>();
            float m = UiKit.S4;

            // Relics (top-left)
            var relics = UiKit.Panel("RelicsPanel", root, new Vector2(0, 1), new Vector2(0, 1), new Vector2(m, -m), new Vector2(96 + relicTarget * 58, 128));
            var cap = UiKit.Text("Caption", relics, "RELICS", UiKit.Caption, UiKit.TextSecondary, TextAlignmentOptions.TopLeft, spacing: 8f, outline: 0f);
            cap.rectTransform.offsetMin = new Vector2(UiKit.S3, 0); cap.rectTransform.offsetMax = new Vector2(-UiKit.S3, -UiKit.S2);
            for (int i = 0; i < relicTarget; i++)
            {
                var ic = UiKit.Rect("Relic" + i, relics, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0.5f, 0.5f), new Vector2(UiKit.S3 + 26 + i * 58, 44), new Vector2(50, 60));
                var img = UiKit.Image(ic, Art.RelicIdol, Palette.UiInk.WithAlpha(0.75f));
                _relicIcons.Add(img);
            }
            _relicCount = UiKit.Text("Count", relics, $"0<size=60%>/{relicTarget}</size>", UiKit.Heading, Palette.UiParchment, TextAlignmentOptions.Right);
            _relicCount.rectTransform.anchorMin = new Vector2(1, 0); _relicCount.rectTransform.anchorMax = new Vector2(1, 0);
            _relicCount.rectTransform.pivot = new Vector2(1, 0);
            _relicCount.rectTransform.sizeDelta = new Vector2(140, 80);
            _relicCount.rectTransform.anchoredPosition = new Vector2(-UiKit.S3, 14);
            relics.sizeDelta = new Vector2(UiKit.S3 * 2 + relicTarget * 58 + 140, 128);

            // Daylight timer (top-center)
            var timer = UiKit.Panel("TimerPanel", root, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -m), new Vector2(260, 128));
            var tcap = UiKit.Text("Caption", timer, "DAYLIGHT", UiKit.Caption, UiKit.TextSecondary, TextAlignmentOptions.Top, spacing: 8f, outline: 0f);
            tcap.rectTransform.offsetMax = new Vector2(0, -UiKit.S2);
            _timer = UiKit.Text("Time", timer, "4:00", UiKit.Display * 0.8f, Palette.UiParchment, TextAlignmentOptions.Bottom);
            _timer.rectTransform.offsetMin = new Vector2(0, 6);

            // Score + lives (top-right, left of the pause button)
            var score = UiKit.Panel("ScorePanel", root, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-m - 112 - UiKit.S3, -m), new Vector2(470, 128));
            var scap = UiKit.Text("Caption", score, "SCORE", UiKit.Caption, UiKit.TextSecondary, TextAlignmentOptions.TopLeft, spacing: 8f, outline: 0f);
            scap.rectTransform.offsetMin = new Vector2(UiKit.S3, 0); scap.rectTransform.offsetMax = new Vector2(0, -UiKit.S2);
            _score = UiKit.Text("Score", score, "0", UiKit.Heading, Palette.UiParchment, TextAlignmentOptions.BottomLeft);
            _score.rectTransform.offsetMin = new Vector2(UiKit.S3, 10);
            for (int i = 0; i < _loop.startLives; i++)
            {
                var ic = UiKit.Rect("Life" + i, score, new Vector2(1, 0), new Vector2(1, 0), new Vector2(0.5f, 0.5f), new Vector2(-UiKit.S3 - 26 - i * 58, 42), new Vector2(52, 26));
                _lifeIcons.Add(UiKit.Image(ic, Art.Hat, Color.white));
            }
            _toast = UiKit.Text("Toast", score, "", UiKit.Label, Palette.Relic, TextAlignmentOptions.Center);
            _toast.rectTransform.anchorMin = _toast.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _toast.rectTransform.sizeDelta = new Vector2(300, 60);
            _toast.alpha = 0f;

            // Pause button — always present, not a touch-only control
            var pb = UiKit.Rect("PauseButton", root, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-m, -m), new Vector2(112, 128));
            var pimg = UiKit.Image(pb, UiKit.Rounded, Color.white, sliced: true, raycast: true);
            PauseButton = pb.gameObject.AddComponent<UnityEngine.UI.Button>();
            PauseButton.targetGraphic = pimg;
            var cb = PauseButton.colors;
            cb.normalColor = UiKit.PanelColor; cb.highlightedColor = Color.Lerp(Palette.Moss, Palette.MidCanopy, 0.45f);
            cb.pressedColor = Palette.KhakiDark; cb.selectedColor = cb.normalColor;
            PauseButton.colors = cb;
            var icon = UiKit.Rect("Icon", pb, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56, 56));
            UiKit.Image(icon, UiKit.PauseIcon, Palette.UiParchment);
            PauseButton.onClick.AddListener(() => { AudioDirector.Instance?.Play(Synth.Click); _loop.Pause(); });
            pb.gameObject.AddComponent<ButtonFeel>();
        }

        void BuildTouch()
        {
            var root = UiKit.Stretch("TouchControls", _safe);
            _touch = root.gameObject.AddComponent<CanvasGroup>();

            var stickBase = UiKit.Rect("StickBase", root, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), new Vector2(220, 220), new Vector2(260, 260));
            UiKit.Image(stickBase, UiKit.Circle, Palette.UiInk.WithAlpha(0.35f));
            var knob = UiKit.Rect("Stick", stickBase, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120, 120));
            UiKit.Image(knob, UiKit.Circle, Palette.UiParchment.WithAlpha(0.6f), raycast: true);
            var stick = knob.gameObject.AddComponent<OnScreenStick>();
            stick.controlPath = "<Gamepad>/leftStick"; // feeds the Move action's existing gamepad binding
            stick.movementRange = 90f;

            var jump = UiKit.Rect("JumpButton", root, new Vector2(1, 0), new Vector2(1, 0), new Vector2(0.5f, 0.5f), new Vector2(-200, 200), new Vector2(200, 200));
            UiKit.Image(jump, UiKit.Circle, Palette.Relic.WithAlpha(0.55f), raycast: true);
            var jl = UiKit.Text("Label", jump, "JUMP", UiKit.Label, Palette.UiInk, outline: 0f);
            var ob = jump.gameObject.AddComponent<OnScreenButton>();
            ob.controlPath = "<Gamepad>/buttonSouth"; // feeds the Jump action's existing gamepad binding
            _ = jl;
        }

        void BuildPause(Transform canvas)
        {
            var root = UiKit.Stretch("Pause", canvas);
            _pause = root.gameObject.AddComponent<CanvasGroup>();
            var scrim = UiKit.Stretch("Scrim", root);
            UiKit.Image(scrim, null, Palette.UiInk.WithAlpha(0.7f), raycast: true);
            var safe = UiKit.Stretch("PauseSafe", root);
            safe.gameObject.AddComponent<SafeAreaFitter>();

            var panel = UiKit.Panel("PausePanel", safe, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(780, 720), Palette.UiPanel);
            var h = UiKit.Text("Heading", panel, "PAUSED", UiKit.Heading, Palette.Relic, TextAlignmentOptions.Top, spacing: 14f);
            h.rectTransform.offsetMax = new Vector2(0, -UiKit.S5);

            _pauseResume = UiKit.Button("Resume", panel, "Resume", new Vector2(520, 96), () => _loop.Resume());
            ((RectTransform)_pauseResume.transform).anchoredPosition = new Vector2(0, 150);
            var restart = UiKit.Button("Restart", panel, "Restart run", new Vector2(520, 96), () => _loop.Restart(true));
            ((RectTransform)restart.transform).anchoredPosition = new Vector2(0, 38);
            var quit = UiKit.Button("Quit", panel, "Quit to title", new Vector2(520, 96), () => _loop.Restart(false));
            ((RectTransform)quit.transform).anchoredPosition = new Vector2(0, -74);

            var music = UiKit.Slider("MusicVolume", panel, "Music", AudioGain.Music, v => AudioGain.Music = v);
            ((RectTransform)music.transform.parent).anchoredPosition = new Vector2(0, -190);
            var sfx = UiKit.Slider("SfxVolume", panel, "Effects", AudioGain.Sfx, v => { AudioGain.Sfx = v; });
            ((RectTransform)sfx.transform.parent).anchoredPosition = new Vector2(0, -270);
        }

        void BuildEnd(Transform canvas)
        {
            var root = UiKit.Stretch("End", canvas);
            _end = root.gameObject.AddComponent<CanvasGroup>();
            var scrim = UiKit.Stretch("Scrim", root);
            UiKit.Image(scrim, null, Palette.UiInk.WithAlpha(0.62f), raycast: true);
            var safe = UiKit.Stretch("EndSafe", root);
            safe.gameObject.AddComponent<SafeAreaFitter>();

            _endBanner = UiKit.Text("Banner", safe, "RELICS RECOVERED", UiKit.Display * 1.3f, Palette.Relic, spacing: 12f, outline: 0.22f);
            _endBanner.rectTransform.anchorMin = _endBanner.rectTransform.anchorMax = new Vector2(0.5f, 0.68f);
            _endBanner.rectTransform.sizeDelta = new Vector2(1800, 160);

            var stats = UiKit.Panel("Stats", safe, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 0), new Vector2(1240, 130), Palette.UiPanel);
            _endStats = UiKit.Text("StatsText", stats, "", UiKit.Heading * 0.8f, Palette.UiParchment, spacing: 4f);

            _endAgain = UiKit.Button("PlayAgain", safe, "Play again", new Vector2(420, 100), () => { if (_loop.CanLeaveEndScreen) _loop.Restart(true); });
            var ar = (RectTransform)_endAgain.transform;
            ar.anchorMin = ar.anchorMax = new Vector2(0.5f, 0.3f);
            ar.anchoredPosition = new Vector2(-230, 0);
            var title = UiKit.Button("ToTitle", safe, "Title screen", new Vector2(420, 100), () => { if (_loop.CanLeaveEndScreen) _loop.Restart(false); });
            var tr = (RectTransform)title.transform;
            tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 0.3f);
            tr.anchoredPosition = new Vector2(230, 0);

            _endHint = UiKit.Text("Hint", safe, "SPACE TO PLAY AGAIN", UiKit.Caption, Palette.UiMuted, spacing: 8f, outline: 0.25f);
            _endHint.rectTransform.anchorMin = _endHint.rectTransform.anchorMax = new Vector2(0.5f, 0.2f);
            _endHint.rectTransform.sizeDelta = new Vector2(800, 40);
        }
    }
}
