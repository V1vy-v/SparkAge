using SparkAge.Core.Commands;
using SparkAge.Server;

namespace SparkAge.Controller
{
    /// <summary>
    /// 指令入口：把提交上来的 Command 交给权威侧 <see cref="GameServer"/> 执行，
    /// 这里只处理与流程相关的事（结算标记、唤醒 AI），不碰任何表现。
    /// </summary>
    public partial class GameController
    {
        GameServer server;

        public ExecuteResult ExecuteOrder(Command order)
        {
            if (server == null)
                return ExecuteResult.Failure("服务端未就绪");

            ExecuteResult result = server.Execute(order);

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
