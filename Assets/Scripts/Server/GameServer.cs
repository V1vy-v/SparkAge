using SparkAge.Core;
using SparkAge.Core.Commands;

namespace SparkAge.Server
{
    /// <summary>
    /// 权威对局：持有世界状态、指令执行器与校验路由。
    /// 主机侧所有改状态的路径都必须经过这里，客户端只能提交意图。
    /// </summary>
    public class GameServer
    {
        public GameState State { get; }
        public CommandRouter Router { get; }

        private readonly CommandExecutor executor;

        public GameServer(GameState state)
        {
            State = state;
            executor = new CommandExecutor(state);
            Router = new CommandRouter();
        }

        /// <summary>开局：登记对局 id，清空序号表</summary>
        public void StartMatch(int matchId) => Router.StartMatch(matchId);

        /// <summary>执行一条已通过校验的指令</summary>
        public ExecuteResult Execute(Command command) => executor.Execute(command);

        public void Reset() => Router.Reset();
    }
}
