using SparkAge.Core;
using SparkAge.Core.Cities;
using SparkAge.Core.Players;
using SparkAge.Core.Units;
using System.Collections.Generic;

namespace SparkAge.Protocol
{
    /// <summary>
    /// 把服务端下发的状态增量写入本地 GameState 副本。
    /// 这里是 Core（纯状态）与 Protocol（线上格式）之间唯一的桥：Core 不认识任何消息类型。
    /// </summary>
    public static class WorldSync
    {
        /// <summary>
        /// 应用增量。返回 null 表示完全成功；否则返回一条人类可读的问题描述（调用方负责打日志）。
        /// 网络数据一律按"不可信"处理：脏字段跳过而不是抛异常。
        /// </summary>
        public static string Apply(GameState state, GameStateDeltaMsg msg)
        {
            if (state == null)
                return null;

            state.BeginDelta();
            state.SetTurnState(msg.turnNumber, msg.curPlayer);

            string warning = ApplyUnits(state, msg.UnitDatas);

            ApplyCities(state, msg.CityDatas);
            ApplyPlayers(state, msg.PlayerDatas);

            return warning;
        }

        private static string ApplyUnits(GameState state, List<UnitData> datas)
        {
            if (datas == null)
                return null;

            string warning = null;

            foreach (var data in datas)
            {
                Unit unit = state.TryGetUnit(data.Id);

                if (unit == null)
                {
                    // 已经移除过的单位（重复包）直接跳过，保证幂等
                    if (data.IsDead)
                        continue;

                    if (!state.HasUnitInfo(data.Type))
                    {
                        warning = $"未知单位类型 {(int)data.Type}（id={data.Id} owner={data.Owner} hp={data.Hp} pos=({data.Position.Q},{data.Position.R})），已跳过";
                        continue;
                    }

                    unit = state.CreateUnit(data.Id, data.Owner, data.Position, data.Type);

                    if (unit == null)
                        continue;
                }

                unit.Owner = data.Owner;
                unit.Position = data.Position;
                unit.Hp = data.Hp;
                unit.MovementLeft = data.MovementLeft;

                if (data.IsDead)
                    state.MarkDead(unit);
                else
                    unit.IsDead = false;
            }

            return warning;
        }

        private static void ApplyCities(GameState state, List<CityData> datas)
        {
            if (datas == null)
                return;

            foreach (var data in datas)
            {
                City city = state.TryGetCity(data.Id);
                if (city == null)
                    city = state.CreateCity(data.Id, data.Owner, data.Name, data.Position);

                city.Owner = data.Owner;
                city.Position = data.Position;
                city.Hp = data.Hp;
                city.Production = data.Production;
            }
        }

        private static void ApplyPlayers(GameState state, List<PlayerData> datas)
        {
            if (datas == null)
                return;

            foreach (var data in datas)
            {
                PlayerState player = state.TryGetPlayer(data.Id);
                if (player != null)
                    player.IsAlive = data.IsAlive;
            }
        }
    }
}
