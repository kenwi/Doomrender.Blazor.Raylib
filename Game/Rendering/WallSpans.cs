namespace Doomrender;

public readonly record struct WallSpan(float Bottom, float Top);

public static class WallSpans
{
    // Evaluate once per owner. A shared window can have different materials
    // and different floor/ceiling limits on its two inward-facing sides.
    public static IEnumerable<WallSpan> For(Sector side, Sector? neighbor, Window? window = null)
    {
        if (neighbor is null)
        {
            yield return new(side.Floor, side.Ceiling);
            yield break;
        }

        float bottom = Math.Clamp(window?.Sill ?? neighbor.Floor, side.Floor, side.Ceiling);
        float top = Math.Clamp(window?.Lintel ?? (neighbor.Sky ? side.Ceiling : neighbor.Ceiling),
            side.Floor, side.Ceiling);
        if (top <= bottom)
        {
            yield return new(side.Floor, side.Ceiling);
            yield break;
        }

        if (bottom > side.Floor) yield return new(side.Floor, bottom);
        if (top < side.Ceiling) yield return new(top, side.Ceiling);
    }
}
