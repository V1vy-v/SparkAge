using SparkAge.Core.Cities;
using SparkAge.Core.Hex;
using SparkAge.Core.Units;
using System.Collections.Generic;

namespace SparkAge.Core.Rules
{
    /// <summary>
    /// 棋盘类规则：能否经过/驻留、可到达范围、出生点搜索。
    /// 全部是只读查询，不修改任何状态；需要写入的行动逻辑仍由 GameState 负责。
    /// </summary>
    public static class BoardRules
    {
        /// <summary>能否经过该格（敌方单位/城市阻挡，友方可以穿过）</summary>
        public static bool CanPass(GameState state, HexCoord hex, Unit mover)
            => state.Map.IsInMap(hex)
            && state.Map.Tiles[hex].Walkable
            && !(state.GetUnitAt(hex) is Unit u && u.Owner != mover.Owner)
            && !(state.GetCityAt(hex) is City c && c.Owner != mover.Owner);

        /// <summary>能否停在该格（不能与任何单位重叠，敌方城市不可入）</summary>
        public static bool CanStand(GameState state, HexCoord hex, Unit mover)
            => state.Map.IsInMap(hex)
            && state.Map.Tiles[hex].Walkable
            && state.GetUnitAt(hex) == null
            && !(state.GetCityAt(hex) is City c && c.Owner != mover.Owner);

        /// <summary>该格是否远离所有城市，可以建城</summary>
        public static bool CanFoundCity(GameState state, HexCoord pos)
        {
            foreach (var city in state.AllCities)
            {
                if (city.Position.DistanceTo(pos) <= city.Radius * 2)
                    return false;
            }
            return true;
        }

        /// <summary>
        /// 扩散算法计算可达格与可攻击格：对接表现层与 AI 的高亮/决策。
        /// 返回的 moveTiles 包含友方单位所在格（可穿过、不可停留）。
        /// </summary>
        public static (HashSet<HexCoord>, HashSet<HexCoord>) GetReachableTiles(GameState state, Unit unit)
        {
            var movementLeftDic = new Dictionary<HexCoord, int>();

            HashSet<HexCoord> moveTiles = new HashSet<HexCoord>();
            HashSet<HexCoord> attackTiles = new HashSet<HexCoord>();

            movementLeftDic[unit.Position] = unit.MovementLeft;
            Queue<HexCoord> queue = new();
            queue.Enqueue(unit.Position);
            while (queue.Count > 0)
            {
                HexCoord curHex = queue.Dequeue();

                for (int i = 0; i < 6; i++)
                {
                    HexCoord newHex = curHex.Neighbor(i);

                    //地形不可达
                    if (!(state.Map.IsInMap(newHex) && state.Map.Tiles[newHex].Walkable))
                        continue;

                    //移动力不足
                    int remaining = movementLeftDic[curHex] - state.Map.Tiles[newHex].MoveCost;
                    if (remaining < 0)
                        continue;

                    //可攻击地块：有敌方单位或敌方城市，不可经过
                    if (state.GetCityAt(newHex) is City c && c.Owner != unit.Owner ||
                        state.GetUnitAt(newHex) is Unit u && u.Owner != unit.Owner)
                    {
                        attackTiles.Add(newHex);
                        continue;
                    }

                    //可到达地块（友军占据的格子可以穿过，但不能停留，因此不进高亮）
                    if (!movementLeftDic.TryGetValue(newHex, out int old) || remaining > old)
                    {
                        movementLeftDic[newHex] = remaining;
                        queue.Enqueue(newHex);

                        if (state.GetUnitAt(newHex) == null)
                            moveTiles.Add(newHex);
                    }
                }
            }
            return (moveTiles, attackTiles);
        }

        /// <summary>城市周围找一个可以放新单位的地块；地图边缘不会越界</summary>
        public static HexCoord? FindUnitSpawnNear(GameState state, HexCoord center)
        {
            if (state.Map.IsInMap(center) && state.Map.Tiles[center].Walkable && state.GetUnitAt(center) == null)
                return center;

            for (int i = 0; i < 6; i++)
            {
                HexCoord point = center.Neighbor(i);

                //地图边缘时邻居会越界，先判断是否在地图内
                if (!state.Map.IsInMap(point))
                    continue;

                if (state.Map.Tiles[point].Walkable && state.GetUnitAt(point) == null)
                    return point;
            }
            return null;
        }

        /// <summary>从某个点开始 BFS 找最近的可行走地块（初始出生点用）</summary>
        public static HexCoord? FindSpawnPoint(GameState state, HexCoord center)
        {
            Queue<HexCoord> queue = new();
            List<HexCoord> visited = new List<HexCoord> { center };
            queue.Enqueue(center);
            while (queue.Count > 0)
            {
                HexCoord curHex = queue.Dequeue();
                if (state.Map.Tiles[curHex].Walkable)
                    return curHex;

                for (int i = 0; i < 6; i++)
                {
                    HexCoord newHex = curHex.Neighbor(i);
                    if (state.Map.IsInMap(newHex) && !visited.Contains(newHex))
                    {
                        queue.Enqueue(newHex);
                        visited.Add(newHex);
                    }
                }
            }
            return null;
        }
    }
}
