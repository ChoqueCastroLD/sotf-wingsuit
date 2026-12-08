using HarmonyLib;
using Sons.Gameplay;
using TheForest.Utils;

namespace Wingsuit;

// How the suit flies. Everything here is tunable from the console (wingsuit_tune).
public static class Tune
{
    // Lift and drag per (m/s)^2: a glide of about 2.5 to 1 at 30 m/s with the wings spread.
    public static float Lift = 0.0101f, Drag = 0.00405f, Cd0 = 0.4f, Induced = 0.6f;
    // Lift coefficients: neutral, nose down (W), nose up (S), tucked (Shift), flare (Space).
    public static float ClNeutral = 1f, ClDive = 0.3f, ClSlow = 1.4f, ClTuck = 0.2f, ClFlare = 1.8f;
    public static float Cd0Tuck = 0.22f, FlareDrag = 1.8f, FlareTime = 2f, ClRate = 2.5f;
    // Turning: bank from the keys, and toward where you look.
    public static float BankKeys = 55, BankLook = 1.1f, BankMax = 65, BankRate = 120;
    public static float MaxSpeed = 60, MaxLiftG = 2.5f;
    // 1 = real speeds. Lower it on slow PCs: the world must stream in ahead of you.
    public static float SpeedScale = 1;
    // When the suit may open: fallen this far, falling this fast, this much air below.
    public static float MinDrop = 3, MinFall = 5, MinClear = 6;
    // Landing: below these, a flare landing (no harm).
    public static float SoftSpeed = 15, FlareSoftSpeed = 23, SoftSink = 7, HardSpeed = 30, Runout = 7;
    public static float DeployTime = 0.35f;
    public static bool TestFlare;  // held by the test harness
}

public enum Outcome : byte { Land = 1, Hard = 2, Crash = 3, Water = 4, Cut = 5, Abort = 6 }

// The local player's flight: noticing a fall worth opening the suit for, the wings opening, the physics of the glide,
// and how it ends. Owned by the player who flies; others only see it (Flyers).
public static class Flight
{
    public static bool Flying { get; private set; }
    public static bool Offer { get; private set; }
    public static Vector3 V;
    public static float Cl = 1, Bank, Deploy, FlareFor, Speed, Clear = 99;
    public static float Tuck, Dive, Flare;
    public static float Grace;
    static float _peakY, _nextRay, _since;
    static Vector3 _pre;
    static bool _airborne, _locked, _have;
    static Vector3 _set;
    static PlayerKnightVAction _knight;

    static FirstPersonCharacter Fpc => LocalPlayer.FpCharacter;

    public static bool HasSuit => Suit.Owned;

    // Something else already moves the player: never fly then.
    static bool Busy()
    {
        if (LocalPlayer.IsGliding || LocalPlayer.IsInGolfCart || LocalPlayer.InWater || LocalPlayer.IsInCaves || LocalPlayer.IsInInventory) return true;
        if (LocalPlayer.Rigidbody.isKinematic || Fpc.MovementLocked || LocalPlayer.Vitals.GetHealth() <= 0) return true;
        if (!_locked && (Fpc.IsInMidAction || LocalPlayer.AnimControl.IsMidKnockdown())) return true;
        _knight ??= LocalPlayer.GameObject.GetComponentInChildren<PlayerKnightVAction>(true);
        if (_knight && _knight.IsActive()) return true;
        return false;
    }

    static readonly int ZipHash = Animator.StringToHash("zipLineAttach"), HangHash = Animator.StringToHash("hangingBool");

    // Ground clearance straight down (terrain, rocks, buildings, trees, water surface).
    static float Below(Vector3 p)
    {
        var mask = LayerMask.GetMask("Terrain", "Default", "Prop", "BasicCollider", "Water", "TreeTrunk", "TreeTrunkHarvested") | Fx.Obstacles;
        var d = Physics.Raycast(p + Vector3.up, Vector3.down, out var hit, 201, mask, QueryTriggerInteraction.Ignore) ? hit.distance - 1 : 200;
        var water = WaterLevel(p);
        if (water > -1000) d = Mathf.Min(d, p.y - water);
        return d;
    }

    static float WaterLevel(Vector3 p)
    {
        try
        {
            var depth = Sons.Physics.WaterUtilities.WorldPositionDepthInWater(p + Vector3.down * 200, false);
            return depth > 0 ? p.y - 200 + depth : -10000;
        }
        catch { return -10000; }
    }

