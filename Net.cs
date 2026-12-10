using Bolt;
using SonsSdk.Networking;
using UdpKit;

namespace Wingsuit;

// Whoever flies sends how they fly, ten times a second; the host passes it on. Other players see the suit open, the
// body lie along the flight and hear the wind. Alone, nothing is sent.
public class Net : Packets.NetEvent
{
    const byte PoseMsg = 1, EndMsg = 2;
    public static readonly Net Event = new();
    public override string Id => "Wingsuit_Net";

    static GlobalTargets Out => Core.Client ? GlobalTargets.OnlyServer : GlobalTargets.Others;
    static float _next;

    public static void Hello() { }

    public static void Start()
    {
        _next = 0;
        Pose();
    }

    public static void Pose()
    {
        if (Core.Ds || !Core.Online || Time.time < _next) return;
        _next = Time.time + 0.1f;
        var p = Event.NewPacket(32, Out);
        WritePose(p.Packet, Core.Me, Flight.V, Flight.Bank, Flight.Flare, Flight.Tuck);
        Event.Send(p);
    }

    static void WritePose(UdpPacket p, ulong id, Vector3 v, float bank, float flare, float tuck)
    {
        p.WriteByte(PoseMsg);
        p.WriteULong(id);
        p.WriteFloat(v.x);
        p.WriteFloat(v.y);
        p.WriteFloat(v.z);
        p.WriteFloat(bank);
        p.WriteByte((byte)(Mathf.Clamp01(flare) * 255));
        p.WriteByte((byte)(Mathf.Clamp01(tuck) * 255));
    }

    public static void End(Outcome how)
    {
        if (Core.Ds || !Core.Online) return;
        var p = Event.NewPacket(12, Out);
        p.Packet.WriteByte(EndMsg);
        p.Packet.WriteULong(Core.Me);
        p.Packet.WriteByte((byte)how);
        Event.Send(p);
    }

    public override void Read(UdpPacket packet, BoltConnection from)
    {
        if (!Core.InGame) return;
        try { Handle(packet); }
        catch (Exception e) { Core.Err(e); }
    }

    static void Handle(UdpPacket packet)
    {
        var msg = packet.ReadByte();
        var id = packet.ReadULong();
        if (msg == PoseMsg)
        {
            var v = new Vector3(packet.ReadFloat(), packet.ReadFloat(), packet.ReadFloat());
            var bank = packet.ReadFloat();
            var flare = packet.ReadByte() / 255f;
            var tuck = packet.ReadByte() / 255f;
            // (A server shows nothing: it only passes the flight on.)
            if (!Core.Ds) Flyers.Heard(id, true, v, bank, flare, tuck);
            if (Core.Online && !Core.Client)
            {
                var p = Event.NewPacket(32, GlobalTargets.Others);
                WritePose(p.Packet, id, v, bank, flare, tuck);
                Event.Send(p);
            }
        }
        else if (msg == EndMsg)
        {
            var how = (Outcome)packet.ReadByte();
            if (!Core.Ds) Flyers.Ended(id, how);
            if (Core.Online && !Core.Client)
            {
                var p = Event.NewPacket(12, GlobalTargets.Others);
                p.Packet.WriteByte(EndMsg);
                p.Packet.WriteULong(id);
                p.Packet.WriteByte((byte)how);
                Event.Send(p);
            }
        }
    }
}
