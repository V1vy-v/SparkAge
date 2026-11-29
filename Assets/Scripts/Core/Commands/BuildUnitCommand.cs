using SparkAge.Core.Units;

namespace SparkAge.Core.Commands
{
    /// <summary>在城市里建造单位</summary>
    public class BuildUnitCommand : Command
    {
        public int CityID;
        public UnitType Type;

        public BuildUnitCommand(int playerId, int cityId, UnitType type) : base(playerId)
        {
            CityID = cityId;
            Type = type;
        }
    }
}
