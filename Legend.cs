using SonsSdk;
using TheForest.Utils;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;


namespace Wingsuit;

// The controls, on screen while they apply: the icon and name of the mode at the top, then one key and what it does
// per line, in the player's language and with the keys they have bound. It fades in with the controller in hand,
// pulses when the mode changes, and is gone when it is put away.
public static class Legend
{
    static GameObject _root;
    static CanvasGroup _group;
    static RectTransform _box, _iconRt;
    static RawImage _icon;
    static TextMeshProUGUI _title;
    static readonly List<(GameObject row, TextMeshProUGUI key, TextMeshProUGUI what, RectTransform cap)> _rows = new();
    static float _alpha, _pulse;
    static string _sig;

    public static Texture2D Icon(string name) => Assets.Tex(name);

    public static void Clear()
    {
        if (_root) Object.Destroy(_root);
        _root = null;
        _rows.Clear();
        _sig = null;
        _alpha = 0;
    }

    // The mode changed (the box pulses once).
    public static void Pulse() => _pulse = 1;

    static readonly Dictionary<string, string> _keys = new();
    static float _keysAt = -10;

    // What the player has bound to an action, as the game would write it (short), else the usual key.
    static string Key(InputAction a, string fallback)
    {
        if (a == null) return fallback;
        var id = a.name;
        if (_keys.TryGetValue(id, out var k)) return k;
        try
        {
            var s = InputActionRebindingExtensions.GetBindingDisplayString(a, InputBinding.DisplayStringOptions.DontIncludeInteractions, "MouseandKeyboardScheme");
            if (string.IsNullOrWhiteSpace(s)) s = InputActionRebindingExtensions.GetBindingDisplayString(a, InputBinding.DisplayStringOptions.DontIncludeInteractions, null);
            // (Bound on keyboard and pad alike: the keyboard's.)
            if (s != null && s.Contains('|')) s = s.Split('|')[0].Trim();
            k = string.IsNullOrWhiteSpace(s) || s.Length > (s.Contains('/') ? 14 : 9) ? fallback : s.Replace("Left Button", "LMB").Replace("Right Button", "RMB").Replace("Space", "Space");
        }
        catch { k = fallback; }
        _keys[id] = k;
        return k;
    }

    // Two directions of one axis (W/S, A/D): the game binds them as a composite.
    static string Axis(InputAction a, string fallback)
    {
        var k = Key(a, fallback);
        return k.Replace(" / ", "/").Replace("|", "/");
    }

    // The game writes an axis low end first (S/W): for going forward and back, the forward key first.
    static string Ahead(string k)
    {
        var parts = k.Split('/');
        return parts.Length == 2 ? parts[1] + "/" + parts[0] : k;
    }

