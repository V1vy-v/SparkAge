using SparkAge.Core;
using SparkAge.Core.Cities;
using SparkAge.Core.Commands;
using SparkAge.Core.Hex;
using SparkAge.Core.Players;
using SparkAge.Core.Units;
using SparkAge.Protocol;
using System.Collections.Generic;
using static SparkAge.Core.GameState;

namespace SparkAge.Server
{
    /// <summary>
    /// 服务端指令执行器：只依赖 GameState，不接触 View / UI / 事件中心。
    /// </summary>
    public sealed class CommandExecutor
    {
        readonly GameState state;

        public CommandExecutor(GameState state)
        {
            this.state = state;
        }

        public ExecuteResult Execute(Command order)
        {
            if (order == null)
                return Fail("指令无效");

            // 每条指令独立结算：死亡记录只对本条指令产生的增量有意义
            state.BeginDelta();

            // 调试指令：不受回合/当前玩家限制，只由主机触发
            if (order is DebugEliminateAiCommand debug)
                return TryDebugEliminateAi(debug.PlayerId);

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

            }

            return result;
        }
        /// <summary>
        /// 调试：让所有 AI 出局，城市交给发起者。用于验证结算面板与胜负判定。
        /// </summary>
        private ExecuteResult TryDebugEliminateAi(int playerId)
        {
            List<PlayerState> aiPlayers = new List<PlayerState>();

            foreach (var player in state.AllPlayers)
            {
                if (player.IsAi && player.IsAlive)
                    aiPlayers.Add(player);
            }

            if (aiPlayers.Count == 0)
                return Fail("没有可消灭的 AI 玩家");

            foreach (var ai in aiPlayers)
            {
                foreach (var city in new List<City>(state.AllCities))
                {
                    if (city.Owner == ai.ID)
                        state.TransferCityTo(city, playerId);
                }

                foreach (var unit in new List<Unit>(state.AllUnits))
                {
                    if (unit.Owner == ai.ID)
                        state.MarkDead(unit);
                }

                ai.IsAlive = false;
            }

            state.RefreshGameOverState();

            List<UnitData> unitDatas = new List<UnitData>();
            foreach (var unit in state.AllUnits)
                unitDatas.Add(DtoMapper.ToData(unit));

            List<CityData> cityDatas = new List<CityData>();
            foreach (var city in state.AllCities)
                cityDatas.Add(DtoMapper.ToData(city));

            List<PlayerData> playerDatas = new List<PlayerData>();
            foreach (var player in state.AllPlayers)
                playerDatas.Add(DtoMapper.ToData(player));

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
                    Hint = new HintMsg { Type = HintType.EndPhase }
                }
            };
        }

        private ExecuteResult TryEndPhase()
        {            state.EndPhase();


            //全量更新
            List<UnitData> unitDatas = new List<UnitData>();
            foreach (var unit in state.AllUnits)
                unitDatas.Add(DtoMapper.ToData(unit));
            List<CityData> cityDatas = new List<CityData>();
            foreach (var city in state.AllCities)
                cityDatas.Add(DtoMapper.ToData(city));
            List<PlayerData> playerDatas = new List<PlayerData>();
            foreach (var player in state.AllPlayers)
                playerDatas.Add(DtoMapper.ToData(player));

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

            return new ExecuteResult
            {
                Type = ExecuteResultType.GameUpdate,
                GameUpdateMsg = new GameUpdateMsg
                {
                    Delta = new GameStateDeltaMsg
                    {
                        turnNumber = state.TurnNumber,
                        curPlayer = state.CurrentPlayer,
                        UnitDatas = new List<UnitData> { DtoMapper.ToData(unit) }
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

            return new ExecuteResult
            {
                Type = ExecuteResultType.GameUpdate,
                GameUpdateMsg = new GameUpdateMsg
                {
                    Delta = new GameStateDeltaMsg
                    {
                        turnNumber = state.TurnNumber,
                        curPlayer = state.CurrentPlayer,
                        UnitDatas = new List<UnitData> { DtoMapper.ToData(unit) },
                        CityDatas = new List<CityData> { DtoMapper.ToData(result.City) }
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

            return new ExecuteResult
            {
                Type = ExecuteResultType.GameUpdate,
                GameUpdateMsg = new GameUpdateMsg
                {
                    Delta = new GameStateDeltaMsg
                    {
                        turnNumber = state.TurnNumber,
                        curPlayer = state.CurrentPlayer,
                        UnitDatas = new List<UnitData> { DtoMapper.ToData(result.Unit) },
                        CityDatas = new List<CityData> { DtoMapper.ToData(city) }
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

            return new ExecuteResult
            {
                Type = ExecuteResultType.GameUpdate,
                GameUpdateMsg = new GameUpdateMsg
                {
                    Delta = new GameStateDeltaMsg
                    {
                        turnNumber = state.TurnNumber,
                        curPlayer = state.CurrentPlayer,
                        UnitDatas = new List<UnitData> { DtoMapper.ToData(attacker), DtoMapper.ToData(defender) }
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

            //构建上传消息
            List<UnitData> unitDatas = new List<UnitData>();
            unitDatas.Add(DtoMapper.ToData(attacker));

            List<int> deadUnitIds = new List<int>();

            foreach (var unit in result.DefenderUnits)
            {
                unitDatas.Add(DtoMapper.ToData(unit));
                deadUnitIds.Add(unit.ID);
            }

            List<PlayerData> playerDatas = new List<PlayerData>();
            foreach (var player in state.AllPlayers)
            {
                playerDatas.Add(DtoMapper.ToData(player));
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
                        CityDatas = new List<CityData> { DtoMapper.ToData(city) },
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
            MoveFailReason.NoAccess => "移动失败：不是当前玩家的单位",
            MoveFailReason.InvaildPos => "移动失败：目标格无法停留",
            MoveFailReason.Unreachable => "移动失败：移动力不足",
            MoveFailReason.NoPath => "移动失败：无法到达目标",
            _ => "移动失败"
        };
        private static string GetFoundCityFailTip(FoundCityFailReason reason) => reason switch
        {
            FoundCityFailReason.NoAccess => "建城失败：不是当前玩家的单位",
            FoundCityFailReason.NotSettler => "建城失败：只有移民可以建城",
            FoundCityFailReason.Unbuildable => "建城失败：该地块不可建城",
            FoundCityFailReason.OccupiedByUnit => "建城失败：该地块已有单位",
            FoundCityFailReason.OccupiedByCity => "建城失败：该地块已属于城市",
            _ => "建城失败"
        };
        private static string GetBuildUnitFailTip(BuildUnitFailReason reason) => reason switch
        {
            BuildUnitFailReason.NoAccess => "建造失败：不是当前玩家的城市",
            BuildUnitFailReason.NotEnoughProduction => "建造失败：生产力不足",
            BuildUnitFailReason.NoUnitSpawnNear => "建造失败：城市周围没有可用地块",
            _ => "建造失败"
        };
        private static string GetAttackUnitFailTip(AttackUnitFailReason reason) => reason switch
        {
            AttackUnitFailReason.NoAccess => "攻击失败：不是当前玩家的单位",
            AttackUnitFailReason.IsSameOwner => "攻击失败：不能攻击己方单位",
            AttackUnitFailReason.IsSettler => "攻击失败：移民不能攻击",
            AttackUnitFailReason.Unreachable => "攻击失败：目标不在攻击范围内",
            _ => "攻击失败"
        };
        private static string GetAttackCityFailTip(AttackCityFailReason reason) => reason switch
        {
            AttackCityFailReason.NoAccess => "攻击失败：不是当前玩家的单位",
            AttackCityFailReason.IsSameOwner => "攻击失败：不能攻击己方城市",
            AttackCityFailReason.IsSettler => "攻击失败：移民不能攻击",
            AttackCityFailReason.Unreachable => "攻击失败：目标城市不在攻击范围内",
            _ => "攻击失败"
        };
    }
}