using System.Collections.Generic;

namespace SparkAge.Core.Save
{
    /// <summary>
    /// 存档快照：纯数据，不含任何引擎/网络类型。
    /// 读档 = 用快照重建 GameState，不依赖随机数生成器的内部状态。
    /// </summary>
    public class GameSnapshot
    {
        /// <summary>当前存档格式版本；升级格式时必须写迁移函数</summary>
        public const int CurrentSchemaVersion = 2;

        public int SchemaVersion = CurrentSchemaVersion;

        //================ 元信息 =================
        public string SessionId = "";
        public long SavedAtUnix;
        public string HostName = "";

        //================ 对局状态 =================
        public int MatchId;
        public int TurnNumber;
        public int CurrentPlayer;
        public int NextUnitId;
        public int NextCityId;
        public bool IsGameOver;
        public int WinnerId;

        /// <summary>重连用：本条快照应用到的指令序号</summary>
        public int LastAppliedSeq;

        //================ 地图 =================
        public int MapWidth;
        public int MapHeight;
        public int MapSeed;
        public List<TileSnapshot> Tiles = new List<TileSnapshot>();

        //================ 实体 =================
        public List<PlayerSnapshot> Players = new List<PlayerSnapshot>();
        public List<UnitSnapshot> Units = new List<UnitSnapshot>();
        public List<CitySnapshot> Cities = new List<CitySnapshot>();
    }

    public class TileSnapshot
    {
        public int X;
        public int Y;
        public int Type;
    }

    public class PlayerSnapshot
    {
        public int Id;
        public string Name = "";
        public int CharacterId;
        public bool IsAi;
        public bool IsAlive;
    }

    public class UnitSnapshot
    {
        public int Id;
        public int Owner;
        public int X;
        public int Y;
        public int Type;
        public int Hp;
        /// <summary>血量上限。旧存档没有这个字段（为 0），恢复时回退到配置值</summary>
        public int MaxHp;
        public int MovementLeft;
    }

    public class CitySnapshot
    {
        public int Id;
        public int Owner;
        public string Name = "";
        public int X;
        public int Y;
        public int Hp;
        /// <summary>血量上限。旧存档为 0，恢复时回退到配置值</summary>
        public int MaxHp;
        public int Production;
    }
}
