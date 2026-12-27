namespace Doomrender;

// Operates on the play copy only. Triggers request a trip, never set floor heights.
internal sealed class LiftMotion(Sector sector, LiftSettings settings)
{
    private const float Speed = 2.5f;
    private readonly float home = sector.Floor;
    private readonly float destination = sector.Floor + settings.Travel;
    private enum Phase { Home, Outbound, Waiting, Returning }
    private Phase phase;
    private float remaining;

    public void Activate()
    {
        if (phase == Phase.Home) phase = Phase.Outbound;
        else if (phase == Phase.Waiting) phase = Phase.Returning;
    }

    public void Advance(float dt, float maxFloor)
    {
        if (phase == Phase.Home) return;
        if (phase == Phase.Waiting)
        {
            if (settings.ReturnDelay == null) return;
            remaining -= dt;
            if (remaining > 0) return;
            phase = Phase.Returning;
        }
        float target = phase == Phase.Outbound ? destination : home;
        float next = sector.Floor + Math.Clamp(target - sector.Floor, -Speed * dt, Speed * dt);
        if (next > sector.Floor && next > maxFloor) return;
        sector.Floor = next;
        if (sector.Floor != target) return;
        phase = phase == Phase.Outbound ? Phase.Waiting : Phase.Home;
        remaining = settings.ReturnDelay ?? 0;
    }
}
