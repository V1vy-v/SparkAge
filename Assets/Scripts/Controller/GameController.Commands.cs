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
    /// 指令执行部分：校验、分发到 GameState、把结果打包成 GameUpdateMsg。
    /// </summary>
    public partial class GameController
    {
        #region 二、主机端侧
        public enum ExecuteResultType { Tip, GameUpdate }
        public struct ExecuteResult
        {
            public ExecuteResultType Type;
            public TipMsg Tip;
            public GameUpdateMsg GameUpdateMsg;
        }
        /// <summary>
        /// 执行order：接收来自自身或其他客户端的order，分发给GameState执行
        /// </summary>
        /// <param name="order"></param>
        /// <returns></returns>
        public ExecuteResult ExecuteOrder(Command order)
        {
            if (order == null)
                return Fail("指令无效");

            if (state.IsGameOver)
                return Fail("游戏已结束");

            // 过期指令：客户端仍停留在旧回合，拒绝后由客户端刷新重试
            if (order.Turn != 0 && order.Turn != state.TurnNumber)
                return Fail("回合已变化，请重试");

            if (!state.IsPlayerAlive(order.PlayerId) || order.PlayerId != state.CurrentPlayer)
            {
                return Fail("当前无法操作");
            }

            ExecuteResult result = new ExecuteResult();

            switch (order)
            {
                case MoveUnitCommand o:
                    result = TryMoveUnit(o.UnitID, o.Target);
                    break;
                case AttackUnitCommand o:
                    result = TryAttackUnit(o.AttackerID, o.DefenderID);
                    break;
                case AttackCityCommand o:
                    result = TryAttackCity(o.AttackerID, o.CityID);
                    break;
                case FoundCityCommand o:
                    result = TryFoundCity(o.UnitID);
                    break;
                case BuildUnitCommand o:
                    result = TryBuildUnit(o.CityID, o.Type);
                    break;
                case EndPhaseCommand o:
                    result = TryEndPhase();
                    break;
            }

            if (result.Type == ExecuteResultType.GameUpdate)
            {
                result.GameUpdateMsg.IsGameOver = state.IsGameOver;
                result.GameUpdateMsg.WinnerId = state.WinnerId;

                SetPendingEndState(result.GameUpdateMsg);
            }

            return result;
        }
        private ExecuteResult TryEndPhase()
        {
            state.EndPhase();

            //更新回合数和当前玩家
            EventCenter.Instance.EventTrigger<SelectionClearEvent>(new());
            UIManager.Instance.ShowPanel<HUD>().UpdateHUD(curPlayerName, curCharacterName, state.TurnNumber);

            TryStartAi();

            //全量更新
            List<UnitData> unitDatas = new List<UnitData>();
            foreach (var unit in state.AllUnits)
                unitDatas.Add(Unit2Data(unit));
            List<CityData> cityDatas = new List<CityData>();
            foreach (var city in state.AllCities)
                cityDatas.Add(City2Data(city));
            List<PlayerData> playerDatas = new List<PlayerData>();
            foreach (var player in state.AllPlayers)
                playerDatas.Add(Player2Data(player));

            return new ExecuteResult
            {
                Type = ExecuteResultType.GameUpdate,
                GameUpdateMsg = new GameUpdateMsg
                {
                    Delta = new GameStateDeltaMsg
                    {
                        turnNumber = state.TurnNumber,
                        curPlayer = state.CurrentPlayer,
                        UnitDatas = unitDatas,
                        CityDatas = cityDatas,
                        PlayerDatas = playerDatas
                    },
                    Hint = new HintMsg
                    {
                        Type = HintType.EndPhase
                    }
                }
            };

            //if (NetworkServer.active && session.GetControllerType(state.CurrentPlayer) == ControllerType.AI) 
            //{ 
            //    phase = GamePhase.AiPhase;
            //    HandleAiOrders();
            //}
            //else
            //    phase = GamePhase.PlayerTurn;
        }
        private ExecuteResult TryMoveUnit(int unitId, HexCoord tarHex)
        {
            Unit unit = state.TryGetUnit(unitId);
            if (unit == null)
                return Fail("移动失败：单位不存在");

            MoveResult result = state.MoveUnit(unit, tarHex);
            if (!result.Success)
            {
                return Fail(GetMoveFailTip(result.Reason));
            }

            //更新表现层
            if (IsMyTurn)
                phase = GamePhase.Animating;
            EventCenter.Instance.EventTrigger<MoveUnitStartEvent>(new(unit, result.Path));

            return new ExecuteResult
            {
                Type = ExecuteResultType.GameUpdate,
                GameUpdateMsg = new GameUpdateMsg
                {
                    Delta = new GameStateDeltaMsg
                    {
                        turnNumber = state.TurnNumber,
                        curPlayer = state.CurrentPlayer,
                        UnitDatas = new List<UnitData> { Unit2Data(unit) }
                    },
                    Hint = new HintMsg
                    {
                        Type = HintType.MoveUnit,
                        UnitHintData = new UnitHintData
                        {
                            UnitId = unitId,
                            Path = result.Path
                        }
                    }
                }
            };
        }
        private ExecuteResult TryFoundCity(int unitID)
        {
            Unit unit = state.TryGetUnit(unitID);
            if (unit == null)
                return Fail("建城失败：单位不存在");
            FoundCityResult result = state.FoundCity(unit);
            if (!result.Success)
                return Fail(GetFoundCityFailTip(result.Reason));

            //更新表现层
            EventCenter.Instance.EventTrigger<RemoveUnitEvent>(new(unit));
            EventCenter.Instance.EventTrigger<BuildCityEvent>(new(result.City));

            return new ExecuteResult
            {
                Type = ExecuteResultType.GameUpdate,
                GameUpdateMsg = new GameUpdateMsg
                {
                    Delta = new GameStateDeltaMsg
                    {
                        turnNumber = state.TurnNumber,
                        curPlayer = state.CurrentPlayer,
                        UnitDatas = new List<UnitData> { Unit2Data(unit) },
                        CityDatas = new List<CityData> { City2Data(result.City) }
                    },
                    Hint = new HintMsg
                    {
                        Type = HintType.FoundCity,
                        UnitHintData = new UnitHintData
                        {
                            UnitId = unit.ID,
                            TargetCityId = result.City.ID
                        }
                    }
                }
            };
        }
        private ExecuteResult TryBuildUnit(int cityID, UnitType type)
        {
            City city = state.TryGetCity(cityID);
            if (city == null)
                return Fail("建造失败：城市不存在");

            BuildUnitResult result = state.BuildUnit(city, type);
            if (!result.Success)
                return Fail(GetBuildUnitFailTip(result.Reason));

            //更新表现层
            EventCenter.Instance.EventTrigger<BuildUnitEvent>(new(result.Unit));

            return new ExecuteResult
            {
                Type = ExecuteResultType.GameUpdate,
                GameUpdateMsg = new GameUpdateMsg
                {
                    Delta = new GameStateDeltaMsg
                    {
                        turnNumber = state.TurnNumber,
                        curPlayer = state.CurrentPlayer,
                        UnitDatas = new List<UnitData> { Unit2Data(result.Unit) },
                        CityDatas = new List<CityData> { City2Data(city) }
                    },
                    Hint = new HintMsg
                    {
                        Type = HintType.BuildUnit,
                        CityHintData = new CityHintData
                        {
                            CityId = city.ID,
                            UnitId = result.Unit.ID
                        }
                    }
                }
            };
        }
        private ExecuteResult TryAttackUnit(int attackerID, int defenderID)
        {
            Unit attacker = state.TryGetUnit(attackerID);
            Unit defender = state.TryGetUnit(defenderID);
            if (attacker == null || defender == null)
                return Fail("攻击失败：攻击单位或目标单位不存在");

            AttackUnitResult result = state.AttackUnit(attacker, defender);
            if (!result.Success)
                return Fail(GetAttackUnitFailTip(result.Reason));

            //更新表现层
            if (IsMyTurn)
                phase = GamePhase.Animating;
            EventCenter.Instance.EventTrigger<AttackUnitStartEvent>(new(attacker, defender, result.Path, result.CanEnter));

            return new ExecuteResult
            {
                Type = ExecuteResultType.GameUpdate,
                GameUpdateMsg = new GameUpdateMsg
                {
                    Delta = new GameStateDeltaMsg
                    {
                        turnNumber = state.TurnNumber,
                        curPlayer = state.CurrentPlayer,
                        UnitDatas = new List<UnitData> { Unit2Data(attacker), Unit2Data(defender) }
                    },
                    Hint = new HintMsg
                    {
                        Type = HintType.AttackUnit,
                        UnitHintData = new UnitHintData
                        {
                            UnitId = attackerID,
                            Path = result.Path,
                            TargetUnitId = defenderID,
                            CanEnter = result.CanEnter,
                            AttackerIsDead = attacker.IsDead,
                            DefenderIsDead = defender.IsDead
                        }
                    }
                }
            };

        }
        private ExecuteResult TryAttackCity(int attackerID, int cityID)
        {
            Unit attacker = state.TryGetUnit(attackerID);
            City city = state.TryGetCity(cityID);
            if (attacker == null || city == null)
                return Fail("攻击失败：攻击单位或目标城市不存在");

            AttackCityResult result = state.AttackCity(attacker, city);
            if (!result.Success)
                return Fail(GetAttackCityFailTip(result.Reason));

            //更新表现层
            if (IsMyTurn)
                phase = GamePhase.Animating;
            EventCenter.Instance.EventTrigger<AttackCityStartEvent>(new(attacker, city, result.Path, result.CityIsCaptured, result.DefenderUnits));

            //构建上传消息
            List<UnitData> unitDatas = new List<UnitData>();
            unitDatas.Add(Unit2Data(attacker));

            List<int> deadUnitIds = new List<int>();

            foreach (var unit in result.DefenderUnits)
            {
                unitDatas.Add(Unit2Data(unit));
                deadUnitIds.Add(unit.ID);
            }

            List<PlayerData> playerDatas = new List<PlayerData>();
            foreach (var player in state.AllPlayers)
            {
                playerDatas.Add(Player2Data(player));
            }

            return new ExecuteResult
            {
                Type = ExecuteResultType.GameUpdate,
                GameUpdateMsg = new GameUpdateMsg
                {
                    Delta = new GameStateDeltaMsg
                    {
                        turnNumber = state.TurnNumber,
                        curPlayer = state.CurrentPlayer,
                        UnitDatas = unitDatas,
                        CityDatas = new List<CityData> { City2Data(city) },
                        PlayerDatas = playerDatas
                    },
                    Hint = new HintMsg
                    {
                        Type = HintType.AttackCity,
                        UnitHintData = new UnitHintData
                        {
                            UnitId = attackerID,
                            Path = result.Path,
                            TargetCityId = cityID,
                            CityIsCaptured = result.CityIsCaptured,
                            DeadUnitIds = deadUnitIds
                        }
                    }
                }
            };
        }

        /// <summary>
        /// 工具类方法
        /// </summary>
        private static ExecuteResult Fail(string tip)
            => new ExecuteResult { Type = ExecuteResultType.Tip, Tip = new TipMsg { Tip = tip } };
        private static string GetMoveFailTip(MoveFailReason reason) => reason switch
        {
            MoveFailReason.WrongUnitID => "移动失败：单位不存在",
            MoveFailReason.NoAccess => "移动失败：不是当前玩家的单位",
            MoveFailReason.InvaildPos => "移动失败：目标格无法停留",
            MoveFailReason.Unreachable => "移动失败：移动力不足",
            MoveFailReason.NoPath => "移动失败：无法到达目标",
            _ => "移动失败"
        };
        private static string GetFoundCityFailTip(FoundCityFailReason reason) => reason switch
        {
            FoundCityFailReason.WrongUnitID => "建城失败：单位不存在",
            FoundCityFailReason.NoAccess => "建城失败：不是当前玩家的单位",
            FoundCityFailReason.NotSettler => "建城失败：只有移民可以建城",
            FoundCityFailReason.Unbuildable => "建城失败：该地块不可建城",
            FoundCityFailReason.OccupiedByUnit => "建城失败：该地块已有单位",
            FoundCityFailReason.OccupiedByCity => "建城失败：该地块已属于城市",
            _ => "建城失败"
        };
        private static string GetBuildUnitFailTip(BuildUnitFailReason reason) => reason switch
        {
            BuildUnitFailReason.WrongCityID => "建造失败：城市不存在",
            BuildUnitFailReason.NoAccess => "建造失败：不是当前玩家的城市",
            BuildUnitFailReason.NotEnoughProduction => "建造失败：生产力不足",
            BuildUnitFailReason.NoUnitSpawnNear => "建造失败：城市周围没有可用地块",
            _ => "建造失败"
        };
        private static string GetAttackUnitFailTip(AttackUnitFailReason reason) => reason switch
        {
            AttackUnitFailReason.WrongUnitID => "攻击失败：单位不存在",
            AttackUnitFailReason.NoAccess => "攻击失败：不是当前玩家的单位",
            AttackUnitFailReason.IsSameOwner => "攻击失败：不能攻击己方单位",
            AttackUnitFailReason.IsSettler => "攻击失败：移民不能攻击",
            AttackUnitFailReason.Unreachable => "攻击失败：目标不在攻击范围内",
            _ => "攻击失败"
        };
        private static string GetAttackCityFailTip(AttackCityFailReason reason) => reason switch
        {
            AttackCityFailReason.WrongUnitID => "攻击失败：单位不存在",
            AttackCityFailReason.WrongCityID => "攻击失败：城市不存在",
            AttackCityFailReason.NoAccess => "攻击失败：不是当前玩家的单位",
            AttackCityFailReason.IsSameOwner => "攻击失败：不能攻击己方城市",
            AttackCityFailReason.IsSettler => "攻击失败：移民不能攻击",
            AttackCityFailReason.Unreachable => "攻击失败：目标城市不在攻击范围内",
            _ => "攻击失败"
        };
        private static UnitData Unit2Data(Unit unit) => new UnitData
        {
            Id = unit.ID,
            Owner = unit.Owner,
            Type = unit.Type,
            Position = unit.Position,
            Hp = unit.Hp,
            MovementLeft = unit.MovementLeft,
            IsDead = unit.IsDead
        };
        private static CityData City2Data(City city) => new CityData
        {
            Id = city.ID,
            Owner = city.Owner,
            Name = city.Name,
            Position = city.Position,
            Production = city.Production,
            Hp = city.Hp,
        };
        private static PlayerData Player2Data(PlayerState player) => new PlayerData
        {
            Id = player.ID,
            IsAlive = player.IsAlive
        };
        #endregion
    }
}
