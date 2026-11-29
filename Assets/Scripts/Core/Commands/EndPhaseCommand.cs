namespace SparkAge.Core.Commands
{
    /// <summary>结束当前玩家的行动阶段</summary>
    public class EndPhaseCommand : Command
    {
        public EndPhaseCommand(int playerId) : base(playerId)
        {
        }
    }
}
