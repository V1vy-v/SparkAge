using Mirror;
using SparkAge.Controller.Network;
using SparkAge.Core.Commands;
using System.Collections.Generic;
using UnityEngine;

namespace SparkAge.Controller
{
    /// <summary>
    /// 掉线玩家的回合处理（仅主机侧生效）：
    /// 第一次轮到他时给一段重连宽限期，超时才跳过；同一局里再轮到他仍未回来就立即跳过。
    /// 玩家重连后重新获得宽限期。
    /// </summary>
    public partial class GameController
    {
        /// <summary>掉线玩家第一次轮到时的等待时间（秒），Inspector 可调</summary>
        [SerializeField] float turnTimeoutSeconds = 20f;

        private readonly HashSet<int> autoSkippedPlayers = new HashSet<int>();
        private int watchedPlayer;
        private float turnTimer;

        /// <summary>每帧检查：当前玩家掉线时按策略跳过他的回合</summary>
        private void TickDisconnectedTurn()
        {
            if (!NetworkServer.active || state == null || flow.IsPaused || state.IsGameOver)
                return;

            int current = state.CurrentPlayer;

            if (current != watchedPlayer)
            {
                watchedPlayer = current;
                turnTimer = 0f;
            }

            // 在线（含 AI）就不用管，顺便清掉"已跳过"标记
            if (NetworkMgr.Instance == null || NetworkMgr.Instance.IsPlayerOnline(current))
            {
                autoSkippedPlayers.Remove(current);
                turnTimer = 0f;
                return;
            }

            // 掉线：第一次给宽限，之后立即跳过
            float limit = autoSkippedPlayers.Contains(current) ? 0f : Mathf.Max(0f, turnTimeoutSeconds);
            turnTimer += Time.deltaTime;

            if (turnTimer < limit)
                return;

            turnTimer = 0f;
            autoSkippedPlayers.Add(current);

            Debug.Log($"[Turn] 玩家 {current} 掉线，跳过其回合");

            NetworkMgr.Instance.ExecuteAndBroadcast(new EndPhaseCommand(current), null);
        }

        /// <summary>新一局/重开时清空跳过状态</summary>
        private void ResetTurnTimeoutState()
        {
            autoSkippedPlayers.Clear();
            watchedPlayer = 0;
            turnTimer = 0f;
        }
    }
}
