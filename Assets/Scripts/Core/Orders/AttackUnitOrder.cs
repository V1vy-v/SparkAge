using SparkAge.Core.Hex;
using SparkAge.Core.Units;

namespace SparkAge.Core.Orders
{
    public class AttackUnitOrder : BaseOrder
    {
        public int AttackerID;
        public int DefenderID;

        public AttackUnitOrder(int id, int attackerID, int defenderID)
        {
            PlayerId = id;
            AttackerID = attackerID;
            DefenderID = defenderID;
        }
    }
}
