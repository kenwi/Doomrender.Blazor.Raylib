using System.Numerics;

namespace Doomrender;

// The shared edge stays fixed. Positive depth extends into the second owner,
// negative into the first, independently of vertex numbering and loop winding.
internal readonly record struct WindowFrame(Sector Side, Vector2 Offset, float Depth)
{
    public static WindowFrame Resolve(Level map, Window window)
    {
        var owners = map.Owners(window.Edge).ToArray();
        var a = map.Vertices[window.A];
        var b = map.Vertices[window.B];
        var tangent = Vector2.Normalize(b - a);
        var normal = new Vector2(-tangent.Y, tangent.X);
        var middle = (a + b) / 2;
        if (!Geometry.Contains(map, owners[1], middle + normal * .001f))
            normal = -normal;

        float AutoDepth()
        {
            // A shallow strip between the window and the yard is a wall reveal.
            // Align to its far edge, including when that edge has been split.
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < 2; i++)
            {
                foreach (var edge in owners[i].Edges)
                {
                    if (edge == window.Edge) continue;
                    var p = map.Vertices[edge.A] - middle;
                    var q = map.Vertices[edge.B] - middle;
                    if (Vector2.Dot(p,tangent) * Vector2.Dot(q,tangent) > 0 ||
                        Math.Abs(Vector2.Dot(q-p,normal)) > .001f) continue;
                    float d = Vector2.Dot(p,normal);
                    if ((i == 0 ? d < 0 : d > 0) && Math.Abs(d) < Math.Abs(nearest))
                        nearest = d;
                }
            }
            if (Math.Abs(nearest) <= 2) return nearest;
            return owners[0].Sky && !owners[1].Sky ? -.25f : .25f;
        }

        float depth = window.Depth ?? AutoDepth();
        return new(owners[depth < 0 ? 0 : 1], normal * depth, depth);
    }
}
