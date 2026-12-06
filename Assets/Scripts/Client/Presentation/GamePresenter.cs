using SparkAge.Core;
using SparkAge.Core.Cities;
using SparkAge.Core.Units;
using SparkAge.Framework.EventCenter;
using SparkAge.Protocol;
using SparkAge.View.UI;
using System;
using System.Collections.Generic;
using static SparkAge.Framework.EventCenter.EventDefine;

namespace SparkAge.Client
{
    /// <summary>
    /// 客户端表现层：把服务端下发的 Hint 翻译成事件与 UI 刷新。
    /// 只读 GameState，不修改任何规则状态；阶段切换通过回调交还给 GameController。
    /// </summary>
    public sealed class GamePresenter
    {
        readonly GameState state;
        readonly UIManager ui;
        readonly Func<bool> isMyTurn;
        readonly Func<(string playerName, string characterName)> currentPlayer;
        readonly Action onAnimationStart;

        public GamePresenter(
            GameState state,
            UIManager ui,
            Func<bool> isMyTurn,
            Func<(string playerName, string characterName)> currentPlayer,
            Action onAnimationStart)
        {
            this.state = state;
            this.ui = ui;
            this.isMyTurn = isMyTurn;
            this.currentPlayer = currentPlayer;
            this.onAnimationStart = onAnimationStart;
        }

        /// <summary>操作被拒绝时显示的提示条</summary>
        public void ShowTip(string tip)
        {
            // HUD 还没建出来时（切场景、退出对局）直接丢弃，
            // 否则这里抛异常会被 Mirror 判定为"消息处理异常"并直接断开连接
            HUD hud = ui?.GetPanel<HUD>();

            if (hud != null)
                hud.UpdateTips(tip);
        }

        /// <summary>播放一条服务端下发的表现指令</summary>
        public void Present(HintMsg msg)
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
                    foreach (var id in msg.InitialUnits)
                        settlers.Add(state.TryGetUnit(id));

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
                    EnterAnimating();
                    EventCenter.Instance.EventTrigger<MoveUnitStartEvent>(new(unit, unitData.Path));
                    break;

                case HintType.AttackUnit:
                    attacker = unitData.AttackerIsDead
                        ? state.TryGetDeadUnit(unitData.UnitId)
                        : state.TryGetUnit(unitData.UnitId);
                    defender = unitData.DefenderIsDead
                        ? state.TryGetDeadUnit(unitData.TargetUnitId)
                        : state.TryGetUnit(unitData.TargetUnitId);

                    EnterAnimating();
                    EventCenter.Instance.EventTrigger<AttackUnitStartEvent>(
                        new(attacker, defender, unitData.Path, unitData.CanEnter));
                    break;

                case HintType.AttackCity:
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

                    EnterAnimating();
                    EventCenter.Instance.EventTrigger<AttackCityStartEvent>(
                        new(attacker, city, unitData.Path, unitData.CityIsCaptured, defeatedUnits));
                    break;

                case HintType.EndPhase:
                    EventCenter.Instance.EventTrigger<SelectionClearEvent>(new());

                    HUD hud = ui?.ShowPanel<HUD>();

                    if (hud != null)
                    {
                        var (playerName, characterName) = currentPlayer();
                        hud.UpdateHUD(playerName, characterName, state.TurnNumber);
                    }

                    break;
            }
        }

        /// <summary>只有自己的回合才需要锁输入等动画</summary>
        private void EnterAnimating()
        {
            if (isMyTurn())
                onAnimationStart?.Invoke();
        }
    }
}
