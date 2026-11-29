using SparkAge.Core.Hex;
using SparkAge.Core.Units;

namespace SparkAge.Core.Orders
{
    public class MoveUnitOrder : BaseOrder
    {
        public int UnitID;
        public HexCoord Target;

        public MoveUnitOrder(int id, int unitID, HexCoord target)
        {
            PlayerId = id;
            UnitID = unitID;
            Target = target;
        }
    }
}
