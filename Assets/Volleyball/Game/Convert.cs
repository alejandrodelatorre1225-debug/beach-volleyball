using UnityEngine;

namespace Volleyball.Game
{
    static class Convert
    {
        public static Vector3 ToUnity(this System.Numerics.Vector3 v) => new Vector3(v.X, v.Y, v.Z);
        public static System.Numerics.Vector2 ToCore(this Vector2 v) => new System.Numerics.Vector2(v.x, v.y);
    }
}
