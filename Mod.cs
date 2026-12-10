using System.Globalization;
using System.Reflection;
using RedLoader;
using SonsSdk;
using SonsSdk.Attributes;
using SUI;
using TheForest.Utils;

namespace Wingsuit;

public class WingsuitMod : SonsMod, IOnBeforeLoadSaveReceiver
{
    public void OnBeforeLoadSave()
    {
        Setup();
        Suit.Register();
    }

    protected override void OnInitializeMod() => Config.Init();

    bool _setup;

    protected override void OnSdkInitialized()
    {
        SettingsRegistry.CreateSettings(this, null, typeof(Config));
        Setup();
    }

    // (A dedicated server never calls OnSdkInitialized: it sets up here. It flies no one and only passes the players'
    // flights on.)
    protected override void OnGameStart()
    {
        Setup();
        Core.Started = true;
    }

    void Setup()
    {
        if (_setup) return;
        _setup = true;
        Core.Boot();
        Suit.Register();
    }

    [DebugCommand("wingsuit_give")]
    static void Give(string a) { if (!Core.Ds) Suit.Give(); }

    // Up into the air above where you stand (default 150 m above the ground).
    [DebugCommand("wingsuit_drop")]
    static void Drop(string a)
    {
        if (Core.Ds || !LocalPlayer.Transform) return;
        var h = float.TryParse(a, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 150;
        var p = LocalPlayer.Transform.position;
        p.y = Mathf.Max(Core.Ground(p), 0) + h;
        LocalPlayer.Transform.position = p;
        if (LocalPlayer.Rigidbody) LocalPlayer.Rigidbody.velocity = LocalPlayer.Transform.forward * 8;
    }

    // wingsuit_tune: list every number; wingsuit_tune <name> <value> to change one live.
    [DebugCommand("wingsuit_tune")]
    static void TuneCmd(string a)
    {
        var parts = (a ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        var fields = new[] { typeof(Tune), typeof(Pose), typeof(Suit), typeof(Wings), typeof(Fx), typeof(Trails), typeof(Altimeter) }
            .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Static)).Where(f => !f.IsLiteral && !f.IsInitOnly).ToList();
        if (parts.Length < 2)
        {
            foreach (var f in fields) Core.Log($"{f.DeclaringType.Name}.{f.Name} = {f.GetValue(null)}");
            return;
        }
        var field = fields.FirstOrDefault(f => string.Equals(f.Name, parts[0], StringComparison.OrdinalIgnoreCase));
        if (field == null) { Core.Log("no such number: " + parts[0]); return; }
        float F(int i) => float.Parse(parts[i], CultureInfo.InvariantCulture);
        if (field.FieldType == typeof(float)) field.SetValue(null, F(1));
        else if (field.FieldType == typeof(Vector3) && parts.Length >= 4) field.SetValue(null, new Vector3(F(1), F(2), F(3)));
        else if (field.FieldType == typeof(Color) && parts.Length >= 4) { field.SetValue(null, new Color(F(1), F(2), F(3))); Wings.Redraw(); }
        if (field.DeclaringType == typeof(Wings)) Wings.Redraw();
        Core.Log($"{field.Name} = {field.GetValue(null)}");
    }
}

public static class Config
{
    public static ConfigCategory Category;
    public static ConfigEntry<bool> AutoOpen, CameraShake, SpeedFov, AirStreaks, ShowLegend, WingTrails, Beeps;

    public static bool AutoDeploy => AutoOpen?.Value ?? false;
    public static bool Shake => CameraShake?.Value ?? true;
    public static bool Fov => SpeedFov?.Value ?? true;
    public static bool Streaks => AirStreaks?.Value ?? true;
    public static bool Legend => ShowLegend?.Value ?? true;
    public static bool Trails => WingTrails?.Value ?? true;
    public static bool Altimeter => Beeps?.Value ?? true;

    public static void Init()
    {
        Category = ConfigSystem.CreateFileCategory("Wingsuit", "Wingsuit", "Wingsuit.cfg");
        AutoOpen = Category.CreateEntry("auto_open", false, "Open by itself", "Open the wings without pressing Jump after a long enough fall.");
        CameraShake = Category.CreateEntry("camera_shake", true, "Wind shake", "The view shakes with speed (also needs the game's camera shake on).");
        SpeedFov = Category.CreateEntry("speed_fov", true, "Speed widens the view", "The field of view widens a little at high speed.");
        AirStreaks = Category.CreateEntry("air_streaks", true, "Air streaks", "Streaks of air rush past at high speed.");
        ShowLegend = Category.CreateEntry("legend", true, "Controls legend", "Show the key that opens the wings while falling.");
        WingTrails = Category.CreateEntry("wing_trails", true, "Wingtip trails", "Thin trails of vapour stream from the wingtips at high speed and in hard pull-ups.");
        Beeps = Category.CreateEntry("altimeter", true, "Audible altimeter", "A wrist altimeter beeps faster and faster as the ground comes up.");
    }
}
