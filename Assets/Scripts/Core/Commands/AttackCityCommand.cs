namespace SparkAge.Core.Commands
{
    /// <summary>用单位攻击城市</summary>
    public class AttackCityCommand : Command
    {
        public int AttackerID;
        public int CityID;

        public AttackCityCommand(int playerId, int attackerId, int cityId) : base(playerId)
        {
            AttackerID = attackerId;
            CityID = cityId;
        }
    }
}
