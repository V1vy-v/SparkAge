using SparkAge.Core.Cities;
using SparkAge.Core.Hex;
using SparkAge.Core.Map;
using SparkAge.Core.Players;
using SparkAge.Core.Save;
using SparkAge.Core.Units;
using System.Collections.Generic;
using CharacterInfo = SparkAge.Core.StaticInfos.CharacterInfo;

namespace SparkAge.Core
{
    /// <summary>
    /// 存档相关：把世界状态读成快照 / 用快照重建世界。
    /// 只碰 Core 自己的数据，不依赖网络与引擎。
    /// </summary>
    public partial class GameState
    {
        /// <summary>把当前世界读成快照（纯读，不改变任何状态）</summary>
        public GameSnapshot Capture()
        {
            var snapshot = new GameSnapshot
            {
                MatchId = gameInfo?.MapInfo?.Id ?? 0,
                TurnNumber = turnNumber,
                CurrentPlayer = currentPlayer,
                NextUnitId = nxtUnitID,
                NextCityId = nxtCityID,
                IsGameOver = IsGameOver,
                WinnerId = WinnerId,
                MapWidth = map.Width,
                MapHeight = map.Height,
                MapSeed = MapSeed,
            };

            foreach (var pair in map.Tiles)
            {
                snapshot.Tiles.Add(new TileSnapshot
                {
                    X = pair.Key.Q,
                    Y = pair.Key.R,
                    Type = (int)pair.Value.Type
                });
            }

            foreach (var player in Players)
            {
                snapshot.Players.Add(new PlayerSnapshot
                {
                    Id = player.ID,
                    Name = player.Name,
                    CharacterId = player.CharacterInfo != null ? player.CharacterInfo.Id : 0,
                    IsAi = player.IsAi,
                    IsAlive = player.IsAlive
                });
            }

            foreach (var unit in units)
            {
                snapshot.Units.Add(new UnitSnapshot
                {
                    Id = unit.ID,
                    Owner = unit.Owner,
                    X = unit.Position.Q,
                    Y = unit.Position.R,
                    Type = (int)unit.Type,
                    Hp = unit.Hp,
                    MaxHp = unit.MaxHp,
                    MovementLeft = unit.MovementLeft
                });
            }

            foreach (var city in cities)
            {
                snapshot.Cities.Add(new CitySnapshot
                {
                    Id = city.ID,
                    Owner = city.Owner,
                    Name = city.Name,
                    X = city.Position.Q,
                    Y = city.Position.R,
                    Hp = city.Hp,
                    MaxHp = city.MaxHp,
                    Production = city.Production
                });
            }

            return snapshot;
        }

        /// <summary>
        /// 用快照重建世界：先清空，再按快照整体还原（不做合并）。
        /// 返回失败原因；成功返回 null。
        /// </summary>
        public string Restore(GameSnapshot snapshot)
        {
            if (snapshot == null)
                return "快照为空";

            if (snapshot.SchemaVersion > GameSnapshot.CurrentSchemaVersion)
                return $"存档版本 {snapshot.SchemaVersion} 高于当前支持的 {GameSnapshot.CurrentSchemaVersion}";

            if (snapshot.MapWidth <= 0 || snapshot.MapHeight <= 0)
                return "快照里的地图尺寸非法";

            //地图
            var restoredMap = new MapData(snapshot.MapWidth, snapshot.MapHeight);
            foreach (var tile in snapshot.Tiles)
            {
                var coord = new HexCoord(tile.X, tile.Y);
                if (restoredMap.Tiles.TryGetValue(coord, out TileData data))
                    data.Type = (TerrainType)tile.Type;
            }

            map = restoredMap;
            MapSeed = snapshot.MapSeed;

            //实体表
            Players = new List<PlayerState>();
            units = new List<Unit>(snapshot.Units.Count);
            cities = new List<City>(snapshot.Cities.Count);

            playerById.Clear();
            unitById.Clear();
            cityById.Clear();

            foreach (var player in snapshot.Players)
            {
                CharacterInfo info = null;
                if (staticInfo != null)
                    staticInfo.CharacterInfos.TryGetValue(player.CharacterId, out info);

                if (info == null)
                    return $"存档引用了不存在的角色 id={player.CharacterId}";

                AddPlayer(new PlayerState(player.Id, player.Name, info, player.IsAi, player.IsAlive));
            }

            foreach (var unit in snapshot.Units)
            {
                var type = (UnitType)unit.Type;
                if (staticInfo == null || !staticInfo.UnitInfos.ContainsKey(type))
                    return $"存档引用了不存在的单位类型 id={unit.Type}";

                var info = GetUnitInfo(type);
                var restored = new Unit(unit.Id, unit.Owner, new HexCoord(unit.X, unit.Y), info)
                {
                    Hp = unit.Hp,
                    // 上限优先用存档里的值：客户端配置若与主机不同，靠配置算会显示成 8/10
                    MaxHp = unit.MaxHp > 0 ? unit.MaxHp : info.Hp,
                    MovementLeft = unit.MovementLeft
                };

                AddUnit(restored);
            }

            foreach (var city in snapshot.Cities)
            {
                var restored = new City(city.Id, city.Owner, city.Name, new HexCoord(city.X, city.Y), GetCityInfo(ConfigIds.DefaultCity))
                {
                    Hp = city.Hp,
                    Production = city.Production
                };

                RefreshCityCharacterStats(restored);

                // 角色加成会重算上限，存档里的值才是主机看到的真实上限
                if (city.MaxHp > 0)
                    restored.MaxHp = city.MaxHp;

                AddCity(restored);
            }

            //计数与流程
            turnNumber = snapshot.TurnNumber;
            currentPlayer = snapshot.CurrentPlayer;
            nxtUnitID = snapshot.NextUnitId;
            nxtCityID = snapshot.NextCityId;
            IsGameOver = snapshot.IsGameOver;
            WinnerId = snapshot.WinnerId;

            deadUnits.Clear();
            return null;
        }
    }
}
