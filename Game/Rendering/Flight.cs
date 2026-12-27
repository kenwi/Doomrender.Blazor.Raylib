using System.Numerics;
using Raylib_cs;
using R = Raylib_cs.Raylib;

namespace Doomrender;

internal sealed class Flight
{
    private Vector3 position;
    private float yaw, pitch;
    private Vector3 Horizontal => new(MathF.Cos(yaw), 0, MathF.Sin(yaw));
    private Vector3 Forward => Horizontal * MathF.Cos(pitch) + Vector3.UnitY * MathF.Sin(pitch);
    private Vector3 Right => Vector3.Cross(Horizontal, Vector3.UnitY);

    // Use a rotating up vector so looking straight up and down never degenerates.
    public Camera3D Camera => new(position, position + Forward,
        Vector3.Cross(Right, Forward), 72, CameraProjection.Perspective);

    public void Reset(Level map)
    {
        yaw = pitch = 0;
        position = new(0,1.6f,0);
        if (map.Sectors.Count == 0) return;
        var room = map.Sectors[0];
        var center = room.Loop.Aggregate(Vector2.Zero,(p,i) => p + map.Vertices[i]) / room.Loop.Count;
        if (!Geometry.Contains(map,room,center))
        {
            var (a,b,c) = Geometry.Triangles(map,room).First();
            center = (a+b+c)/3;
        }
        var window = map.Windows.FirstOrDefault(w => room.Edges.Contains(w.Edge));
        if (window != null)
        {
            var target = (map.Vertices[window.A]+map.Vertices[window.B])/2 - center;
            yaw = MathF.Atan2(target.Y,target.X);
        }
        position = new(center.X, room.Floor + Math.Min(1.65f,(room.Ceiling-room.Floor)/2), center.Y);
    }

    public void Update(float dt, Vector2 delta)
    {
        static int Key(KeyboardKey k) => R.IsKeyDown(k) ? 1 : 0;
        yaw += delta.X * .0025f + (Key(KeyboardKey.Right)-Key(KeyboardKey.Left))*dt*1.8f;
        pitch += -delta.Y * .0025f + (Key(KeyboardKey.Up)-Key(KeyboardKey.Down))*dt*1.8f;
        var movement = Forward * (Key(KeyboardKey.W)-Key(KeyboardKey.S))
            + Right * (Key(KeyboardKey.D)-Key(KeyboardKey.A))
            + Vector3.UnitY * (Key(KeyboardKey.E)-Key(KeyboardKey.Q));
        if (movement.LengthSquared() > 0)
            position += Vector3.Normalize(movement)*dt*(R.IsKeyDown(KeyboardKey.LeftShift) ? 12 : 4);
    }
}
