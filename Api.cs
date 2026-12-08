namespace Wingsuit;

// For other mods (the Wright Flyer, the balloon): read through AppDomain data, no reference to this dll needed.
//   var api = AppDomain.CurrentDomain.GetData("wingsuit.api") as Dictionary<string, object>;
//   (Func<bool>)api["HasSuit"], (Func<bool>)api["Flying"], (Func<Vector3, bool>)api["Deploy"], (Action<Action<bool>>)api["OnFlying"]
public static class Api
{
    public static bool HasSuit => Suit.Owned;
    public static bool Flying => Flight.Flying;
    public static event Action<bool> Changed;

    // Opens the suit at once with this velocity (jumping out of something that flies). False without a suit.
    public static bool Deploy(Vector3 velocity)
    {
        if (Flight.Flying || !Suit.Owned) return false;
        Flight.Begin(velocity, true);
        return Flight.Flying;
    }

    public static void Raise(bool flying)
    {
        try { Changed?.Invoke(flying); }
        catch (Exception e) { Core.Err(e); }
    }

    public static void Publish()
    {
        AppDomain.CurrentDomain.SetData("wingsuit.api", new Dictionary<string, object>
        {
            ["HasSuit"] = (Func<bool>)(() => HasSuit),
            ["Flying"] = (Func<bool>)(() => Flying),
            ["Deploy"] = (Func<Vector3, bool>)Deploy,
            ["OnFlying"] = (Action<Action<bool>>)(a => Changed += a),
        });
    }
}
