using Mirror;
using SparkAge.Core.Commands;
using SparkAge.Core.Units;

namespace SparkAge.Protocol
{
    /// <summary>
    /// Command（内存对象）与 CommandMsg（线上格式）之间唯一的转换点。
    /// 反序列化时**必须**传入服务端认定的 playerId，绝不使用消息里的任何身份信息。
    /// </summary>
    public static class CommandSerializer
    {
        public static CommandMsg ToMsg(Command cmd)
        {
            if (cmd == null)
                return new CommandMsg { Type = CommandType.Invalid };

            CommandMsg msg = new CommandMsg
            {
                MatchId = cmd.MatchId,
                Turn = cmd.Turn,
                Seq = cmd.Seq,
            };

            switch (cmd)
            {
                case MoveUnitCommand c:
                    msg.Type = CommandType.MoveUnit;
                    msg.AggressiveUnitID = c.UnitID;
                    msg.Target = c.Target;
                    break;

                case AttackUnitCommand c:
                    msg.Type = CommandType.AttackUnit;
                    msg.AggressiveUnitID = c.AttackerID;
                    msg.PassiveUnitID = c.DefenderID;
                    break;

                case AttackCityCommand c:
                    msg.Type = CommandType.AttackCity;
                    msg.AggressiveUnitID = c.AttackerID;
                    msg.PassiveCityID = c.CityID;
                    break;

                case FoundCityCommand c:
                    msg.Type = CommandType.FoundCity;
                    msg.AggressiveUnitID = c.UnitID;
                    break;

                case BuildUnitCommand c:
                    msg.Type = CommandType.BuildUnit;
                    msg.AggressiveCityID = c.CityID;
                    msg.PassiveUnitType = (int)c.Type;
                    break;

                case EndPhaseCommand:
                    msg.Type = CommandType.EndPhase;
                    break;

                default:
                    msg.Type = CommandType.Invalid;
                    break;
            }

            return msg;
        }

        public static Command ToCommand(CommandMsg msg, int playerId)
        {
            switch (msg.Type)
            {
                case CommandType.MoveUnit:
                    return new MoveUnitCommand(playerId, msg.AggressiveUnitID, msg.Target);

                case CommandType.AttackUnit:
                    return new AttackUnitCommand(playerId, msg.AggressiveUnitID, msg.PassiveUnitID);

                case CommandType.AttackCity:
                    return new AttackCityCommand(playerId, msg.AggressiveUnitID, msg.PassiveCityID);

                case CommandType.FoundCity:
                    return new FoundCityCommand(playerId, msg.AggressiveUnitID);

                case CommandType.BuildUnit:
                    return new BuildUnitCommand(playerId, msg.AggressiveCityID, (UnitType)msg.PassiveUnitType);

                case CommandType.EndPhase:
                    return new EndPhaseCommand(playerId);

                default:
                    return null;
            }
        }
    }
}