    static Image Box(string name, Transform parent, Color c, int round = 0, float line = 0)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.color = c;
        img.raycastTarget = false;
        if (round > 0)
        {
            img.sprite = Rounded(round, line);
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 1;
        }
        return img;
    }

    static readonly Dictionary<string, Sprite> _sprites = new();

    // A rounded rectangle, 9-sliced: filled, or only its outline.
    static Sprite Rounded(int r, float line)
    {
        var key = r + "_" + line;
        if (_sprites.TryGetValue(key, out var sp) && sp) return sp;
        var n = r * 2 + 4;
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "WingsuitRound" + key, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        var px = new Color[n * n];
        for (var y = 0; y < n; y++)
            for (var x = 0; x < n; x++)
            {
                var dx = Mathf.Max(Mathf.Abs(x + 0.5f - n / 2f) - (n / 2f - r), 0);
                var dy = Mathf.Max(Mathf.Abs(y + 0.5f - n / 2f) - (n / 2f - r), 0);
                var d = Mathf.Sqrt(dx * dx + dy * dy) - r;
                var a = Mathf.Clamp01(0.5f - d);
                if (line > 0) a *= Mathf.Clamp01(d + line + 0.5f);
                px[y * n + x] = new Color(1, 1, 1, a);
            }
        t.SetPixels(px);
        t.Apply(false, true);
        sp = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(r + 1, r + 1, r + 1, r + 1));
        sp.hideFlags = HideFlags.HideAndDontSave;
        return _sprites[key] = sp;
    }

    static readonly Color Accent = new(0.86f, 0.2f, 0.14f);

    static TMP_FontAsset _font;
    static TMP_FontAsset Font => _font ??= GameResources.GetFont("RobotoCondensed-Regular SDF") ?? GameResources.GetFont("Roboto-Regular SDF") ?? TMP_Settings.defaultFontAsset;

    static TextMeshProUGUI Text(string name, Transform parent, float size, TextAlignmentOptions align)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.font = Font;
        t.fontSize = size;
        t.alignment = align;
        t.color = Color.white;
        t.enableWordWrapping = false;
        t.raycastTarget = false;
        return t;
    }

    const float Width = 120, RowH = 30, Top = 4;

    static void Build()
    {
        _root = new GameObject("WingsuitLegend");
        Object.DontDestroyOnLoad(_root);
        var canvas = _root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;
        var scaler = _root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1;
        _group = _root.AddComponent<CanvasGroup>();
        _group.alpha = 0;
        _group.interactable = false;
        _group.blocksRaycasts = false;
        // Bottom right, above the game's minimap and status rings.
        _box = Box("Legend", _root.transform, new Color(0.04f, 0.05f, 0.06f, 0.62f), 14).rectTransform;
        // A faint light rim round the panel.
        var rim = Box("Rim", _box, new Color(1, 1, 1, 0.1f), 14, 1.5f).rectTransform;
        rim.anchorMin = Vector2.zero;
        rim.anchorMax = Vector2.one;
        rim.offsetMin = rim.offsetMax = Vector2.zero;
        // A single prompt, low in the middle of the screen, while a fall is worth opening the suit for.
        _box.anchorMin = _box.anchorMax = new Vector2(0.5f, 0);
        _box.pivot = new Vector2(0.5f, 0);
        _box.anchoredPosition = new Vector2(0, 230);
        // Under the title: a short stripe of the wings' red fading into a thin light line.
        var line = Box("Line", _box, new Color(1, 1, 1, 0.16f), 1).rectTransform;
        line.anchorMin = new Vector2(0, 1);
        line.anchorMax = new Vector2(1, 1);
        line.pivot = new Vector2(0.5f, 1);
        line.sizeDelta = new Vector2(-28, 2);
        var stripe = Box("Stripe", line, Accent, 1).rectTransform;
        stripe.anchorMin = stripe.anchorMax = new Vector2(0, 0.5f);
        stripe.pivot = new Vector2(0, 0.5f);
        stripe.sizeDelta = new Vector2(46, 3);
        stripe.anchoredPosition = Vector2.zero;
        line.anchoredPosition = new Vector2(0, -Top + 4);
        var ig = new GameObject("Mode");
        ig.transform.SetParent(_box, false);
        _icon = ig.AddComponent<RawImage>();
        _icon.raycastTarget = false;
        _iconRt = _icon.rectTransform;
        _iconRt.anchorMin = _iconRt.anchorMax = new Vector2(0, 1);
        _iconRt.pivot = new Vector2(0.5f, 0.5f);
        _iconRt.anchoredPosition = new Vector2(34, -Top / 2);
        _iconRt.sizeDelta = new Vector2(40, 40);
        _title = Text("Title", _box, 25, TextAlignmentOptions.MidlineLeft);
        _title.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
        _title.characterSpacing = 4;
        var tr = _title.rectTransform;
        tr.anchorMin = new Vector2(0, 1);
        tr.anchorMax = new Vector2(1, 1);
        tr.pivot = new Vector2(0, 0.5f);
        tr.anchoredPosition = new Vector2(64, -Top / 2);
        tr.sizeDelta = new Vector2(-76, Top);
        // (The prompt is one line: no title row.)
        line.gameObject.SetActive(false);
        _icon.gameObject.SetActive(false);
        _title.gameObject.SetActive(false);
    }

    static void Rows(List<(string key, string what)> lines)
    {
        while (_rows.Count < lines.Count)
        {
            var row = new GameObject("Row");
            row.transform.SetParent(_box, false);
            var rt = row.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(0.5f, 1);
            rt.sizeDelta = new Vector2(0, RowH);
            // A key cap: a light outline round the key's name.
            // A key cap: dark, rounded, with a light rim and a lighter top edge.
            var cap = Box("Cap", rt, new Color(0.13f, 0.14f, 0.16f, 0.95f), 6).rectTransform;
            cap.anchorMin = cap.anchorMax = new Vector2(0, 0.5f);
            cap.pivot = new Vector2(0, 0.5f);
            cap.anchoredPosition = new Vector2(14, 0);
            var inner = Box("Rim", cap, new Color(1, 1, 1, 0.55f), 6, 1.5f).rectTransform;
            inner.anchorMin = Vector2.zero;
            inner.anchorMax = Vector2.one;
            inner.offsetMin = inner.offsetMax = Vector2.zero;
            var under = Box("Under", cap, new Color(0, 0, 0, 0.45f), 2).rectTransform;
            under.anchorMin = new Vector2(0, 0);
            under.anchorMax = new Vector2(1, 0);
            under.pivot = new Vector2(0.5f, 1);
            under.sizeDelta = new Vector2(-8, 2.5f);
            under.anchoredPosition = new Vector2(0, -1);
            var key = Text("Key", cap, 16, TextAlignmentOptions.Center);
            key.fontStyle = FontStyles.Bold;
            var kr = key.rectTransform;
            kr.anchorMin = Vector2.zero;
            kr.anchorMax = Vector2.one;
            kr.offsetMin = kr.offsetMax = Vector2.zero;
            var what = Text("What", rt, 19, TextAlignmentOptions.MidlineLeft);
            what.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
            what.characterSpacing = 2;
            what.color = new Color(1, 1, 1, 0.92f);
            var wr = what.rectTransform;
            wr.anchorMin = new Vector2(0, 0);
            wr.anchorMax = new Vector2(1, 1);
            wr.offsetMin = new Vector2(112, 0);
            wr.offsetMax = new Vector2(-10, 0);
            _rows.Add((row, key, what, cap));
        }
        var widest = Width;
        for (var i = 0; i < _rows.Count; i++)
        {
            var r = _rows[i];
            var on = i < lines.Count;
            r.row.SetActive(on);
            if (!on) continue;
            r.key.text = lines[i].key;
            r.what.text = lines[i].what;
            var capW = Mathf.Clamp(r.key.preferredWidth + 18, 34, 110);
            r.cap.sizeDelta = new Vector2(capW, 25);
            var wr = r.what.rectTransform;
            wr.offsetMin = new Vector2(14 + capW + 12, 0);
            r.row.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, -Top - 6 - i * RowH);
            widest = Mathf.Max(widest, 14 + capW + 12 + r.what.preferredWidth + 18);
        }
        _box.sizeDelta = new Vector2(Mathf.Min(widest, 460), Top + 14 + lines.Count * RowH);
    }

    public static void Tick()
    {
        var flying = Flight.Flying;
        // Only the way in: gone the moment the wings open.
        var want = Flight.Offer && !flying && LocalPlayer.IsInWorld && Config.Legend;
        if (!want && _alpha <= 0) { if (_root && _root.activeSelf) _root.SetActive(false); return; }
        if (!_root) Build();
        if (!_root.activeSelf) _root.SetActive(true);
        var dt = Time.unscaledDeltaTime;
        _alpha = Mathf.MoveTowards(_alpha, want ? 1 : 0, dt * (want ? 6 : 10));
        _group.alpha = _alpha;
        if (!want) return;
        if (Time.unscaledTime - _keysAt > 5) { _keysAt = Time.unscaledTime; _keys.Clear(); _sig = null; }
        var map = Sons.Input.InputSystem.InputMapping.@default;
        var lines = new List<(string, string)> { (Key(map.Jump, "Space"), Lang.T(Lang.Open)) };
        var sig = (flying ? "f" : "o") + string.Join("|", lines);
        if (sig != _sig)
        {
            if (_sig != null && _sig[0] != sig[0]) Pulse();
            _sig = sig;
            _icon.texture = Icon("wingsuit");
            _icon.enabled = _icon.texture;
            _title.text = Lang.T(Lang.Title);
            Rows(lines);
        }
        _pulse = Mathf.MoveTowards(_pulse, 0, dt * 2.5f);
        var s = 1 + Mathf.Sin(_pulse * Mathf.PI) * 0.35f;
        _iconRt.localScale = new Vector3(s, s, 1);
    }
}
