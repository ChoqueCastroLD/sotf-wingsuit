using HarmonyLib;
using Sons.Animation;
using TheForest.Utils;

namespace Wingsuit;

// One player in the air with the suit open: the local player, or another one as their messages describe them.
public class Flyer
{
    public ulong Id;
    public bool Local;
    public Transform Player;
    public Vector3 Vel;
    public float Bank, Flare, Tuck, Dive, Open, Heard;
    public bool Ending;
    public Wind Wind;
    public WingMesh Wings;

    // The skeleton, found once.
    public Transform Hips, Spine, LArm, LFore, LHand, RArm, RFore, RHand, LUp, LLeg, LFoot, RUp, RLeg, RFoot;
    public IkTargetsController Ik;
    Transform _grips, _lg, _rg, _le, _re;
    float _nextIk;
    bool _ikOn;

    public float Speed => Vel.magnitude;

    public bool Bind()
    {
        if (Hips) return true;
        if (!Player) return false;
        Transform root = null;
        foreach (var t in Player.GetComponentsInChildren<Transform>(true))
            if (t.name == "Hips" && t.parent && t.parent.name == "Root") { root = t; break; }
        if (!root) return false;
        Hips = root;
        var all = new Dictionary<string, Transform>();
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (!all.ContainsKey(t.name)) all[t.name] = t;
        Transform B(string n) => all.TryGetValue(n, out var t) ? t : null;
        Spine = B("Spine2");
        (LArm, LFore, LHand) = (B("LeftArm"), B("LeftForeArm"), B("LeftHand"));
        (RArm, RFore, RHand) = (B("RightArm"), B("RightForeArm"), B("RightHand"));
        (LUp, LLeg, LFoot) = (B("LeftUpLeg"), B("LeftLeg"), B("LeftFoot"));
        (RUp, RLeg, RFoot) = (B("RightUpLeg"), B("RightLeg"), B("RightFoot"));
        if (!LArm || !LFore || !LHand || !RArm || !RFore || !RHand || !LUp || !LLeg || !RUp || !RLeg || !Spine) { Hips = null; return false; }
        try
        {
            IkTargetsController ik = null;
            if (!IkTargetsController.TryFindFor(Player.gameObject, ref ik) || !ik) ik = Player.GetComponentInChildren<IkTargetsController>(true);
            Ik = ik;
        }
        catch (Exception e) { Core.Err(e); }
        return true;
    }

    // Where the hands go: spread wide and a little forward; tucked back along the body; reaching out in a flare.
    public void Arms()
    {
        if (!Ik || !Player) return;
        if (!_grips)
        {
            _grips = new GameObject("WingsuitGrips").transform;
            _grips.SetParent(Player, false);
            _lg = new GameObject("L").transform;
            _rg = new GameObject("R").transform;
            _le = new GameObject("LE").transform;
            _re = new GameObject("RE").transform;
            foreach (var t in new[] { _lg, _rg, _le, _re }) t.SetParent(_grips, false);
        }
        var o = Mathf.SmoothStep(0, 1, Open);
        var spread = new Vector3(Pose.HandX, Pose.HandY, Pose.HandZ);
        var tucked = new Vector3(0.32f, 0.98f, -0.12f);
        var flare = new Vector3(Pose.HandX + 0.05f, Pose.HandY + 0.12f, Pose.HandZ + 0.2f);
        var folded = new Vector3(0.3f, 1.25f, 0.25f);
        var p = Vector3.Lerp(spread, tucked, Tuck);
        p = Vector3.Lerp(p, flare, Flare);
        p = Vector3.Lerp(folded, p, o);
        // The bank dips one hand and lifts the other; the air shivers them both.
        var lean = Mathf.Clamp(Bank / 60f, -1, 1) * 0.16f;
        var shiver = Mathf.Clamp01(Speed / 50f) * 0.012f;
        var t0 = Time.time * 23;
        _lg.localPosition = new Vector3(-p.x, p.y + lean + Mathf.Sin(t0) * shiver, p.z);
        _rg.localPosition = new Vector3(p.x, p.y - lean + Mathf.Sin(t0 + 1.7f) * shiver, p.z);
        _lg.localRotation = Quaternion.Euler(Pose.HandRot.x, -Pose.HandRot.y, -Pose.HandRot.z);
        _rg.localRotation = Quaternion.Euler(Pose.HandRot);
        _le.localPosition = new Vector3(-p.x * 0.7f, p.y + 0.35f, p.z - 0.45f);
        _re.localPosition = new Vector3(p.x * 0.7f, p.y + 0.35f, p.z - 0.45f);
        if (Time.time < _nextIk && _ikOn) return;
        _nextIk = Time.time + 0.5f;
        try
        {
            if (!Holds(Ik._leftHandIKOperation, _lg)) { Ik.BeginHandIK(0, 0.3f, Vector3.zero, Quaternion.identity, false, true, 1, _lg); Ik.SetLeftElbowTarget(_le); }
            if (!Holds(Ik._rightHandIKOperation, _rg)) { Ik.BeginHandIK(0, 0.3f, Vector3.zero, Quaternion.identity, true, true, 1, _rg); Ik.SetRightElbowTarget(_re); }
            _ikOn = true;
        }
        catch (Exception e) { Core.Err(e); }
    }

