namespace SparkAge.Core.Commands
{
    /// <summary>
    /// 调试用指令：让所有 AI 玩家立刻出局，城市移交给指令发起者。
    /// 只在主机侧由调试快捷键触发，用来验证结算流程，不参与正常玩法。
    /// </summary>
    public sealed class DebugEliminateAiCommand : Command
    {
        public DebugEliminateAiCommand(int playerId) : base(playerId)
        {
        }
    }
}
