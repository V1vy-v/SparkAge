namespace SparkAge.Core.Commands
{
    /// <summary>用单位攻击另一个单位</summary>
    public class AttackUnitCommand : Command
    {
        public int AttackerID;
        public int DefenderID;

        public AttackUnitCommand(int playerId, int attackerId, int defenderId) : base(playerId)
        {
            AttackerID = attackerId;
            DefenderID = defenderId;
        }
    }
}
