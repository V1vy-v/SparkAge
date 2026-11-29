namespace SparkAge.Core.Commands
{
    /// <summary>用移民建城</summary>
    public class FoundCityCommand : Command
    {
        public int UnitID;

        public FoundCityCommand(int playerId, int unitId) : base(playerId)
        {
            UnitID = unitId;
        }
    }
}
