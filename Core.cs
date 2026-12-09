using Bolt;
using FMODUnity;
using RedLoader;
using SonsSdk;
using SonsSdk.Networking;
using TheForest.Utils;

namespace Wingsuit;

public static class Core
{
    public static bool InGame;
    public static bool Online => BoltNetwork.isRunning;
    public static bool Client => BoltNetwork.isClient;
    public static bool Host => !Client;
    static HarmonyLib.Harmony _h;
    static LemonAction _upd, _late;
    static LemonAction<ESonsScene> _scene;
    static readonly HashSet<string> Seen = new();

    public static void Boot()
    {
        if (AppDomain.CurrentDomain.GetData("wingsuit.stop") is Action old) try { old(); } catch (Exception e) { RLog.Error(e); }
        _h = new HarmonyLib.Harmony("wingsuit");
        _h.PatchAll(typeof(Core).Assembly);
        Packets.Register(Net.Event);
        _upd = () => Safe(Tick);
        _late = () => Safe(Late);
        _scene = s => { if (s != ESonsScene.Game) Leave(); };
        GlobalEvents.OnUpdate.Subscribe(_upd);
        GlobalEvents.OnLateUpdate.Subscribe(_late);
        SdkEvents.OnSonsSceneInitialized.Subscribe(_scene);
        AppDomain.CurrentDomain.SetData("wingsuit.stop", (Action)Stop);
        Api.Publish();
    }

    static void Stop()
    {
        Leave();
        GlobalEvents.OnUpdate.Unsubscribe(_upd);
        GlobalEvents.OnLateUpdate.Unsubscribe(_late);
        SdkEvents.OnSonsSceneInitialized.Unsubscribe(_scene);
        Packets.Unregister(Net.Event);
        _h?.UnpatchSelf();
    }

    public static void Log(object o) => RLog.Msg("[Wingsuit] " + o);

    public static void Err(Exception e)
    {
        if (Seen.Add(e.Message)) RLog.Error("[Wingsuit] " + e);
    }

    public static void Safe(Action a)
    {
        try { a(); }
        catch (Exception e) { Err(e); }
    }

    static void Tick()
    {
        if (!InGame)
        {
            if (LocalPlayer.IsInWorld && LocalPlayer.Transform) Enter();
            return;
        }
        if (!LocalPlayer.Transform) return;
        Flight.Tick();
        Flyers.Tick();
        Legend.Tick();
    }

    static void Late()
    {
        if (!InGame || !LocalPlayer.Transform) return;
        Fx.Late();
        Wings.Late();
        Flyers.Late();
        Trails.Late();
    }

    static void Enter()
    {
        InGame = true;
        Suit.Init();
        if (Online) Net.Hello();
    }

    static void Leave()
    {
        if (!InGame) return;
        InGame = false;
        Flight.Abort();
        Flyers.Clear();
        Wings.Clear();
        Fx.Clear();
        Trails.Clear();
        Legend.Clear();
    }

    public static float Ground(Vector3 p)
    {
        var t = Terrain.activeTerrain;
        return t ? t.SampleHeight(p) + t.transform.position.y : p.y - 1000;
    }

    public static bool Studio(out FMOD_StudioSystem fm) => FMOD_StudioSystem.TryGetInstance(out fm, false) && fm;

    public static void Sound(string path, Vector3 at, float volume = 1, float pitch = 1)
    {
        if (string.IsNullOrEmpty(path) || !Studio(out var fm)) return;
        try
        {
            var e = fm.PlayOneShot(path, at, null);
            if (!e.isValid()) return;
            e.setVolume(volume);
            e.setPitch(pitch);
        }
        catch (Exception x) { Err(x); }
    }

    // A looping sound kept alive while it is wanted, moved to where it is heard.
    public static void Loop(ref FMOD.Studio.EventInstance e, string path, Vector3 at, float volume, float pitch, string param = null, float value = 0)
    {
        try
        {
            if (!e.isValid())
            {
                if (volume <= 0.001f || !Studio(out var fm)) return;
                e = fm.GetEvent(path);
                if (!e.isValid()) return;
                e.start();
            }
            e.set3DAttributes(RuntimeUtils.To3DAttributes(at));
            e.setVolume(volume);
            e.setPitch(pitch);
            if (param != null) e.setParameterByName(param, value, false);
        }
        catch (Exception x) { Err(x); }
    }

    public static void Stop(ref FMOD.Studio.EventInstance e)
    {
        try
        {
            if (!e.isValid()) return;
            e.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
            e.release();
        }
        catch (Exception x) { Err(x); }
        e = default;
    }

    public static Transform PlayerById(ulong id)
    {
        if (!PlayerTracker.Instance) return null;
        foreach (var p in PlayerTracker.Instance.AllPlayers)
            if (p && p.GetComponent<BoltEntity>() is { } e && e.isAttached && e.networkId.PackedValue == id) return p.transform;
        return null;
    }

    public static ulong Me => Online && LocalPlayer.Transform && LocalPlayer.Transform.GetComponent<BoltEntity>() is { } e && e.isAttached ? e.networkId.PackedValue : 1;
}
