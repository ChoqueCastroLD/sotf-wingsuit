using HarmonyLib;
using Sons.Gameplay;
using TheForest.Utils;

namespace Wingsuit;

// How the suit flies. Everything here is tunable from the console (wingsuit_tune).
public static class Tune
{
    // The flight follows the eyes, like a game's elytra: look down to dive and gather speed, look up to climb on that
    // speed until it runs out, look aside to turn. Worked out in steps of 1/20 s, in metres scaled by Scale.
    public static float Scale = 0.85f, Gravity = 0.08f, Rise = 0.75f, Trade = 0.1f, Climb = 0.04f, ClimbGain = 2.4f, Follow = 0.1f;
    // A suit falls with grace, it does not climb: a pull-up can take you at most this far above where the wings opened
    // (softening over the last Soft metres).
    public static float Ceiling = 10, Soft = 6;
    public static float DampSide = 0.99f, DampUp = 0.98f;
    // The keys only nudge: A/D turn the heading this many degrees, W/S tip the nose this many.
    public static float KeyYaw = 30, KeyPitch = 18;
    // Shift: a push along the look (m/s^2) up to Boost speed; Ctrl: air brake (share of speed lost per second).
    public static float Push = 9, Boost = 52, Brake = 0.9f;
    public static float MaxSpeed = 62, BankK = 0.55f, BankMax = 60;
    // 1 = real speeds. Lower it on slow PCs: the world must stream in ahead of you.
    public static float SpeedScale = 1;
    // When the suit may open: fallen this far, falling this fast, this much air below.
    public static float MinDrop = 3, MinFall = 5, MinClear = 6;
    // Landing: below these, a soft landing (no harm); braking (Ctrl) allows a little faster.
    public static float SoftSpeed = 18, FlareSoftSpeed = 26, SoftSink = 8, HardSpeed = 32, Runout = 7;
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
    static bool _airborne, _locked, _have, _reopen;
    static Vector3 _lastFlat;
    static float _startY;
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
            _reopen = false;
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
        Offer = (_reopen || _peakY - pos.y >= Tune.MinDrop && vy < -Tune.MinFall) && Clear >= Tune.MinClear && !Busy()
                && !(LocalPlayer.Animator && (LocalPlayer.Animator.GetBool(ZipHash) || LocalPlayer.Animator.GetBool(HangHash)));
        if (!Offer) return;
        if (Config.AutoDeploy && !_reopen && _peakY - pos.y >= 5 || Input.Jump.WasPressedThisFrame()) Begin(LocalPlayer.Rigidbody.velocity, false);
    }

    public static class Input
    {
        public static UnityEngine.InputSystem.InputAction Jump => Sons.Input.InputSystem.InputMapping.@default.Jump;
        public static float Axis(UnityEngine.InputSystem.InputAction a)
        {
            try { return Mathf.Clamp(a.ReadValue<float>(), -1, 1); }
            catch { return 0; }
        }

        // The air brake: Ctrl (or whatever crouch is bound to).
        public static bool Brake()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed)) return true;
            try { return Sons.Input.InputSystem.InputMapping.@default.Crouch.IsPressed(); }
            catch { return false; }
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
        _startY = LocalPlayer.Transform.position.y;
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
        Altimeter.Begin();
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
        // Jump folds the wings: a plain fall, and Jump again opens them.
        if (map.Jump.WasPressedThisFrame() && Deploy >= 1)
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
        else if (Deploy >= 1 && (Fpc.Grounded && Clear < 4 || V.sqrMagnitude < 9 && Clear < 2.5f))
        {
            Touchdown(V);
            return;
        }

        var s = Mathf.Clamp(Tune.SpeedScale, 0.4f, 1.5f);
        var map = Sons.Input.InputSystem.InputMapping.@default;
        var fwdIn = Input.Axis(map.Vertical);
        var sideIn = Input.Axis(map.Horizontal);
        var boost = map.Run.IsPressed();
        var brake = Input.Brake() || Tune.TestFlare;
        Deploy = Mathf.MoveTowards(Deploy, 1, dt / Tune.DeployTime);
        var open = Mathf.SmoothStep(0, 1, Deploy);

        // Where the eyes point, nudged by the keys.
        var cam = LocalPlayer.MainCamTr ? LocalPlayer.MainCamTr : LocalPlayer.Transform;
        var look = cam.forward;
        var yaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg + sideIn * Tune.KeyYaw;
        var pitch = Mathf.Asin(Mathf.Clamp(-look.y, -1, 1)) * Mathf.Rad2Deg + fwdIn * Tune.KeyPitch;
        pitch = Mathf.Clamp(pitch, -89, 89);
        look = Quaternion.Euler(pitch, yaw, 0) * Vector3.forward;

        // The elytra's own rules, per 1/20 s step, in "blocks" of Scale metres.
        var k = dt * 20;
        var unit = Tune.Scale * s;
        var v = V / (20 * unit);
        var p = pitch * Mathf.Deg2Rad;
        var hl = Mathf.Sqrt(look.x * look.x + look.z * look.z);
        var hs = Mathf.Sqrt(v.x * v.x + v.z * v.z);
        var c = Mathf.Cos(p);
        c = c * c * open;
        v.y += Tune.Gravity * (-1 + c * Tune.Rise) * k;
        if (hl > 1e-3f)
        {
            var lx = look.x / hl;
            var lz = look.z / hl;
            // Falling turns into forward speed...
            if (v.y < 0)
            {
                var q = v.y * -Tune.Trade * c * k;
                v.x += lx * q;
                v.z += lz * q;
                v.y += q;
            }
            // ...and looking up turns forward speed into height.
            if (p < 0)
            {
                var q = hs * -Mathf.Sin(p) * Tune.Climb * open * k;
                v.x -= lx * q;
                v.z -= lz * q;
                v.y += q * Tune.ClimbGain;
            }
            // The heading swings round to the eyes.
            var f = 1 - Mathf.Pow(1 - Tune.Follow * open, k);
            v.x += (lx * hs - v.x) * f;
            v.z += (lz * hs - v.z) * f;
        }
        v.x *= Mathf.Pow(Tune.DampSide, k);
        v.z *= Mathf.Pow(Tune.DampSide, k);
        v.y *= Mathf.Pow(Tune.DampUp, k);
        V = v * (20 * unit);

        // Shift: a push along the look; Ctrl: the wings spread wide as a brake.
        // (The push is a tuck: it speeds a dive or a glide, never a climb.)
        var push = Mathf.Clamp01(1 - Mathf.Max(0, look.y) * 5);
        if (boost && push > 0 && V.magnitude < Tune.Boost * s)
        {
            var along = new Vector3(look.x, Mathf.Min(look.y, 0), look.z).normalized;
            V += along * (Tune.Push * s * dt * open * push);
        }
        // Near the ceiling a climb runs out: the speed spent going up is simply lost.
        var top = _startY + Tune.Ceiling;
        var y = LocalPlayer.Transform.position.y;
        if (V.y > 0 && y > top - Tune.Soft)
        {
            var over = Mathf.Clamp01((y - (top - Tune.Soft)) / Tune.Soft);
            V.y *= Mathf.Exp(-dt * (2 + 18 * over * over));
            if (y > top) V.y = Mathf.Min(V.y, 0);
        }
        if (brake) V *= Mathf.Exp(-Tune.Brake * dt);
        Tuck = Mathf.MoveTowards(Tuck, boost ? 1 : 0, dt * 4);
        Flare = Mathf.MoveTowards(Flare, brake ? 1 : 0, dt * 5);
        Dive = Mathf.MoveTowards(Dive, Mathf.Clamp01(pitch / 60f), dt * 3);
        FlareFor = brake ? FlareFor + dt : 0;
        Cl = c;

        // The lean: from how fast the heading turns.
        var flat = new Vector3(V.x, 0, V.z);
        var turn = 0f;
        if (flat.sqrMagnitude > 1 && _lastFlat.sqrMagnitude > 1) turn = Vector3.SignedAngle(_lastFlat, flat, Vector3.up) / Mathf.Max(dt, 1e-3f);
        _lastFlat = flat;
        Bank = Mathf.Lerp(Bank, Mathf.Clamp(turn * Tune.BankK, -Tune.BankMax, Tune.BankMax), 1 - Mathf.Exp(-dt * 2.5f));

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
        _airborne = how == Outcome.Cut;
        _reopen = how == Outcome.Cut;
        _lastFlat = Vector3.zero;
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
