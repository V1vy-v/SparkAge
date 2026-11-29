using SparkAge.Core.Cities;
using SparkAge.Core.Units;

namespace SparkAge.Core.Orders
{
    public class BuildUnitOrder : BaseOrder
    {
        public int CityID;
        public UnitType Type;

        public BuildUnitOrder(int id, int cityID, UnitType type)
        {
            PlayerId = id;
            CityID = cityID;
            Type = type;
        }
    }
}
