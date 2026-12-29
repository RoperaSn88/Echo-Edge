namespace EchoEdge.Domain.OriginCore
{
    /// <summary>
    /// モジュールの回転（時計回り、90°刻み）。裏返しは仕様上できない。
    /// </summary>
    public enum ModuleRotation
    {
        Deg0 = 0,
        Deg90 = 1,
        Deg180 = 2,
        Deg270 = 3,
    }

    public static class ModuleRotationExtensions
    {
        /// <summary>時計回りに90°回した向き</summary>
        public static ModuleRotation Clockwise(this ModuleRotation rotation) => (ModuleRotation)(((int)rotation + 1) % 4);

        /// <summary>反時計回りに90°回した向き</summary>
        public static ModuleRotation CounterClockwise(this ModuleRotation rotation) => (ModuleRotation)(((int)rotation + 3) % 4);
    }
}
