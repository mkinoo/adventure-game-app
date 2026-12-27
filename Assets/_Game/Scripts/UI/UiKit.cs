using Unity.Scripting.LifecycleManagement;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace VerdantRelics
{
    /// <summary>
    /// UI direction: "Expedition journal — deep-jungle panels with parchment type, gold accents and
    /// bold letter-spaced caps; soft rounded corners, a darker bottom edge for depth."
    /// Tokens (colors, type scale, spacing) are defined once here.
    /// </summary>
    [AutoStaticsCleanup] // statics reset on entering Play mode, even without a domain reload
    public static partial class UiKit
    {
        // Type scale @1920x1080: caption, body, label, heading, display, title
        public const float Caption = 22, Body = 28, Label = 34, Heading = 52, Display = 80, Title = 150;
        // Spacing scale
        public const float S1 = 8, S2 = 16, S3 = 24, S4 = 32, S5 = 48;

        public static Color PanelColor => Palette.UiPanel.WithAlpha(0.92f);
        public static Color PanelEdge => Palette.UiInk;
        public static Color Accent => Palette.Relic;
        public static Color TextPrimary => Palette.UiParchment;
        public static Color TextSecondary => Palette.UiMuted;

        static Sprite _rounded, _circle, _pauseIcon, _shadow;

        /// <summary>9-sliced rounded rect with a darker bottom lip, white (tinted by Image.color).</summary>
        public static Sprite Rounded
        {
            get
            {
                if (_rounded != null) return _rounded;
                const int s = 64, r = 18;
                var c = new PixelCanvas(s, s);
                c.Shape((x, y) => Sdf.RoundBox(x, y, 32, 32, 31, 31, r), (x, y, d) =>
                {
                    float lip = Mathf.Clamp01((10f - y) / 6f);         // darker bottom edge
                    float hi = Mathf.Clamp01((y - 52f) / 8f) * 0.12f;  // inner top highlight
                    float v = 1f - lip * 0.35f + hi;
                    return new Color(v, v, v, 1f);
                });
                var tex = c.ToTexture();
                _rounded = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r + 2, r + 2, r + 2, r + 2));
                _rounded.name = "ui_rounded";
                return _rounded;
            }
        }

        public static Sprite Shadow
        {
            get
            {
                if (_shadow != null) return _shadow;
                const int s = 96, r = 40;
                var c = new PixelCanvas(s, s);
                for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float d = Sdf.RoundBox(x + 0.5f, y + 0.5f, 48, 48, 30, 30, 12);
                    float a = Mathf.Clamp01(1f - (d + 6f) / 22f);
                    c.Px[y * s + x] = new Color(1, 1, 1, a * a);
                }
                _shadow = Sprite.Create(c.ToTexture(), new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
                _shadow.name = "ui_shadow";
                return _shadow;
            }
        }

        public static Sprite Circle
        {
            get
            {
                if (_circle != null) return _circle;
                var c = new PixelCanvas(128, 128);
                c.Shape((x, y) => Sdf.Circle(x, y, 64, 64, 62), Color.white);
                _circle = c.ToSprite(new Vector2(0.5f, 0.5f));
                _circle.name = "ui_circle";
                return _circle;
            }
        }

        public static Sprite PauseIcon
        {
            get
            {
                if (_pauseIcon != null) return _pauseIcon;
                var c = new PixelCanvas(64, 64);
                c.Shape((x, y) => Sdf.RoundBox(x, y, 22, 32, 7, 22, 3), Color.white);
                c.Shape((x, y) => Sdf.RoundBox(x, y, 42, 32, 7, 22, 3), Color.white);
                _pauseIcon = c.ToSprite(new Vector2(0.5f, 0.5f));
                _pauseIcon.name = "ui_pause";
                return _pauseIcon;
            }
        }

        // ------------------------------------------------------------ Factories
        public static RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
                                         Vector2 anchoredPos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin; rt.anchorMax = anchorMax; rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos; rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Stretch(string name, Transform parent)
        {
            var rt = Rect(name, parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static UnityEngine.UI.Image Image(RectTransform rt, Sprite sprite, Color color, bool sliced = false, bool raycast = false)
        {
            var img = rt.gameObject.AddComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.color = color;
            img.type = sliced ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            img.raycastTarget = raycast;
            img.preserveAspect = !sliced && sprite != null;
            return img;
        }

        /// <summary>A panel: soft drop shadow + rounded body.</summary>
        public static RectTransform Panel(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color? color = null)
        {
            var root = Rect(name, parent, anchor, anchor, pivot, pos, size);
            var sh = Stretch("Shadow", root);
            sh.offsetMin = new Vector2(-18, -26); sh.offsetMax = new Vector2(18, 10);
            Image(sh, Shadow, Palette.Shadow.WithAlpha(0.55f), sliced: true);
            var body = Stretch("Body", root);
            Image(body, Rounded, color ?? PanelColor, sliced: true);
            return root;
        }

        public static TextMeshProUGUI Text(string name, Transform parent, string text, float size, Color color,
                                           TextAlignmentOptions align = TextAlignmentOptions.Center, bool bold = true,
                                           float spacing = 3f, float outline = 0.16f)
        {
            var rt = Stretch(name, parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            t.characterSpacing = spacing;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            if (outline > 0f)
            {
                t.outlineWidth = outline;
                t.outlineColor = Palette.UiInk;
            }
            return t;
        }

        public static UnityEngine.UI.Button Button(string name, Transform parent, string label, Vector2 size, System.Action onClick)
        {
            var rt = Rect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            var img = Image(rt, Rounded, Color.white, sliced: true, raycast: true);
            var btn = rt.gameObject.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            var cb = btn.colors;
            cb.normalColor = Color.Lerp(Palette.UiPanel, Palette.MidCanopy, 0.6f);
            cb.highlightedColor = Color.Lerp(Palette.Moss, Palette.MidCanopy, 0.45f);
            cb.selectedColor = cb.highlightedColor;
            cb.pressedColor = Color.Lerp(Palette.Relic, Palette.KhakiDark, 0.4f);
            cb.disabledColor = Palette.UiMuted.WithAlpha(0.5f);
            cb.fadeDuration = 0.12f;
            btn.colors = cb;
            var lbl = Text("Label", rt, label.ToUpperInvariant(), Label, TextPrimary, spacing: 6f);
            lbl.rectTransform.offsetMin = new Vector2(S2, 0); lbl.rectTransform.offsetMax = new Vector2(-S2, 0);
            btn.onClick.AddListener(() => { AudioDirector.Instance?.Play(Synth.Click, 0.8f, 0.02f); onClick?.Invoke(); });
            rt.gameObject.AddComponent<ButtonFeel>();
            return btn;
        }

        public static UnityEngine.UI.Slider Slider(string name, Transform parent, string label, float value, System.Action<float> onChange)
        {
            var row = Rect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620, 64));
            var lbl = Text("Label", row, label.ToUpperInvariant(), Body, TextSecondary, TextAlignmentOptions.Left, spacing: 5f, outline: 0f);
            lbl.rectTransform.anchorMax = new Vector2(0.32f, 1f);

            var area = Rect("Slider", row, new Vector2(0.36f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0, 40));
            area.offsetMin = new Vector2(0, -20); area.offsetMax = new Vector2(0, 20);
            var bg = Stretch("Track", area);
            bg.offsetMin = new Vector2(0, 12); bg.offsetMax = new Vector2(0, -12);
            Image(bg, Rounded, Palette.UiInk.WithAlpha(0.9f), sliced: true, raycast: true);

            var fillArea = Stretch("FillArea", area);
            fillArea.offsetMin = new Vector2(4, 14); fillArea.offsetMax = new Vector2(-4, -14);
            var fill = Stretch("Fill", fillArea);
            var fillImg = Image(fill, Rounded, Palette.Relic, sliced: true);

            var handleArea = Stretch("HandleArea", area);
            handleArea.offsetMin = new Vector2(18, 0); handleArea.offsetMax = new Vector2(-18, 0);
            var handle = Rect("Handle", handleArea, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40, 0));
            var hImg = Image(handle, Circle, Palette.UiParchment, raycast: true);

            var s = area.gameObject.AddComponent<UnityEngine.UI.Slider>();
            s.fillRect = fill;
            s.handleRect = handle;
            s.targetGraphic = hImg;
            s.minValue = 0; s.maxValue = 1;
            s.value = value;
            var cb = s.colors;
            cb.highlightedColor = Palette.Relic; cb.selectedColor = Palette.Relic; cb.pressedColor = Palette.SunCore;
            s.colors = cb;
            s.onValueChanged.AddListener(v => onChange?.Invoke(v));
            _ = fillImg;
            return s;
        }
    }

    /// <summary>Hover / press scale feedback on buttons (unscaled time, so it works while paused).</summary>
    public class ButtonFeel : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        float _target = 1f;
        void Update()
        {
            float s = Mathf.Lerp(transform.localScale.x, _target, 1f - Mathf.Exp(-Time.unscaledDeltaTime / 0.06f));
            transform.localScale = new Vector3(s, s, 1f);
        }
        public void OnPointerEnter(PointerEventData e) => _target = 1.06f;
        public void OnPointerExit(PointerEventData e) => _target = 1f;
        public void OnPointerDown(PointerEventData e) => _target = 0.95f;
        public void OnPointerUp(PointerEventData e) => _target = 1.04f;
        public void OnSelect(BaseEventData e) => _target = 1.06f;
        public void OnDeselect(BaseEventData e) => _target = 1f;
    }

    /// <summary>
    /// Keeps HUD and menus inside Screen.safeArea (notches, rounded corners). Apply(Rect) is public so a
    /// check can feed it an inset rect; Update re-applies the real safe area when it changes.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class SafeAreaFitter : MonoBehaviour
    {
        Rect _applied;
        public bool overrideActive;

        void Update()
        {
            if (overrideActive) return;
            if (Screen.safeArea != _applied) Apply(Screen.safeArea);
        }

        public void Apply(Rect area)
        {
            _applied = area;
            var rt = (RectTransform)transform;
            float w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
            rt.anchorMin = new Vector2(area.xMin / w, area.yMin / h);
            rt.anchorMax = new Vector2(area.xMax / w, area.yMax / h);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        public void ApplyReal() { overrideActive = false; Apply(Screen.safeArea); }
    }

    /// <summary>Pulses a CanvasGroup's alpha 0.5↔1 over ~1.6 s on unscaled time — marks a prompt as interactive.</summary>
    public class PromptPulse : MonoBehaviour
    {
        CanvasGroup _cg;
        void Awake() { if (!TryGetComponent(out _cg)) _cg = gameObject.AddComponent<CanvasGroup>(); }
        void Update() => _cg.alpha = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / 1.6f);
    }

    public static class UiAnim
    {
        public static IEnumerator Fade(CanvasGroup cg, float to, float dur)
        {
            float from = cg.alpha;
            yield return Ease.Tween(dur, k => cg.alpha = Mathf.Lerp(from, to, k), Ease.OutCubic);
        }

        public static IEnumerator Pop(Transform t, float peak = 1.25f, float dur = 0.18f)
        {
            Vector3 baseScale = Vector3.one;
            yield return Ease.Tween(dur, k =>
            {
                float s = k < 0.4f ? Mathf.Lerp(1f, peak, Ease.OutCubic(k / 0.4f)) : Mathf.Lerp(peak, 1f, Ease.OutBack((k - 0.4f) / 0.6f));
                t.localScale = baseScale * s;
            }, x => x);
            t.localScale = baseScale;
        }
    }
}
