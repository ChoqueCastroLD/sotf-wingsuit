using Sons.FieldOfView;
using Sons.Gameplay;
using Sons.Player;
using Sons.Weapon;
using TheForest.Utils;

namespace Wingsuit;

// The wind of one flyer: the glider's rush, a howl at high speed and the suit's cloth flapping.
// The local player hears it at the camera, other players at the flyer.
public class Wind
{
    FMOD.Studio.EventInstance _rush, _howl, _flap;
    float _gust, _seed = Random.value * 100;

    public void Update(Vector3 at, float speed, float flare, float tuck, bool local)
    {
        var k = Mathf.Clamp01(speed / 50f);
        _gust = Mathf.PerlinNoise(_seed, Time.time * 0.7f);
        var rush = Mathf.Clamp01(0.25f + k * 0.9f);
        Core.Loop(ref _rush, Fx.RushEvent, at, rush * (local ? 1 : 0.9f), 0.9f + k * 0.35f, "glide_speed", Mathf.Clamp01(speed / 25f));
        var howl = Mathf.Clamp01((speed - 30) / 20f) * (0.55f + _gust * 0.45f);
        Core.Loop(ref _howl, Fx.HowlEvent, at, howl, 0.95f + k * 0.2f, "wind", Mathf.Clamp01(0.4f + k * 0.6f));
        var flap = Mathf.Clamp01(0.2f + k * 0.6f + flare * 0.5f - tuck * 0.25f) * (0.6f + _gust * 0.4f);
        Core.Loop(ref _flap, Fx.FlapEvent, at, flap, 0.85f + k * 0.5f + flare * 0.2f, "wind", Mathf.Clamp01(0.3f + k * 0.7f));
    }

    public void Stop()
    {
        Core.Stop(ref _rush);
        Core.Stop(ref _howl);
        Core.Stop(ref _flap);
    }
}

// What the local flyer feels: wind, the view widening and shaking with speed, streaks of air, the whoosh of trees
// going by. No words on screen.
public static class Fx
{
    public const string RushEvent = "event:/player/actions/glider_windrush", HowlEvent = "event:/ambient/wind/wind_intense", FlapEvent = "event:/ambient/wind/tent_flaps";
    const string ClothFlip = "event:/SotF Events/player sounds/Crafting/StealthArmour/crafting_stealthArmour_clothFlip",
        TarpLift = "event:/SotF Events/player sounds/Build Sounds/build_tarp_lift",
        GliderImpact = "event:/SotF Events/player sounds/Glider/Glider_Impact",
        BodyFall = "event:/player/foley/body_fall", BodyFallHuge = "event:/player/foley/body_fall_huge",
        WaterSoft = "event:/physics/water/water_impact_soft", LandVox = "event:/player/player_vox/player_land",
        Breath = "event:/player/foley/breathing/breathe_exert", Whoosh = "event:/player/foley/whoosh/stick_whoosh",
        FlyBy = "event:/endgame/amb_endgame/plane_whoosh";

    // What counts as something to fly into: the hang glider's own list, plus the ground.
    static int _obstacles;
    public static int Obstacles
    {
        get
        {
            if (_obstacles != 0) return _obstacles;
            var mask = LayerMask.GetMask("Terrain", "Default", "Prop", "TreeTrunk");
            try
            {
                var g = LocalPlayer.GameObject.GetComponentInChildren<PlayerHangGliderAction>(true);
                if (g && g._hangGliderSettings) mask |= g._hangGliderSettings.ObstacleLayers.value;
            }
            catch (Exception e) { Core.Err(e); }
            return _obstacles = mask;
        }
    }

    static readonly Wind _wind = new();
    static FovManager _fov;
    static GameObject _fovKey;
    static float _fovNow = -1, _nextWhoosh, _nextBreath, _shakeK = -1;
    static bool _shaking;
    static ParticleSystem _streaks;
    static Material _drip;
    static float _streakDebt, _roll;
    public static float RollK = 0.3f;

