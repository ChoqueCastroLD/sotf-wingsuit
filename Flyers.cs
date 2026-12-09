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
    public Transform Hips, Head, Neck, Spine, LArm, LFore, LHand, RArm, RFore, RHand, LUp, LLeg, LFoot, RUp, RLeg, RFoot;
    public IkTargetsController Ik;
    float _bankSm, _sweepSm, _droopSm;
    bool _pHave, _posed;
    public int Shaped = -1;
    Quaternion _origRot, _wroteRot;
    Vector3 _origPos;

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
        Head = B("Head") ?? B("Neck");
        Neck = Head && Head.name == "Head" ? B("Neck") : null;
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

    // How the arms are held, eased so they glide between poses instead of snapping: swept forward and spread in a
    // glide, back along the body tucked, reaching forward in a flare, down at the sides as the suit folds.
    public void Arms()
    {
        var dt = Time.deltaTime;
        // (Your own arms reach further forward and lower, so in first person your hands ride the bottom corners of the view.)
        var baseSweep = Local ? Pose.FpSweep : Pose.Sweep;
        var baseDroop = Local ? Pose.FpDroop : Pose.Droop;
        var sweep = Mathf.Lerp(baseSweep, Pose.TuckSweep, Tuck);
        sweep = Mathf.Lerp(sweep, Pose.FlareSweep, Flare);
        var droop = Mathf.Lerp(baseDroop, baseDroop + 0.15f, Flare);
        var k = 1 - Mathf.Exp(-dt * Pose.Ease);
        if (!_pHave) { _sweepSm = sweep; _droopSm = droop; _bankSm = Bank; _pHave = true; }
        _sweepSm = Mathf.Lerp(_sweepSm, sweep, k);
        _droopSm = Mathf.Lerp(_droopSm, droop, k);
        _bankSm = Mathf.Lerp(_bankSm, Bank, 1 - Mathf.Exp(-dt * 3));
    }

    public void Release()
    {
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
        // (A body the animation did not move this frame still lies as we left it: start again from its own pose.)
        if (_posed && Hips.localRotation == _wroteRot) { Hips.localRotation = _origRot; Hips.localPosition = _origPos; }
        _posed = false;
        if (o <= 0.001f) return;
        _origRot = Hips.localRotation;
        _origPos = Hips.localPosition;
        // Your own body pivots round your head, so the view (which hangs from the head) stays put while the body lies
        // out behind it; other players' pivot round the chest.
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
        var roll = Quaternion.AngleAxis(-_bankSm * 0.6f * o, head);
        var pivot = Local && Head ? Head.position : Hips.position + Vector3.up * 0.25f;
        var q = roll * tilt;
        Hips.position = pivot + q * (Hips.position - pivot);
        Hips.rotation = q * Hips.rotation;
        _wroteRot = Hips.localRotation;
        _posed = true;
        // The hand IK solves after this, toward targets set out for a standing body: they lie down with it.
        Limbs(o);
        LiftHead(o);
    }

    // The limbs, set bone by bone after the animation: arms out for the wings, legs straight and apart for the tail.
    void Limbs(float o)
    {
        var top = Head ? Head.position : Spine.position;
        var up = (top - Hips.position).normalized;
        var right = RArm.position - LArm.position;
        right -= Vector3.Dot(right, up) * up;
        if (right.sqrMagnitude < 1e-4f) return;
        right.Normalize();
        var belly = Vector3.Cross(right, up);
        // Folded, the arms hang at the sides; open, they sweep out to the angle of the pose.
        var sw = Mathf.Lerp(-80, _sweepSm, o) * Mathf.Deg2Rad;
        var lean = Mathf.Clamp(_bankSm / 60f, -1, 1) * Pose.Lean;
        var shiver = Mathf.Clamp01((Speed - 25) / 30f) * Pose.Shiver * Mathf.Sin(Time.time * 11);
        for (var s = -1; s <= 1; s += 2)
        {
            var side = right * s;
            var dir = side * Mathf.Cos(sw) + up * Mathf.Sin(sw) + belly * ((_droopSm + lean * s + shiver) * o);
            dir.Normalize();
            var (arm, fore, hand) = s < 0 ? (LArm, LFore, LHand) : (RArm, RFore, RHand);
            Aim(arm, fore, dir);
            // The forearm carries straight on, the hand a touch below it, palm to the air.
            Aim(fore, hand, (dir + belly * 0.06f).normalized);
            // The legs: straight back from the hips, apart for the tail wing, knees barely bent.
            var spread = Mathf.Lerp(Pose.Legs, Pose.Legs * 0.35f, Tuck) * Mathf.Deg2Rad;
            var leg = (-up * Mathf.Cos(spread) + side * Mathf.Sin(spread)).normalized;
            var (thigh, shin, foot) = s < 0 ? (LUp, LLeg, LFoot) : (RUp, RLeg, RFoot);
            var w = o * Pose.LegHold;
            Aim(thigh, shin, Vector3.Slerp((shin.position - thigh.position).normalized, leg, w));
            if (foot) Aim(shin, foot, Vector3.Slerp((foot.position - shin.position).normalized, (leg - belly * 0.12f).normalized, w));
        }
    }

    // Lying face down, the head comes up to look ahead the way a skydiver's does: along your view (the camera hangs
    // in front of the face, so this is also what keeps your view out in front of you), or along the flight for others.
    void LiftHead(float o)
    {
        if (!Head || Head.name != "Head") return;
        var cam = Local ? LocalPlayer.MainCamTr : null;
        var look = cam ? cam.forward : Speed > 1 ? Vel / Speed : Vector3.zero;
        if (look == Vector3.zero) return;
        var w = o * Pose.HeadLift;
        if (Neck) Neck.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Head.forward, look), w * 0.45f) * Neck.rotation;
        Head.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Head.forward, look), w) * Head.rotation;
    }

    // Turn a bone so the next one along lies in the given direction (the least turn: the arm keeps its twist).
    static void Aim(Transform bone, Transform next, Vector3 dir)
    {
        if (!bone || !next) return;
        var cur = next.position - bone.position;
        if (cur.sqrMagnitude < 1e-6f) return;
        bone.rotation = Quaternion.FromToRotation(cur, dir) * bone.rotation;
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

    public static void Late()
    {
        if (_me == null && All.Count == 0) return;
        foreach (var f in Visible())
            try { if (f.Hips) Shape(f); }
            catch (Exception e) { Core.Err(e); }
    }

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

    // Once a frame, after the animation: from the hand IK's late update when it runs, else from ours (the IK
    // switches itself off while no hand is held).
    static void Shape(Flyer f)
    {
        if (f.Shaped == Time.frameCount) return;
        f.Shaped = Time.frameCount;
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

// The flying pose, tunable live (wingsuit_tune Sweep 30 ...): angles in degrees, sweep forward of straight out.
public static class Pose
{
    public static float Sweep = 35, FpSweep = 65, TuckSweep = -55, FlareSweep = 48, Droop = 0.15f, FpDroop = 0.5f, Lean = 0.22f, Shiver = 0.015f, Ease = 6;
    public static float Legs = 13, LegHold = 0.9f, HeadLift = 1;

    public static void Begin() { }
    public static void End() { }
}
