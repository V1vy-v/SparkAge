using SparkAge.Core.Commands;
using SparkAge.Server;

namespace SparkAge.Controller
{
    /// <summary>
    /// 指令入口：把提交上来的 Command 交给 <see cref="CommandExecutor"/> 执行，
    /// 这里只处理与流程相关的事（结算标记、唤醒 AI），不碰任何表现。
    /// </summary>
    public partial class GameController
    {
        CommandExecutor executor;

        public ExecuteResult ExecuteOrder(Command order)
        {
            ExecuteResult result = executor.Execute(order);

            if (result.Type == ExecuteResultType.GameUpdate)
            {
                SetPendingEndState(result.GameUpdateMsg);

                // 回合结束后由控制器负责唤醒 AI；执行器本身不参与流程调度
                if (order is EndPhaseCommand)
                    TryStartAi();
            }

            return result;
        }
    }
}