    public static void Begin()
    {
        var at = LocalPlayer.MainCamTr.position;
        Core.Sound(ClothFlip, at, 1, 0.9f);
        Core.Sound(TarpLift, at, 0.8f, 1.15f);
        _nextWhoosh = Time.time + 0.6f;
        if (CameraShakeController.IsCameraShakeAllowed() && Config.Shake && Shaker is { } s)
        {
            s.TriggerShakeLoopingStart();
            _shaking = true;
            _shakeK = -1;
        }
    }

    static CameraShakeController Shaker => LocalPlayer.CamFollowHead ? LocalPlayer.CamFollowHead._cameraShakeController : null;

    public static void Late()
    {
        if (!Flight.Flying)
        {
            Fov(0);
            return;
        }
        var cam = LocalPlayer.MainCamTr;
        var spd = Flight.Speed;
        // The view leans into the turn (the mouse look sets the camera afresh every frame, so this never builds up).
        _roll = Mathf.Lerp(_roll, -Flight.Bank * RollK, Time.deltaTime * 6);
        if (Mathf.Abs(_roll) > 0.05f) cam.localRotation *= Quaternion.Euler(0, 0, _roll);
        _wind.Update(cam.position, spd, Flight.Flare, Flight.Tuck, true);
        Fov(Config.Fov ? Mathf.Clamp01((spd - 15) / 40f) * 14 : 0);
        if (_shaking && Shaker is { } s)
        {
            var turb = Mathf.PerlinNoise(Time.time * 1.3f, 7.1f);
            var k = Mathf.Clamp01((spd - 20) / 40f) * (0.6f + turb * 0.4f) + Flight.Flare * 0.25f;
            if (Mathf.Abs(k - _shakeK) > 0.03f)
            {
                _shakeK = k;
                s.ApplyBlendedCameraShakeFactor(k);
                s.ApplyFrequencyCameraShakeFactor(k);
            }
        }
        Streaks(cam, spd);
        Altimeter.Tick();
        if (Flight.Flare > 0.9f && Time.time > _nextBreath || Mathf.Abs(Flight.Bank) > 50 && Time.time > _nextBreath)
        {
            _nextBreath = Time.time + 6;
            Core.Sound(Breath, cam.position, 0.7f);
        }
    }

    static void Fov(float offset)
    {
        if (Mathf.Abs(offset - _fovNow) < 0.5f && !(offset == 0 && _fovNow > 0)) return;
        try
        {
            if (!_fov)
            {
                var cam = LocalPlayer.MainCam;
                _fov = cam ? cam.GetComponent<FovManager>() : null;
                if (!_fov) return;
            }
            if (!_fovKey) _fovKey = new GameObject("WingsuitFov") { hideFlags = HideFlags.HideAndDontSave };
            if (offset <= 0.01f) _fov.Unregister(_fovKey, 25, null);
            else _fov.RegisterOffset(_fovKey, offset, 25, null);
            _fovNow = offset;
        }
        catch (Exception e) { Core.Err(e); }
    }

    // Streaks of air rushing past the eyes above about 25 m/s.
    static void Streaks(Transform cam, float spd)
    {
        if (!Config.Streaks || spd < 22) return;
        var ps = StreakSystem();
        if (!ps) return;
        var dir = Flight.V / Mathf.Max(spd, 0.1f);
        _streakDebt += Time.deltaTime * Mathf.Lerp(20, 140, Mathf.Clamp01((spd - 22) / 35f));
        while (_streakDebt >= 1)
        {
            _streakDebt--;
            var ring = Random.insideUnitCircle.normalized * Random.Range(1.2f, 3.5f);
            var p = cam.position + dir * Random.Range(6f, 14f) + cam.right * ring.x + cam.up * ring.y * 0.8f;
            ps.Emit(p, -dir * spd * 0.35f, Random.Range(0.012f, 0.025f), Random.Range(0.25f, 0.4f), new Color32(255, 255, 255, 160));
        }
    }

