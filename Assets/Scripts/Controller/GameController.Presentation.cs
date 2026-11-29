using Mirror;
using SparkAge.Config;
using SparkAge.Controller.Ai;
using SparkAge.Controller.Network;
using SparkAge.Protocol;
using SparkAge.Framework.EventCenter;
using SparkAge.Framework.Hex;
using SparkAge.Core;
using SparkAge.Core.Ai;
using SparkAge.Core.Cities;
using SparkAge.Core.Hex;
using SparkAge.Core.Commands;
using SparkAge.Core.Players;
using SparkAge.Core.Units;
using SparkAge.View;
using SparkAge.View.UI;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static SparkAge.Controller.GameController;
using static SparkAge.Framework.EventCenter.EventDefine;
using static SparkAge.Core.GameState;

namespace SparkAge.Controller
{
    /// <summary>
    /// 表现层胶水：把服务端下发的结果转成事件与 UI 刷新。
    /// </summary>
    public partial class GameController
    {
        /// <summary>
        /// order操作被拒绝，返回Tips
        /// </summary>
        /// <param name="msg"></param>
        public void ApplyTip(TipMsg msg)
        {
            UI.GetPanel<HUD>().UpdateTips(msg.Tip);

            RecoverPhase();
        }
        /// <summary>
        /// order操作成功，同步返回的世界状态
        /// </summary>
        /// <param name="msg"></param>
        public void ApplyGameUpdate(GameUpdateMsg msg)
        {
            ApplyGameStateDelta(msg.Delta);
            RecoverPhase();
            ApplyHint(msg.Hint);

            SetPendingEndState(msg);
        }
        /// <summary>
        /// 本机表现：主机自己执行的指令不会走网络回环，直接在这里播给本地客户端。
        /// 远端客户端走 OnGameUpdateMsg → ApplyGameUpdate，最终同一套 ApplyHint。
        /// </summary>
        public void PresentLocal(GameUpdateMsg msg)
        {
            ApplyHint(msg.Hint);
        }
        private void ApplyGameStateDelta(GameStateDeltaMsg msg)
        {
            //更新GameState
            WorldSync.Apply(state, msg);
        }
        private void ApplyHint(HintMsg msg)
        {
            UnitHintData unitData = msg.UnitHintData;
            CityHintData cityData = msg.CityHintData;
            Unit unit, attacker, defender;
            City city;
            switch (msg.Type)
            {
                case HintType.NoHint:
                    return;
                case HintType.InitialGameUpdate:
                    List<Unit> settlers = new();
                    foreach(var id in msg.InitialUnits)
                    {
                        unit = state.TryGetUnit(id);
                        settlers.Add(unit);
                    }
                    EventCenter.Instance.EventTrigger<InitialSettlers>(new(settlers));
                    break;
                case HintType.BuildUnit:
                    unit = state.TryGetUnit(cityData.UnitId);
                    EventCenter.Instance.EventTrigger<BuildUnitEvent>(new(unit));
                    break;
                case HintType.FoundCity:
                    unit = state.TryGetDeadUnit(unitData.UnitId);
                    city = state.TryGetCity(unitData.TargetCityId);
                    EventCenter.Instance.EventTrigger<RemoveUnitEvent>(new(unit));
                    EventCenter.Instance.EventTrigger<BuildCityEvent>(new(city));
                    break;
                case HintType.MoveUnit:
                    unit = state.TryGetUnit(unitData.UnitId);
                    if (IsMyTurn)
                        phase = GamePhase.Animating;
                    EventCenter.Instance.EventTrigger<MoveUnitStartEvent>(new(unit, unitData.Path));
                    break;
                case HintType.AttackUnit:
                    if (unitData.AttackerIsDead)
                        attacker = state.TryGetDeadUnit(unitData.UnitId);
                    else
                        attacker = state.TryGetUnit(unitData.UnitId);
                    if (unitData.DefenderIsDead)
                        defender = state.TryGetDeadUnit(unitData.TargetUnitId);
                    else
                        defender = state.TryGetUnit(unitData.TargetUnitId);
                    if (IsMyTurn)
                        phase = GamePhase.Animating;
                    EventCenter.Instance.EventTrigger<AttackUnitStartEvent>(new(attacker, defender, unitData.Path, unitData.CanEnter));
                    break;
                case HintType.AttackCity:
                    {
                        attacker = state.TryGetUnit(unitData.UnitId);
                        city = state.TryGetCity(unitData.TargetCityId);

                        List<Unit> defeatedUnits = new List<Unit>();
                        if (unitData.DeadUnitIds != null)
                        {
                            foreach (int unitId in unitData.DeadUnitIds)
                            {
                                Unit deadUnit = state.TryGetDeadUnit(unitId);
                                if (deadUnit != null)
                                    defeatedUnits.Add(deadUnit);
                            }
                        }
                        if (IsMyTurn)
                            phase = GamePhase.Animating;
                        EventCenter.Instance.EventTrigger<AttackCityStartEvent>(new(attacker, city, unitData.Path, unitData.CityIsCaptured, defeatedUnits));
                    }
                    break;
                case HintType.EndPhase:
                    EventCenter.Instance.EventTrigger<SelectionClearEvent>(new());
                    UI.ShowPanel<HUD>().UpdateHUD(curPlayerName, curCharacterName, state.TurnNumber);
                    break;
            }
        }
    }
}
