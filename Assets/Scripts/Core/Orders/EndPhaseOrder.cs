using SparkAge.Core.Hex;
using SparkAge.Core.Units;

namespace SparkAge.Core.Orders
{
    public class EndPhaseOrder : BaseOrder
    {
        public EndPhaseOrder(int id)
        {
            PlayerId = id;

        }
    }
}
