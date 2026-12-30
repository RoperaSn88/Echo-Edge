using System;

namespace EchoEdge.Domain.OriginCore
{
    /// <summary>
    /// 源核（OriginCore）上の1マスの座標。
    /// X は列（左が0）、Y は行（上が0）。UnityEngine に依存しないよう独自の型にしている。
    /// </summary>
    public readonly struct CoreCell : IEquatable<CoreCell>
    {
        public int X { get; }
        public int Y { get; }

        public CoreCell(int x, int y)
        {
            X = x;
            Y = y;
        }

        public static CoreCell operator +(CoreCell a, CoreCell b) => new CoreCell(a.X + b.X, a.Y + b.Y);
        public static CoreCell operator -(CoreCell a, CoreCell b) => new CoreCell(a.X - b.X, a.Y - b.Y);
        public static bool operator ==(CoreCell a, CoreCell b) => a.Equals(b);
        public static bool operator !=(CoreCell a, CoreCell b) => !a.Equals(b);

        /// <summary>上下左右の4方向</summary>
        public static readonly CoreCell[] FourDirections =
        {
            new CoreCell(1, 0), new CoreCell(-1, 0), new CoreCell(0, 1), new CoreCell(0, -1),
        };

        public bool Equals(CoreCell other) => X == other.X && Y == other.Y;
        public override bool Equals(object obj) => obj is CoreCell other && Equals(other);
        public override int GetHashCode() => (X * 397) ^ Y;
        public override string ToString() => $"({X}, {Y})";
    }
}
