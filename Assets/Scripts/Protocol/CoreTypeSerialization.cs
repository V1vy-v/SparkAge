using Mirror;
using SparkAge.Core.Hex;
using SparkAge.Core.Units;

namespace SparkAge.Protocol
{
    /// <summary>
    /// HexCoord / UnitType 定义在 SparkAge.Core，不被 Mirror 编织，
    /// 这里手工提供读写扩展，避免 Weaver 跨程序集生成失败。
    /// </summary>
    public static class CoreTypeSerialization
    {
        public static void WriteHexCoord(this NetworkWriter writer, HexCoord value)
        {
            writer.WriteInt(value.Q);
            writer.WriteInt(value.R);
        }

        public static HexCoord ReadHexCoord(this NetworkReader reader)
            => new HexCoord(reader.ReadInt(), reader.ReadInt());

        // 必须用 int：UnitType 的取值来自配置 id（Settler = 1001, Warrior = 1002），
        // 用 byte 会被截断成 233 / 234，接收端拿到的是不存在的类型。
        public static void WriteUnitType(this NetworkWriter writer, UnitType value)
            => writer.WriteInt((int)value);

        public static UnitType ReadUnitType(this NetworkReader reader)
            => (UnitType)reader.ReadInt();
    }
}
