using Mirror;
using SparkAge.Core.Hex;
using SparkAge.Core.Units;
using System.Collections.Generic;

namespace SparkAge.Protocol
{
    #region 一、联机房间消息
    //客户端->服务端
    public struct PlayerNameMsg : NetworkMessage
    {
        public string Name;
        /// <summary>会话令牌：断线重连时用它找回原来的槽位</summary>
        public string Token;
        /// <summary>客户端协议版本，服务端据此判断能否通信</summary>
        public int ProtocolVersion;
    }

    /// <summary>服务端 -> 客户端：协议版本不兼容，连接会被断开</summary>
    public struct ProtocolMismatchMsg : NetworkMessage
    {
        public int ServerVersion;
        public string Message;
    }
    public struct PlayerReadyMsg : NetworkMessage { public bool Ready; }
    public struct PlayerCharacterMsg : NetworkMessage { public int CharacterId; }
    public struct SelMapMsg : NetworkMessage { public int mapId; }
    //服务端->客户端
    public struct PlayerIdMsg : NetworkMessage
    {
        public int PlayerId;
        /// <summary>true 表示这是断线重连，客户端应直接回到对局而不是进房间</summary>
        public bool Reconnecting;
    }
    //服务端->所有
    public struct RoomStateMsg : NetworkMessage { public SlotData[] slots; }
    public struct GameMapMsg : NetworkMessage { public int mapId; }
    public struct StartGameMsg : NetworkMessage
    {
        public bool AllReady;
        public SlotData[] Slots;
        public int MapId;
        public int MapSeed;
        /// <summary>读档房间：整局存档快照（JSON）；新开局时为空</summary>
        public string SnapshotJson;
    }
    public struct SlotData
    {
        public int PlayerId;
        public string Name;
        public int CharacterId;
        public bool Ready;
        public bool isAI;
        /// <summary>读档房间：槽位信息来自存档，玩家不能改名/改角色</summary>
        public bool Locked;
        //为人类玩家分配
        public void Assign(string name)
        {
            Name = name;
            CharacterId = 0;
            Ready = false;
            isAI = false;
            Locked = false;
        }
        //重置槽位为空位：空位由 AI 接管，视为已准备
        public void Reset()
        {
            Name = "AI";
            CharacterId = 0;
            Ready = true;
            isAI = true;
            Locked = false;
        }
    }
    #endregion

    #region 二、游戏局内消息
    //客户端->服务端
    public enum CommandType
    {
        Invalid = 0,
        MoveUnit,
        AttackUnit,
        AttackCity,
        BuildUnit,
        FoundCity,
        EndPhase
    }
    /// <summary>
    /// 客户端提交的指令。注意：消息里**不带 PlayerId**，
    /// 发起者身份由服务端根据网络连接反查，客户端自称的身份一律忽略。
    /// </summary>
    public struct CommandMsg : NetworkMessage
    {
        //必填
        public CommandType Type;
        public int MatchId;
        public int Turn;
        public int Seq;
        //根据类型填
        public int AggressiveUnitID;
        public int AggressiveCityID;
        public int PassiveUnitID;
        public int PassiveCityID;
        public int PassiveUnitType;
        public HexCoord Target;
    }
    public struct GameReadyMsg: NetworkMessage
    {

    }
    //服务端->客户端
    public struct TipMsg : NetworkMessage
    {
        public string Tip;
    }
    //服务端->所有：暂停状态（只有主机能发起）
    public struct PauseMsg : NetworkMessage
    {
        public bool IsPaused;
    }
    //服务端->所有：全量快照（读档 / 断线重连共用）
    public struct SnapshotMsg : NetworkMessage
    {
        /// <summary>JSON 化的 GameSnapshot，避免 Protocol 直接依赖存档类的字段</summary>
        public string Payload;
        /// <summary>本条快照对应的最后指令序号，重连时据此续传</summary>
        public int LastAppliedSeq;
    }
    //服务端->所有
    public struct GameUpdateMsg : NetworkMessage
    {
        public bool IsGameOver;
        public int WinnerId;
        public GameStateDeltaMsg Delta;
        public HintMsg Hint;
    }

    //游戏状态变化
    public struct GameStateDeltaMsg
    {
        public int turnNumber;
        public int curPlayer;
        public List<UnitData> UnitDatas;
        public List<CityData> CityDatas;
        public List<PlayerData> PlayerDatas;
    }
    public struct UnitData
    {
        public int Id;
        public int Owner;
        public UnitType Type;
        public HexCoord Position;
        public int Hp;
        public int MovementLeft;
        public bool IsDead;
    }
    public struct CityData
    {
        public int Id;
        public int Owner;
        public string Name;
        public HexCoord Position;
        public int Production;
        public int Hp;
    }
    public struct PlayerData
    {
        public int Id;
        public bool IsAlive;
    }
    //动画消息
    public enum HintType
    {
        NoHint,
        InitialGameUpdate,
        BuildUnit,
        FoundCity,
        MoveUnit,
        AttackUnit,
        AttackCity,
        EndPhase
    }
    public struct HintMsg
    {
        public HintType Type;
        public List<int> InitialUnits;
        public UnitHintData UnitHintData;
        public CityHintData CityHintData;
    }
    public struct UnitHintData
    {
        public int UnitId;
        public List<HexCoord> Path;
        public int TargetUnitId;
        public int TargetCityId;
        public bool CanEnter;
        public bool AttackerIsDead;
        public bool DefenderIsDead;
        public bool CityIsCaptured;
        public List<int> DeadUnitIds;
    }
    public struct CityHintData
    {
        public int CityId;
        public int UnitId;
    }
    #endregion
}
