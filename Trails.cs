using TheForest.Utils;

namespace Wingsuit;

// Thin vapour streaming off the wingtips: at high speed, and when a hard pull-up loads the wings. Every flyer's,
// local and remote, from one world-space particle system that borrows the campfire's smoke.
public static class Trails
{
    public static float Start = 34, Full = 52, Spacing = 0.35f, Life = 0.9f, Size = 0.22f, Alpha = 0.55f;
    static ParticleSystem _ps;
    static Material _mat;
    static bool _looked;
    static readonly Dictionary<Flyer, (Vector3 l, Vector3 r)> _last = new();

    public static void Late()
    {
        if (!Config.Trails || Flyers.Me == null && Flyers.All.Count == 0) { if (_last.Count > 0) _last.Clear(); return; }
        // (Flyers who have landed are forgotten.)
        if (_last.Count > Flyers.All.Count + 1) _last.Clear();
        foreach (var f in Flyers.Visible())
        {
            if (!f.LHand || !f.RHand || f.Open < 0.9f) { _last.Remove(f); continue; }
            var spd = f.Speed;
            var k = Mathf.Clamp01((spd - Start) / (Full - Start)) + f.Flare * Mathf.Clamp01((spd - 22) / 14f);
            if (k <= 0.02f) { _last.Remove(f); continue; }
            var ps = System();
            if (!ps) return;
            var l = Tip(f.LHand, f.LFore);
            var r = Tip(f.RHand, f.RFore);
            if (_last.TryGetValue(f, out var was))
            {
                Lay(ps, was.l, l, f.Vel, Mathf.Clamp01(k));
                Lay(ps, was.r, r, f.Vel, Mathf.Clamp01(k));
            }
            _last[f] = (l, r);
        }
    }

    // A little past the wrist, where the cloth ends.
    static Vector3 Tip(Transform hand, Transform fore) => hand.position + (hand.position - fore.position).normalized * 0.12f;

    // Puffs laid evenly along the path since last frame, so a fast flyer leaves a line, not dots.
    static void Lay(ParticleSystem ps, Vector3 from, Vector3 to, Vector3 vel, float k)
    {
        var d = Vector3.Distance(from, to);
        if (d > 25) return;
        var n = Mathf.Min(Mathf.CeilToInt(d / Spacing), 24);
        for (var i = 1; i <= n; i++)
        {
            var p = Vector3.Lerp(from, to, i / (float)n) + Random.insideUnitSphere * 0.03f;
            var a = (byte)(255 * Alpha * k);
            ps.Emit(p, vel * 0.04f + Random.insideUnitSphere * 0.15f, Size * (0.8f + Random.value * 0.4f), Life * (0.6f + 0.4f * k), new Color32(255, 255, 255, a));
        }
    }

    static ParticleSystem System()
    {
        if (_ps) return _ps;
        if (!_looked)
        {
            _looked = true;
            foreach (var p in Resources.FindObjectsOfTypeAll<ParticleSystem>())
            {
                if (!p || p.gameObject.scene.IsValid() || p.name != "SmokeParticle" || p.transform.root.name != "FireSphereParticles") continue;
                var src = p.GetComponent<ParticleSystemRenderer>()?.sharedMaterial;
                if (!src) continue;
                _mat = new Material(src) { name = "WingsuitVapour", hideFlags = HideFlags.HideAndDontSave };
                if (_mat.HasProperty("_BaseColor")) _mat.SetColor("_BaseColor", new Color(0.95f, 0.97f, 1f, 1));
                if (_mat.HasProperty("_MultiplyAlpha")) _mat.SetFloat("_MultiplyAlpha", 1.2f);
                // (It fades out close to the camera: your own trails start right beside your eyes.)
                if (_mat.HasProperty("_FadeStart")) _mat.SetFloat("_FadeStart", 0.3f);
                if (_mat.HasProperty("_InverseFade")) _mat.SetFloat("_InverseFade", 1);
                break;
            }
            Core.Log("vapour " + (_mat ? "from campfire smoke" : "not found"));
        }
        if (!_mat) return null;
        var go = new GameObject("WingsuitVapour");
        Object.DontDestroyOnLoad(go);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifierMultiplier = 0;
        main.maxParticles = 3000;
        var em = ps.emission;
        em.enabled = false;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.08f), new GradientAlphaKey(0.5f, 0.45f), new GradientAlphaKey(0, 1) });
        col.color = new ParticleSystem.MinMaxGradient(g);
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = _mat;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Play();
        return _ps = ps;
    }

    public static void Clear()
    {
        _last.Clear();
        if (_ps) Object.Destroy(_ps.gameObject);
        _ps = null;
    }
}

// A skydiver's audible altimeter on the wrist: quiet high up, then beeps that come faster and higher as the ground
// (or water) comes up, judged by how soon you would reach it at the rate you are sinking.
public static class Altimeter
{
    public const string Beep = "event:/SotF Events/player sounds/Tracker/Tracker MiniBeeps";
    public static float Warn = 7, Height = 90, Slowest = 0.85f, Fastest = 0.09f, Volume = 0.55f, Arm = 1.2f;
    static float _next, _since;

    public static void Begin() => _since = Time.time;

    public static void Tick()
    {
        if (!Config.Altimeter || !Flight.Flying || Time.time - _since < Arm) return;
        var sink = -Flight.V.y;
        var clear = Flight.Clear;
        if (sink < 1.5f || clear > Height) { _next = 0; return; }
        var t = clear / sink;
        if (t > Warn) { _next = 0; return; }
        if (Time.time < _next) return;
        var k = Mathf.Clamp01(t / Warn);
        _next = Time.time + Mathf.Lerp(Fastest, Slowest, k * k);
        var cam = LocalPlayer.MainCamTr;
        Core.Sound(Beep, cam.position - cam.up * 0.4f, Volume * (1.2f - 0.4f * k), Mathf.Lerp(1.35f, 1f, k));
    }
}
