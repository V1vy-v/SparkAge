using SparkAge.Core.Hex;

namespace SparkAge.Core.Commands
{
    /// <summary>把单位移动到目标格</summary>
    public class MoveUnitCommand : Command
    {
        public int UnitID;
        public HexCoord Target;

        public MoveUnitCommand(int playerId, int unitId, HexCoord target) : base(playerId)
        {
            UnitID = unitId;
            Target = target;
        }
    }
}
