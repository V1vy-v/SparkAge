namespace SparkAge.Core.Commands
{
    /// <summary>
    /// 玩家指令基类。
    /// 客户端只表达意图：<see cref="PlayerId"/> 由服务端按网络连接填充，
    /// 客户端自己填的任何身份信息都不被信任。
    /// </summary>
    public abstract class Command
    {
        /// <summary>发起者玩家 Id（服务端填充）</summary>
        public int PlayerId;

        /// <summary>对局标识（用地图种子），0 表示不校验</summary>
        public int MatchId;

        /// <summary>提交时客户端认为的回合数，0 表示不校验</summary>
        public int Turn;

        /// <summary>客户端自增序号，用于去重，0 表示不校验</summary>
        public int Seq;

        protected Command(int playerId)
        {
            PlayerId = playerId;
        }
    }
}
