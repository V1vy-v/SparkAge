using SparkAge.Core.Hex;
using SparkAge.Core.Units;

namespace SparkAge.Core.Orders
{
    public class FoundCityOrder : BaseOrder
    {
        public int UnitID;

        public FoundCityOrder(int id, int unitID)
        {
            PlayerId = id;
            UnitID = unitID;
        }
    }
}