    // (Pointers, not ==: two wrappers of the same game object are not equal.)
    static bool Holds(IkTargetsController.IkOperation op, Transform grip)
    {
        if (op == null || !op._running) return false;
        var to = op._relativeTo;
        return to && to.Pointer == grip.Pointer;
    }

    public void Release()
    {
        if (_ikOn && Ik)
            try
            {
                Ik.StopHandIK(true, true);
                Ik.SetLeftElbowTarget(null);
                Ik.SetRightElbowTarget(null);
            }
            catch (Exception e) { Core.Err(e); }
        _ikOn = false;
        if (_grips) Object.Destroy(_grips.gameObject);
        _grips = null;
        Wind?.Stop();
        Wings?.Destroy();
        Wings = null;
    }

    // After the animation and the hands: the body lies along the flight (other players only: your own view hangs
    // from your head), the legs spread for the tail wing.
    public void Body()
    {
        if (!Hips) return;
        var o = Mathf.SmoothStep(0, 1, Open);
        if (o <= 0.001f) return;
        var legs = Mathf.Lerp(14, 4, Tuck) * o;
        if (LUp) LUp.rotation = Quaternion.AngleAxis(-legs, Hips.forward) * LUp.rotation;
        if (RUp) RUp.rotation = Quaternion.AngleAxis(legs, Hips.forward) * RUp.rotation;
        if (Local) return;
        var spd = Speed;
        var dir = spd > 1 ? Vel / spd : Vector3.down;
        var flat = Player.forward;
        // The body: along the flight, nose up by the angle of attack (more in a flare, less tucked).
        var aoa = Mathf.Lerp(Mathf.Lerp(22, 8, Tuck), 48, Flare);
        var side = Vector3.Cross(Vector3.up, dir);
        if (side.sqrMagnitude < 0.01f) side = Vector3.Cross(Vector3.up, flat);
        side.Normalize();
        var head = Quaternion.AngleAxis(-aoa, side) * dir;
        var tilt = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, head, o));
        var roll = Quaternion.AngleAxis(-Bank * 0.6f * o, head);
        var pivot = Hips.position + Vector3.up * 0.25f;
        var q = roll * tilt;
        Hips.position = pivot + q * (Hips.position - pivot);
        Hips.rotation = q * Hips.rotation;
    }
}

// Every flyer, local and remote, and keeping their hands, bodies and wings in shape.
public static class Flyers
{
    public static readonly Dictionary<ulong, Flyer> All = new();
    static Flyer _me;