    public static void Tick()
    {
        var fpc = Fpc;
        if (!fpc || !LocalPlayer.Rigidbody) return;
        var pos = LocalPlayer.Transform.position;
        if (Flying)
        {
            Steer();
            return;
        }
        Offer = false;
        if (fpc.Grounded || LocalPlayer.InWater)
        {
            _airborne = false;
            return;
        }
        if (!_airborne)
        {
            _airborne = true;
            _peakY = pos.y;
            _since = Time.time;
            Clear = 99;
            _nextRay = 0;
        }
        _peakY = Mathf.Max(_peakY, pos.y);
        if (!HasSuit) return;
        if (Time.time >= _nextRay)
        {
            _nextRay = Time.time + 0.1f;
            Clear = Below(pos);
        }
        var vy = LocalPlayer.Rigidbody.velocity.y;
        Offer = _peakY - pos.y >= Tune.MinDrop && vy < -Tune.MinFall && Clear >= Tune.MinClear && !Busy()
                && !(LocalPlayer.Animator && (LocalPlayer.Animator.GetBool(ZipHash) || LocalPlayer.Animator.GetBool(HangHash)));
        if (!Offer) return;
        if (Config.AutoDeploy && _peakY - pos.y >= 5 || Input.Jump.WasPressedThisFrame()) Begin(LocalPlayer.Rigidbody.velocity, false);
    }

    public static class Input
    {
        public static UnityEngine.InputSystem.InputAction Jump => Sons.Input.InputSystem.InputMapping.@default.Jump;
        public static float Axis(UnityEngine.InputSystem.InputAction a)
        {
            try { return Mathf.Clamp(a.ReadValue<float>(), -1, 1); }
            catch { return 0; }
        }
    }

    // Opens the wings. From the plane mod, the start velocity is the plane's and no fall is needed.
    public static void Begin(Vector3 velocity, bool forced)
    {
        if (Flying || !LocalPlayer.Rigidbody) return;
        if (forced && Busy()) return;
        Flying = true;
        Offer = false;
        V = velocity;
        Cl = 1.2f;
        Bank = 0;
        Deploy = 0;
        FlareFor = 0;
        Tuck = Dive = Flare = 0;
        _have = false;
        Clear = Below(LocalPlayer.Transform.position);
        LocalPlayer.Rigidbody.velocity = V;
        var fpc = Fpc;
        fpc.SetDisabledGravity(true);
        LocalPlayer.Rigidbody.useGravity = false;
        fpc.fallShakeBlock = true;
        fpc.SetCanJump(false);
        Hands(true);
        LocalPlayer.CamFollowHead.stopAllCameraShake();
        Pose.Begin();
        Fx.Begin();
        Net.Start();
        Api.Raise(true);
    }

    // Hands free for flying: what was held is put away and comes back on landing.
    static void Hands(bool lockThem)
    {
        var inv = LocalPlayer.Inventory;
        if (!inv || lockThem == _locked) return;
        _locked = lockThem;
        if (lockThem)
        {
            inv.StashHeldItems(true, true);
            inv.LockEquipmentSlot(Sons.Items.Core.EquipmentSlot.RightHand);
            inv.LockEquipmentSlot(Sons.Items.Core.EquipmentSlot.LeftHand);
            inv.BlockTogglingInventory = true;
        }
        else
        {
            inv.UnlockEquipmentSlot(Sons.Items.Core.EquipmentSlot.RightHand);
            inv.UnlockEquipmentSlot(Sons.Items.Core.EquipmentSlot.LeftHand);
            inv.BlockTogglingInventory = false;
            if (LocalPlayer.Vitals.GetHealth() > 0) inv.EquipPreviouslyHeldItems();
        }
    }

    // Per frame while flying: the keys that end the flight, the ground and water ahead.
    static void Steer()
    {
        if (Busy() && !LocalPlayer.InWater)
        {
            End(Outcome.Abort, 0);
            return;
        }
        var map = Sons.Input.InputSystem.InputMapping.@default;
        if (map.Crouch.WasPressedThisFrame())
        {
            End(Outcome.Cut, 0);
            return;
        }
        var pos = LocalPlayer.Transform.position;
        if (Time.time >= _nextRay)
        {
            _nextRay = Time.time + 0.1f;
            Clear = Below(pos);
            Fx.Probe(pos, V);
        }
        // Into the water: a splash, or a slap if it was too fast.
        var water = LocalPlayer.InWater || Sons.Physics.WaterUtilities.WorldPositionDepthInWater(pos + Vector3.up * 0.3f, false) > 0;
        if (water)
        {
            var spd = V.magnitude;
            Fx.Splash(pos);
            End(Outcome.Water, spd > 30 ? Damage(spd) * 0.5f : 0);
            return;
        }
        Net.Pose();
    }

