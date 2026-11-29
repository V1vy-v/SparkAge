using SparkAge.Core.Cities;
using SparkAge.Core.Units;

namespace SparkAge.Core.Orders
{
    public class AttackCityOrder : BaseOrder
    {
        public int AttackerID;
        public int CityID;

        public AttackCityOrder(int id, int attackerID, int cityID)
        {
            PlayerId = id;
            AttackerID = attackerID;
            CityID = cityID;
        }
    }
}