    public static void Tick()
    {
        // The local player: their flight drives their flyer, which folds away after landing.
        if (Flight.Flying)
        {
            if (_me == null)
            {
                _me = new Flyer { Id = 0, Local = true, Player = LocalPlayer.Transform };
                _me.Bind();
            }
            _me.Ending = false;
            _me.Vel = Flight.V;
            _me.Bank = Flight.Bank;
            _me.Flare = Flight.Flare;
            _me.Tuck = Flight.Tuck;
            _me.Dive = Flight.Dive;
            _me.Open = Flight.Deploy;
        }
        else if (_me != null)
        {
            _me.Ending = true;
            _me.Flare = Mathf.MoveTowards(_me.Flare, 0, Time.deltaTime * 4);
            _me.Open = Mathf.MoveTowards(_me.Open, 0, Time.deltaTime / 0.4f);
            if (_me.Open <= 0) { _me.Release(); _me = null; }
        }
        if (_me != null) _me.Arms();

        foreach (var f in All.Values.ToList())
        {
            if (!f.Player || Time.time - f.Heard > 2 && !f.Ending)
            {
                f.Ending = true;
            }
            if (f.Ending)
            {
                f.Open = Mathf.MoveTowards(f.Open, 0, Time.deltaTime / 0.4f);
                f.Wind?.Stop();
                if (f.Open <= 0 || !f.Player) { f.Release(); All.Remove(f.Id); }
                continue;
            }
            f.Open = Mathf.MoveTowards(f.Open, 1, Time.deltaTime / Tune.DeployTime);
            f.Wind ??= new Wind();
            if (f.Player) f.Wind.Update(f.Player.position + Vector3.up, f.Speed, f.Flare, f.Tuck, false);
            f.Arms();
        }
    }

    public static Flyer Me => _me;

    public static IEnumerable<Flyer> Visible()
    {
        if (_me != null) yield return _me;
        foreach (var f in All.Values) yield return f;
    }

    // Another player opened their suit, moved, or landed.
    public static void Heard(ulong id, bool start, Vector3 vel, float bank, float flare, float tuck)
    {
        if (id == 0 || id == Core.Me) return;
        if (!All.TryGetValue(id, out var f))
        {
            var t = Core.PlayerById(id);
            if (!t) return;
            f = new Flyer { Id = id, Player = t };
            if (!f.Bind()) return;
            All[id] = f;
            Core.Log("another player opened their wings");
            Core.Sound("event:/SotF Events/player sounds/Crafting/StealthArmour/crafting_stealthArmour_clothFlip", t.position + Vector3.up, 1, 0.9f);
        }
        f.Ending = false;
        f.Heard = Time.time;
        (f.Vel, f.Bank, f.Flare, f.Tuck) = (vel, bank, flare, tuck);
    }

    public static void Ended(ulong id, Outcome how)
    {
        if (!All.TryGetValue(id, out var f)) return;
        f.Ending = true;
        f.Wind?.Stop();
        if (f.Player && how is Outcome.Crash or Outcome.Hard) Fx.Impact(f.Player.position, how == Outcome.Crash ? 40 : 20);
        else if (f.Player && how == Outcome.Water) Fx.Splash(f.Player.position);
        else if (f.Player) Fx.Fold(f.Player.position);
    }

    public static void Clear()
    {
        foreach (var f in All.Values) f.Release();
        All.Clear();
        _me?.Release();
        _me = null;
    }

    static void Shape(Flyer f)
    {
        f.Body();
        f.Wings ??= new WingMesh();
        f.Wings.Build(f);
    }

    [HarmonyPatch(typeof(IkTargetsController), nameof(IkTargetsController.LateUpdate))]
    static class AfterIk
    {
        static void Postfix(IkTargetsController __instance)
        {
            if (_me == null && All.Count == 0) return;
            try
            {
                var ptr = __instance.Pointer;
                if (_me != null && _me.Ik && _me.Ik.Pointer == ptr) { Shape(_me); return; }
                foreach (var f in All.Values)
                    if (f.Ik && f.Ik.Pointer == ptr) { Shape(f); return; }
            }
            catch (Exception e) { Core.Err(e); }
        }
    }
}

// The hand pose, tunable live (wingsuit_tune hand ...).
public static class Pose
{
    public static float HandX = 0.72f, HandY = 1.22f, HandZ = 0.3f;
    public static Vector3 HandRot = new(0, 0, 0);

    public static void Begin() { }
    public static void End() { }
}