    static float Damage(float speed) =>
        speed < Tune.SoftSpeed ? 0 :
        speed < Tune.HardSpeed ? (speed - Tune.SoftSpeed) * 2f :
        (Tune.HardSpeed - Tune.SoftSpeed) * 2f + Mathf.Pow(speed - Tune.HardSpeed, 2) * 0.18f;

    [HarmonyPatch(typeof(FirstPersonCharacter), nameof(FirstPersonCharacter.FixedUpdate))]
    static class Physics_
    {
        static void Prefix(FirstPersonCharacter __instance)
        {
            if (Flying && __instance.Pointer == LocalPlayer.FpCharacter?.Pointer) _pre = __instance._rigidbody.velocity;
        }

        static void Postfix(FirstPersonCharacter __instance)
        {
            if (!Flying || __instance.Pointer != LocalPlayer.FpCharacter?.Pointer) return;
            try { Step(__instance._rigidbody, Time.fixedDeltaTime); }
            catch (Exception e) { Core.Err(e); End(Outcome.Abort, 0); }
        }
    }

    // The game's own fall damage is off while the suit flies, and just after: the landing is judged here.
    [HarmonyPatch(typeof(FirstPersonCharacter), nameof(FirstPersonCharacter.DoFallDamage))]
    static class NoFallDamage
    {
        static bool Prefix(FirstPersonCharacter __instance) => !(__instance.Pointer == LocalPlayer.FpCharacter?.Pointer && (Flying || Time.time < Grace));
    }

    static void Step(Rigidbody rb, float dt)
    {
        // What the world did to us since the last step: a bump, a tree, the ground.
        var lost = _have ? _set - _pre : Vector3.zero;
        if (lost.sqrMagnitude > 2.25f)
        {
            var ground = Clear < 2.5f || Clear < 6 && (Vector3.Dot(lost.normalized, Vector3.down) > 0.6f || Fpc.Grounded);
            var hit = lost.magnitude;
            if (ground)
            {
                Touchdown(V);
                return;
            }
            if (hit > 9)
            {
                Fx.Impact(LocalPlayer.Transform.position, hit);
                End(Outcome.Crash, Damage(hit + 8));
                return;
            }
            // A glancing knock: go on with the speed the world left us.
            Fx.Scrape(hit);
            V = _pre;
        }
        else if (Fpc.Grounded && Deploy >= 1 && Clear < 4 || V.sqrMagnitude < 9 && Deploy >= 1)
        {
            Touchdown(V);
            return;
        }

        var s = Mathf.Clamp(Tune.SpeedScale, 0.4f, 1.5f);
        var g = 9.81f * s * s;
        var map = Sons.Input.InputSystem.InputMapping.@default;
        var fwdIn = Input.Axis(map.Vertical);
        var sideIn = Input.Axis(map.Horizontal);
        var tuck = map.Run.IsPressed();
        var flare = map.Jump.IsPressed() || Tune.TestFlare;

        Deploy = Mathf.MoveTowards(Deploy, 1, dt / Tune.DeployTime);
        FlareFor = flare ? FlareFor + dt : Mathf.Max(0, FlareFor - dt * 2);

        // How hard the wings bite, from the keys.
        float cl, cd0 = Tune.Cd0;
        if (flare)
        {
            // A flare holds for a moment, then the wing stalls and you sink.
            cl = FlareFor < Tune.FlareTime ? Tune.ClFlare : Mathf.Lerp(Tune.ClFlare, 1f, (FlareFor - Tune.FlareTime) / 1f);
            cd0 += Tune.FlareDrag;
        }
        else if (tuck)
        {
            cl = Tune.ClTuck;
            cd0 = Tune.Cd0Tuck;
        }
        else cl = fwdIn >= 0 ? Mathf.Lerp(Tune.ClNeutral, Tune.ClDive, fwdIn) : Mathf.Lerp(Tune.ClNeutral, Tune.ClSlow, -fwdIn);
        Cl = Mathf.MoveTowards(Cl, cl, dt * Tune.ClRate * (flare ? 2 : 1));
        Tuck = Mathf.MoveTowards(Tuck, tuck ? 1 : 0, dt * 4);
        Flare = Mathf.MoveTowards(Flare, flare ? 1 : 0, dt * 5);
        Dive = Mathf.MoveTowards(Dive, Mathf.Max(0, fwdIn), dt * 3);

        var spd = V.magnitude;
        var dir = spd > 0.1f ? V / spd : Vector3.down;
        var look = LocalPlayer.Transform.forward;
        look.y = 0;
        if (look.sqrMagnitude < 0.01f) look = Vector3.forward;
        look.Normalize();

        // Turning: lean toward where you look; the keys lean harder.
        var flat = new Vector3(dir.x, 0, dir.z);
        var err = flat.sqrMagnitude > 0.01f ? Vector3.SignedAngle(flat, look, Vector3.up) : 0;
        var bank = Mathf.Clamp(err * Tune.BankLook, -45, 45) + sideIn * Tune.BankKeys;
        bank = Mathf.Clamp(bank, -Tune.BankMax, Tune.BankMax) * (1 - Tuck * 0.5f);
        Bank = Mathf.MoveTowards(Bank, bank, dt * Tune.BankRate);

        // Lift: square to the airflow, leaning the way you bank. Falling straight down it pulls you toward where you look.
        var up = Vector3.ProjectOnPlane(Vector3.up + look * 0.35f, dir);
        if (up.sqrMagnitude < 1e-4f) up = look;
        up.Normalize();
        var right = Vector3.Cross(up, dir).normalized;
        var b = Bank * Mathf.Deg2Rad;
        var liftDir = up * Mathf.Cos(b) + right * Mathf.Sin(b);
        var open = Mathf.SmoothStep(0, 1, Deploy);
        var lift = Mathf.Min(Tune.Lift * Cl * spd * spd * open, Tune.MaxLiftG * g);
        var drag = Tune.Drag * (cd0 + Tune.Induced * Cl * Cl) * spd * spd * Mathf.Lerp(0.35f, 1, open);
        var acc = Vector3.down * g + liftDir * lift - dir * drag;
        V += acc * dt;
        var max = Tune.MaxSpeed * s;
        if (V.sqrMagnitude > max * max) V = V.normalized * max;
        Speed = V.magnitude;
        rb.velocity = _set = V;
        _have = true;
    }

