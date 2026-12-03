using Mirror;
using SparkAge.Controller.Network;
using SparkAge.Core;
using SparkAge.Core.Ai;
using SparkAge.Core.Commands;
using System.Collections;
using UnityEngine;

namespace SparkAge.Controller.Ai
{
    public class AiDriver
    {
        GameState state;
        GameInfo gameInfo;
        AiDecider decider;
        WaitForSeconds stepDelay;
        int maxStepsPerTurn;
        System.Func<bool> isPaused;
        bool IsAi(int id) => gameInfo.GetPlayerInfo(id)?.IsAi == true;

        public AiDriver(GameState state, GameInfo gameInfo, AiDecider decider, System.Func<bool> isPaused = null, float stepDelay = 1f, int maxStepsPerTurn = 100)
        {
            this.state = state;
            this.gameInfo = gameInfo;
            this.decider = decider;
            this.isPaused = isPaused;
            this.stepDelay = new WaitForSeconds(stepDelay);
            this.maxStepsPerTurn = maxStepsPerTurn;
        }

        public IEnumerator Run(int firstAiPlayerId)
        {
            if (state.IsGameOver)
                yield break;

            if (!NetworkServer.active)
                yield break;

            if (!IsAi(firstAiPlayerId))
                yield break;

            int aiPlayerId = firstAiPlayerId;
            int steps = 0;

            while (state.CurrentPlayer == aiPlayerId && IsAi(aiPlayerId) && !state.IsGameOver)
            {
                // 主机暂停时 AI 停手，恢复后继续
                while (isPaused != null && isPaused())
                    yield return null;

                if (steps == 0)
                    decider.Reset(aiPlayerId);

                if (steps >= maxStepsPerTurn)
                {
                    NetworkMgr.Instance.ExecuteAndBroadcast(new EndPhaseCommand(aiPlayerId), null);

                    aiPlayerId = state.CurrentPlayer;
                    steps = 0;

                    if (!IsAi(aiPlayerId))
                        yield break;

                    yield return stepDelay;
                    continue;
                }

                Command order = decider.Decide();
                if (order == null)
                    order = new EndPhaseCommand(aiPlayerId);

                NetworkMgr.Instance.ExecuteAndBroadcast(order, null);
                steps++;

                if (state.IsGameOver)
                    yield break;

                if (order is EndPhaseCommand)
                {
                    aiPlayerId = state.CurrentPlayer;
                    steps = 0;

                    if (!IsAi(aiPlayerId))
                        yield break;

                    yield return stepDelay;
                    continue;
                }

                yield return stepDelay;
            }
        }
    }
}
