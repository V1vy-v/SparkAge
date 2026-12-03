using SparkAge.Protocol;

namespace SparkAge.Controller
{
    /// <summary>对局阶段</summary>
    public enum GamePhase
    {
        PlayerTurn,
        OtherPhase,
        Animating,
        Spectator,
        GameOver,
        WaitingServer
    }

    /// <summary>
    /// 对局阶段状态机：只记录"现在处在哪个阶段、是否待结算"，不碰表现、网络与规则。
    /// 控制器负责在合适时机驱动它，表现层只读 <see cref="Phase"/>。
    /// </summary>
    public sealed class GameFlow
    {
        public GamePhase Phase { get; private set; } = GamePhase.PlayerTurn;

        /// <summary>主机暂停：冻结输入、AI 与演出推进，但不影响网络</summary>
        public bool IsPaused { get; private set; }

        public void SetPaused(bool paused) => IsPaused = paused;

        /// <summary>已登记"本条指令会结束对局"，等演出播完再消费</summary>
        public bool PendingGameOver { get; private set; }
        /// <summary>已登记"本方已出局、转为观战"</summary>
        public bool PendingSpectator { get; private set; }
        public int PendingWinnerId { get; private set; }

        public void EnterPlayerTurn() => Phase = GamePhase.PlayerTurn;
        public void EnterOtherPhase() => Phase = GamePhase.OtherPhase;
        public void EnterAnimating() => Phase = GamePhase.Animating;
        public void EnterSpectator() => Phase = GamePhase.Spectator;
        public void EnterGameOver() => Phase = GamePhase.GameOver;
        public void EnterWaiting() => Phase = GamePhase.WaitingServer;

        /// <summary>收到指令结果时登记结算状态（是否要等演出结束由控制器决定）</summary>
        public void SetPendingEnd(bool isGameOver, int winnerId, bool iAmOut)
        {
            if (isGameOver)
            {
                PendingGameOver = true;
                PendingWinnerId = winnerId;
                PendingSpectator = false;
            }
            else if (iAmOut)
            {
                PendingSpectator = true;
            }
        }

        /// <summary>消费"对局结束"标记，返回胜者 id</summary>
        public bool TryConsumeGameOver(out int winnerId)
        {
            winnerId = PendingWinnerId;

            if (!PendingGameOver)
                return false;

            PendingGameOver = false;
            PendingSpectator = false;
            return true;
        }

        /// <summary>消费"本方出局"标记</summary>
        public bool TryConsumeSpectator()
        {
            if (!PendingSpectator)
                return false;

            PendingSpectator = false;
            return true;
        }

        public void Reset()
        {
            Phase = GamePhase.PlayerTurn;
            IsPaused = false;
            PendingGameOver = false;
            PendingSpectator = false;
            PendingWinnerId = 0;
        }

        /// <summary>由 GameUpdateMsg 登记结算状态</summary>
        public void SetPendingEnd(GameUpdateMsg msg, bool iAmOut)
            => SetPendingEnd(msg.IsGameOver, msg.WinnerId, iAmOut);
    }
}
