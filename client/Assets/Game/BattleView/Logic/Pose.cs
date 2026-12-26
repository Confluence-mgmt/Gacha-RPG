using Game.Sim;

namespace Game.BattleView
{
    /// <summary>What a figure is seen doing: the actions of spec 15.6, for which the art has pictures.</summary>
    public enum Pose { Idle, Move, Basic1, Basic2, Basic3, Skill, Arts, TrueArts, SuperArts, Hit, Guard, Victory, Ko }

    public static class Poses
    {
        private const int FramesPerSecond = 24;

        /// <summary>The name in animation.json.</summary>
        public static string Name(Pose pose) => pose switch
        {
            Pose.Basic1 => "basic_1",
            Pose.Basic2 => "basic_2",
            Pose.Basic3 => "basic_3",
            Pose.TrueArts => "true_arts",
            Pose.SuperArts => "super_arts",
            _ => pose.ToString().ToLowerInvariant(),
        };

        /// <summary>The length of its pictures, in ticks of the fight.</summary>
        public static float Ticks(Pose pose) => (float)SimInfo.TicksPerSecond / FramesPerSecond * pose switch
        {
            Pose.Move => 16,
            Pose.Basic1 => 12,
            Pose.Basic2 => 12,
            Pose.Basic3 => 12,
            Pose.Skill => 20,
            Pose.Arts => 30,
            Pose.TrueArts => 36,
            Pose.SuperArts => 36,
            Pose.Hit => 6,
            Pose.Guard => 8,
            Pose.Ko => 16,
            _ => 24,
        };

        /// <param name="count">How many basic attacks this unit has made: the three take turns.</param>
        public static Pose Of(ActionSlot slot, int count) => slot switch
        {
            ActionSlot.Basic => Pose.Basic1 + (count % 3),
            ActionSlot.Arts => Pose.Arts,
            ActionSlot.TrueArts => Pose.TrueArts,
            ActionSlot.SuperArts => Pose.SuperArts,
            ActionSlot.BossAttack => Pose.Arts,
            _ => Pose.Skill,
        };
    }
}
