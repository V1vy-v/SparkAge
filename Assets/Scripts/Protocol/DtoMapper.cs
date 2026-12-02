using SparkAge.Core.Cities;
using SparkAge.Core.Players;
using SparkAge.Core.Units;

namespace SparkAge.Protocol
{
    /// <summary>
    /// Core 实体 → 线上 DTO 的唯一映射点。
    /// 服务端只负责"什么时候发"，字段怎么翻译统一放这里。
    /// </summary>
    public static class DtoMapper
    {
        public static UnitData ToData(Unit unit) => new UnitData
        {
            Id = unit.ID,
            Owner = unit.Owner,
            Type = unit.Type,
            Position = unit.Position,
            Hp = unit.Hp,
            MovementLeft = unit.MovementLeft,
            IsDead = unit.IsDead
        };

        public static CityData ToData(City city) => new CityData
        {
            Id = city.ID,
            Owner = city.Owner,
            Name = city.Name,
            Position = city.Position,
            Production = city.Production,
            Hp = city.Hp,
        };

        public static PlayerData ToData(PlayerState player) => new PlayerData
        {
            Id = player.ID,
            IsAlive = player.IsAlive
        };
    }
}