    static ParticleSystem StreakSystem()
    {
        if (_streaks) return _streaks;
        if (!_drip)
            foreach (var m in Resources.FindObjectsOfTypeAll<Material>())
                if (m.name == "WaterFXRefractiveDrip")
                {
                    _drip = m;
                    break;
                }
        if (!_drip) return null;
        var go = new GameObject("WingsuitStreaks");
        Object.DontDestroyOnLoad(go);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifierMultiplier = 0;
        main.maxParticles = 600;
        var emission = ps.emission;
        emission.enabled = false;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = _drip;
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.12f;
        r.lengthScale = 1;
        ps.Play();
        return _streaks = ps;
    }

    // Ten times a second: is something passing close? A whoosh and a bump of the view.
    public static void Probe(Vector3 at, Vector3 v)
    {
        var spd = v.magnitude;
        if (spd < 18 || Time.time < _nextWhoosh) return;
        var dir = v / spd;
        var right = Vector3.Cross(Vector3.up, dir).normalized;
        foreach (var side in new[] { -1f, 1f })
        {
            var origin = at + Vector3.up * 0.8f;
            if (!Physics.SphereCast(origin, 1.2f, dir + right * side * 0.35f, out var hit, Mathf.Min(spd * 0.35f, 18), Obstacles, QueryTriggerInteraction.Ignore)) continue;
            // Something right in the path is not a near miss, it is what the crash is for.
            var off = Vector3.ProjectOnPlane(hit.point - origin, dir).magnitude;
            if (off < 0.9f) continue;
            _nextWhoosh = Time.time + 0.7f;
            var k = Mathf.Clamp01((spd - 18) / 35f);
            Core.Sound(Random.value < 0.5f ? Whoosh : FlyBy, hit.point, 0.5f + k * 0.5f, 0.8f + k * 0.5f);
            if (_shaking && Shaker is { } s) s.TriggerShakeSmall();
            return;
        }
    }

    public static void Scrape(float hit)
    {
        var at = LocalPlayer.Transform.position;
        Core.Sound(BodyFall, at, Mathf.Clamp01(hit / 9), 1.2f);
        if (_shaking && Shaker is { } s) s.TriggerShakeSmall();
    }

    public static void Impact(Vector3 at, float speed)
    {
        var huge = speed > Tune.HardSpeed;
        Core.Sound(GliderImpact, at);
        Core.Sound(huge ? BodyFallHuge : BodyFall, at);
        if (Shaker is { } s && CameraShakeController.IsCameraShakeAllowed()) { if (huge) s.TriggerShakeLarge(); else s.TriggerShakeMedium(); }
        try { ImpactEffectManager.SpawnSurfaceImpactObject(ImpactEffectManager.ParticleType.Dirt, at, Quaternion.LookRotation(Vector3.up), Vector3.zero, false); }
        catch (Exception e) { Core.Err(e); }
    }

    public static void Land(Vector3 at, float k)
    {
        Core.Sound(LandVox, at, 0.7f);
        Core.Sound(ClothFlip, at, 0.9f, 0.8f);
        Core.Sound(BodyFall, at, 0.25f + k * 0.3f, 1.3f);
    }

    public static void Splash(Vector3 at)
    {
        Core.Sound(WaterSoft, at, 1, 0.8f);
        try { ImpactEffectManager.SpawnSurfaceImpactObject(ImpactEffectManager.ParticleType.WaterImpact, at, Quaternion.LookRotation(Vector3.up), Vector3.zero, false); }
        catch (Exception e) { Core.Err(e); }
    }

    public static void Fold(Vector3 at) => Core.Sound(ClothFlip, at, 0.8f, 1.1f);

    public static void End(Outcome how)
    {
        _wind.Stop();
        if (_shaking && Shaker is { } s)
        {
            s.TriggerShakeLoopingEnd();
            s.ApplyBlendedCameraShakeFactor(0);
            s.ApplyFrequencyCameraShakeFactor(0);
        }
        _shaking = false;
        if (how == Outcome.Cut) Fold(LocalPlayer.Transform.position);
        Fov(0);
    }

    public static void Clear()
    {
        _wind.Stop();
        _shaking = false;
        _fov = null;
        _fovNow = -1;
        if (_streaks) Object.Destroy(_streaks.gameObject);
        _streaks = null;
    }
}
