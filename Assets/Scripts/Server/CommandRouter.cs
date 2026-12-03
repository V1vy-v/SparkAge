using SparkAge.Core.Commands;
using SparkAge.Protocol;
using System.Collections.Generic;

namespace SparkAge.Server
{
    /// <summary>
    /// 服务端指令入口：对局校验 → 序号去重 → 还原成 Command。
    /// 身份由调用方按连接查 <see cref="SlotRegistry"/> 后传入，这里不信任消息内容。
    /// </summary>
    public class CommandRouter
    {
        private readonly Dictionary<int, int> lastSeqByPlayer = new Dictionary<int, int>();

        /// <summary>当前对局 id（用地图种子充当），来自另一局的包会被丢弃</summary>
        public int MatchId { get; private set; }

        public void StartMatch(int matchId)
        {
            MatchId = matchId;
            lastSeqByPlayer.Clear();
        }

        public void Reset()
        {
            MatchId = 0;
            lastSeqByPlayer.Clear();
        }

        /// <summary>
        /// 校验并还原一条网络指令。返回 false 表示应当直接丢弃（身份不明 / 过期 / 重复 / 无法解析）。
        /// </summary>
        public bool TryAccept(int playerId, CommandMsg msg, out Command command)
        {
            command = null;

            if (playerId == 0)
                return false;

            // 跨对局的包直接丢弃
            if (msg.MatchId != 0 && msg.MatchId != MatchId)
                return false;

            // 同一玩家重复或过期的序号直接丢弃（幂等）
            if (msg.Seq != 0)
            {
                if (lastSeqByPlayer.TryGetValue(playerId, out int last) && msg.Seq <= last)
                    return false;

                lastSeqByPlayer[playerId] = msg.Seq;
            }

            command = CommandSerializer.ToCommand(msg, playerId);
            if (command == null)
                return false;

            command.MatchId = MatchId;
            command.Turn = msg.Turn;
            return true;
        }
    }
}