    // Down on the ground: slow, or flared in low and shallow, you run it off; faster hurts, less if you skim in.
    static void Touchdown(Vector3 v)
    {
        var spd = v.magnitude;
        var sink = -v.y;
        var pos = LocalPlayer.Transform.position;
        var shallow = sink < Tune.SoftSink;
        if (shallow && (spd < Tune.SoftSpeed || Flare > 0.5f && spd < Tune.FlareSoftSpeed))
        {
            End(Outcome.Land, 0);
            var flat = new Vector3(v.x, 0, v.z);
            LocalPlayer.Rigidbody.velocity = Vector3.ClampMagnitude(flat * 0.45f, Tune.Runout);
            Fx.Land(pos, spd / Tune.FlareSoftSpeed);
            return;
        }
        var hard = spd < Tune.HardSpeed;
        Fx.Impact(pos, spd);
        End(hard ? Outcome.Hard : Outcome.Crash, Damage(spd) * (shallow ? 0.6f : 1));
    }

    // Ends the flight, whatever the reason. Damage is the owner's own.
    public static void End(Outcome how, float damage)
    {
        if (!Flying) return;
        Flying = false;
        Offer = false;
        _airborne = false;
        var fpc = Fpc;
        if (fpc)
        {
            fpc.SetDisabledGravity(false);
            fpc.fallShakeBlock = false;
            fpc.SetCanJump(true);
        }
        if (LocalPlayer.Rigidbody) LocalPlayer.Rigidbody.useGravity = true;
        if (how != Outcome.Cut) Grace = Time.time + 1.5f;
        Hands(false);
        Pose.End();
        Fx.End(how);
        Net.End(how);
        Api.Raise(false);
        if (how == Outcome.Crash || how == Outcome.Hard)
        {
            if (LocalPlayer.Rigidbody) LocalPlayer.Rigidbody.velocity = V * 0.15f;
            try
            {
                if (damage > 0) LocalPlayer.Stats.Hit(damage, true, global::ImpactType.Unknown, 1, false, LocalPlayer.Transform.position + V.normalized, false, false);
                if (LocalPlayer.Vitals.GetHealth() > 0) LocalPlayer.AnimControl.StartKnockdown(PlayerAnimatorControl.KnockdownType.Crash);
            }
            catch (Exception e) { Core.Err(e); }
        }
        else if (how == Outcome.Water && damage > 0)
            try { LocalPlayer.Stats.Hit(damage, true, global::ImpactType.Unknown, 1, false, LocalPlayer.Transform.position, false, false); }
            catch (Exception e) { Core.Err(e); }
        Core.Log($"flight ended: {how} speed={V.magnitude:F1} damage={damage:F0}");
    }

    // Leaving the world mid-flight: put everything back, no harm.
    public static void Abort()
    {
        if (Flying) End(Outcome.Abort, 0);
        Offer = false;
        _airborne = false;
    }
}
