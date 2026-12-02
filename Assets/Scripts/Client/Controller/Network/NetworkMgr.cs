using Mirror;
using SparkAge.Config;
using SparkAge.Core;
using SparkAge.Core.Commands;
using SparkAge.Server;
using SparkAge.Protocol;
using SparkAge.View.UI;
using System;
using System.Collections.Generic;
using UnityEngine.SceneManagement;
using static SparkAge.Controller.GameController;

namespace SparkAge.Controller.Network
{
    public class NetworkMgr : NetworkManager
    {
        public static NetworkMgr Instance { get; private set; }

        //连接状态相关事件
        public event Action Connected;
        public event Action Disconnected;
        public event Action<string> ConnectFailed;

        //房间界面内容
        int[] slotConns = new int[ConfigIds.MaxPlayers];
        SlotData[] slots = new SlotData[ConfigIds.MaxPlayers];
        public SlotData[] Slots => slots;
        int mapId;
        public int MapId => mapId;
        int mapSeed;
        public int MapSeed => mapSeed;
        int myPlayerId;
        public int MyPlayerId => myPlayerId;

        //UI 管理器：由 Main 在启动时注入，不再使用全局单例
        public UIManager UI { get; private set; }
        public void SetUI(UIManager ui) => UI = ui;

        //指令序号：本地自增用于去重，服务端记录每个玩家最后接受的序号
        int localSeq;
        readonly Dictionary<int, int> lastSeqByPlayer = new Dictionary<int, int>();

        /// <summary>连接 → 槽位 → 玩家 Id；找不到返回 0（绝不直接索引，避免 -1 越界）</summary>
        int PlayerIdOf(NetworkConnectionToClient conn)
        {
            if (conn == null)
                return 0;

            int idx = Array.FindIndex(slotConns, id => id == conn.connectionId);
            if (idx < 0 || idx >= slots.Length)
                return 0;

            return slots[idx].PlayerId;
        }
        //UI事件
        public event Action<SlotData[]> RoomUpdateEvent;
        //GameController接口
        INetworkInput networkInput;
        public void SetNetworkInput(INetworkInput networkInput) => this.networkInput = networkInput;
        //游戏初始化信息
        bool isFirst = true;
        GameUpdateMsg gameInitMsg;

        public override void Awake()
        {
            base.Awake();
            Instance = this;

            //初始化slots和slotConns
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i].PlayerId = i + 1;
                slots[i].Reset();
                slotConns[i] = -1;
            }
            //初始化map
            mapId = 0;
        }
        public override void OnDestroy()
        {
            if (Instance == this)
                Instance = null;

            base.OnDestroy();
        }

        #region 一、消息注册与消息处理

        #region 1 服务端侧
        public override void OnStartServer()
        {
            base.OnStartServer();
            //注册处理器
            NetworkServer.ReplaceHandler<PlayerNameMsg>(OnPlayerNameMsg);
            NetworkServer.ReplaceHandler<PlayerReadyMsg>(OnPlayerReadyMsg);
            NetworkServer.ReplaceHandler<PlayerCharacterMsg>(OnPlayerCharacterMsg);
            NetworkServer.ReplaceHandler<SelMapMsg>(OnSelMapMsg);

            NetworkServer.ReplaceHandler<CommandMsg>(OnCommandMsg);
            NetworkServer.ReplaceHandler<GameReadyMsg>(OnGameReadyMsg);
        }
        //联机房间消息处理器
        void OnPlayerNameMsg(NetworkConnectionToClient conn, PlayerNameMsg msg)
        {
            int idx = 0;
            while (idx < slots.Length && slotConns[idx] >= 0) idx++;
            if (idx >= slots.Length) return;
            //分配槽位
            slots[idx].Assign(msg.Name);
            slotConns[idx] = conn.connectionId;
            //单发给客户端Id信息
            conn.Send(new PlayerIdMsg { PlayerId = slots[idx].PlayerId });
            //广播槽位信息
            NetworkServer.SendToAll(new RoomStateMsg { slots = slots });
        }
        /// <summary>人类槽位是否全部就绪；空位由 AI 接管，恒为已准备</summary>
        bool AllHumansReady()
        {
            for (int i = 0; i < slots.Length; i++)
            {
                if (!slots[i].isAI && !slots[i].Ready)
                    return false;
            }
            return true;
        }

        void OnPlayerReadyMsg(NetworkConnectionToClient conn, PlayerReadyMsg msg)
        {
            for (int i = 0; i < slotConns.Length; i++)
            {
                if (slotConns[i] == conn.connectionId)
                {
                    slots[i].Ready = msg.Ready;
                    break;
                }
            }
            NetworkServer.SendToAll(new RoomStateMsg { slots = slots });

            // 开局条件：所有"人类"槽位都点了准备；AI 槽位恒为已准备，不参与等待
            if (AllHumansReady())
            {
                //此处将随机选择转化成确定选择
                ResolveRandomCharacters();
                ResolveRandomMapSeed();
                NetworkServer.SendToAll(new StartGameMsg { AllReady = true, Slots = slots, MapId = mapId, MapSeed = mapSeed });
            }
        }
        void OnPlayerCharacterMsg(NetworkConnectionToClient conn, PlayerCharacterMsg msg)
        {
            bool isLock = false;
            for (int j = 0; j < slots.Length; j++)
            {
                if (slots[j].CharacterId == msg.CharacterId && msg.CharacterId != 0)
                {
                    isLock = true;
                }
            }
            if (!isLock)
            {
                for (int i = 0; i < slotConns.Length; i++)
                {
                    if (slotConns[i] == conn.connectionId)
                    {
                        slots[i].CharacterId = msg.CharacterId;
                        break;
                    }
                }
            }
            NetworkServer.SendToAll(new RoomStateMsg { slots = slots });
        }
        void OnSelMapMsg(NetworkConnectionToClient conn, SelMapMsg msg)
        {
            mapId = msg.mapId;
            NetworkServer.SendToAll(new GameMapMsg { mapId = mapId });
        }
        //游戏局内消息处理器
        void OnGameReadyMsg(NetworkConnectionToClient conn, GameReadyMsg msg)
        {
            conn.Send(gameInitMsg);
        }
        void OnCommandMsg(NetworkConnectionToClient conn, CommandMsg msg)
        {
            // 1) 身份只认连接：消息里没有 PlayerId，也绝不采信客户端自称
            int playerId = PlayerIdOf(conn);
            if (playerId == 0)
                return;

            // 2) 对局校验：来自另一局的包直接丢弃
            if (msg.MatchId != 0 && msg.MatchId != mapSeed)
                return;

            // 3) 去重：同一玩家重复或过期的序号直接丢弃（幂等）
            if (msg.Seq != 0)
            {
                if (lastSeqByPlayer.TryGetValue(playerId, out int last) && msg.Seq <= last)
                    return;

                lastSeqByPlayer[playerId] = msg.Seq;
            }

            Command command = ToCommand(msg, playerId);
            if (command == null)
                return;

            command.MatchId = mapSeed;
            command.Turn = msg.Turn;

            ExecuteAndBroadcast(command, conn);
        }

        System.Random r = new System.Random();
        public void ExecuteAndBroadcast(Command order, NetworkConnectionToClient requester = null)
        {
            if (order == null)
                return;

            // 网络来源以连接身份为准；AI 等进程内来源沿用调用方给定的身份
            if (requester != null)
                order.PlayerId = PlayerIdOf(requester);

            ExecuteResult result = networkInput.ExecuteOrder(order);

            if (result.Type == ExecuteResultType.Tip)
            {
                if (requester != null)
                    requester.Send(result.Tip);

                return;
            }

            NetworkServer.SendToAll(result.GameUpdateMsg);

            // 主机自己不会处理自己的广播（OnGameUpdateMsg 里已 return），
            // 所以本地表现要在广播之后单独补一次。
            networkInput?.PresentLocal(result.GameUpdateMsg);
        }
        private void ResolveRandomCharacters()
        {
            Queue<int> randomSlots = new();
            List<int> canSelCharacters = new();
            foreach(var cfg in ConfigMgr.Instance.characterCfgs)
            {
                if(cfg.Id == 0) continue;
                canSelCharacters.Add(cfg.Id);
            }

            for (int i = 0; i < slots.Length; i++) 
            {
                if (slots[i].CharacterId == 0)
                    randomSlots.Enqueue(i);
                else
                    canSelCharacters.Remove(slots[i].CharacterId);
            }

            while (randomSlots.Count > 0)
            {
                int curSlotIdx = randomSlots.Dequeue();
                int characterIdx = r.Next(canSelCharacters.Count);
                slots[curSlotIdx].CharacterId = canSelCharacters[characterIdx];
                canSelCharacters.RemoveAt(characterIdx);
            }
        }
        private void ResolveRandomMapSeed()
        {
            mapSeed = r.Next(10000);
        }
        #endregion

        #region 2 客户端侧
        public override void OnStartClient()
        {
            base.OnStartClient();
            NetworkClient.ReplaceHandler<PlayerIdMsg>(OnPlayerIdMsg);
            NetworkClient.ReplaceHandler<RoomStateMsg>(OnRoomStateMsg);
            NetworkClient.ReplaceHandler<StartGameMsg>(OnStartGameMsg);
            NetworkClient.ReplaceHandler<GameMapMsg>(OnGameMapMsg);

            NetworkClient.ReplaceHandler<TipMsg>(OnTipMsg);
            NetworkClient.ReplaceHandler<GameUpdateMsg>(OnGameUpdateMsg);
        }
        //联机房间消息处理器
        void OnPlayerIdMsg(PlayerIdMsg msg)
        {
            //本地记录玩家Id
            myPlayerId = msg.PlayerId;
            UI.ShowPanel<RoomPanel>();
        }
        void OnRoomStateMsg(RoomStateMsg msg)
        {
            slots = msg.slots;
            //更新房间UI状态
            RoomUpdateEvent?.Invoke(msg.slots);
        }
        void OnGameMapMsg(GameMapMsg msg)
        {
            //修改UI，并存到本地
            mapId = msg.mapId;

        }
        void OnStartGameMsg(StartGameMsg msg)
        {
            print("开始游戏");
            //存储来自服务端的槽位和地图数据
            slots = msg.Slots;
            mapId = msg.MapId;
            mapSeed = msg.MapSeed;
            //隐藏UI
            UI.HidePanel<RoomPanel>();
            UI.HidePanel<BeginPanel>();
            //切换场景
            SceneManager.LoadSceneAsync("GameScene");
        }
        //游戏局内消息处理器
        void OnTipMsg(TipMsg msg)
        {
            networkInput.ApplyTip(msg);
        }
        void OnGameUpdateMsg(GameUpdateMsg msg)
        {
            if (NetworkServer.active) return;
            if (isFirst)
            {
                networkInput.InitClientWorldState(msg);
                isFirst = false;
                return;
            }
            networkInput.ApplyGameUpdate(msg);
        }

        #endregion

        #endregion

        #region 二、连接状态相关
        //处理服务端侧断连逻辑
        public override void OnServerDisconnect(NetworkConnectionToClient conn)
        {
            base.OnServerDisconnect(conn);
            for (int i = 0; i < slotConns.Length; i++)
            {
                if (slotConns[i] == conn.connectionId)
                { 
                    slotConns[i] = -1;
                    slots[i].Reset();
                    break;
                }
            }
            NetworkServer.SendToAll(new RoomStateMsg { slots = slots });
        }
        //处理客户端侧连接逻辑
        public override void OnClientConnect()
        {
            base.OnClientConnect();
            NetworkClient.Send(new PlayerNameMsg() { Name = LocalPlayerProfile.NickName });
            Connected?.Invoke();
        }
        //处理客户端侧断连逻辑
        public override void OnClientDisconnect()
        {
            base.OnClientDisconnect();
            Disconnected?.Invoke();
        }
        public override void OnClientError(TransportError error, string reason)
        {
            base.OnClientError(error, reason);
            ConnectFailed?.Invoke(reason);
        }
        #endregion

        #region 三、提供给UI的方法
        public void LeaveRoom()
        {
            if (mode == NetworkManagerMode.Host)
                StopHost();
            else if (mode == NetworkManagerMode.ClientOnly)
                StopClient();
        }
        public void PlayerIsReady(bool ready)
        {
            //向服务端发送准备信息
            NetworkClient.Send(new PlayerReadyMsg() { Ready = ready });
        }
        public void SetCharacter(int idx)
        {
            //向服务端发送取消准备信息
            NetworkClient.Send(new PlayerCharacterMsg() { CharacterId = idx });
        }
        public void SetMap(int idx)
        {
            if (mode == NetworkManagerMode.Host)
                NetworkClient.Send<SelMapMsg>(new SelMapMsg() { mapId = idx });
        }
        #endregion

        #region 四、Command翻译器+提供给GameController的方法
        CommandMsg ToMsg(Command command) => CommandSerializer.ToMsg(command);

        Command ToCommand(CommandMsg msg, int playerId) => CommandSerializer.ToCommand(msg, playerId);

        public void SetGameInitMsg(GameUpdateMsg msg)
        {
            gameInitMsg = msg;
        }
        public void SendCommand(Command command)
        {
            if (command == null)
                return;

            command.MatchId = mapSeed;
            command.Seq = ++localSeq;

            NetworkClient.Send(ToMsg(command));
        }
        public void SendGameReady()
        {
            NetworkClient.Send(new GameReadyMsg { });
        }
        public void ResetForNewSession()
        {
            if (mode == NetworkManagerMode.Host)
                StopHost();
            else if (mode == NetworkManagerMode.ClientOnly)
                StopClient();

            localSeq = 0;
            lastSeqByPlayer.Clear();

            for (int i = 0; i < slots.Length; i++)
            {
                slots[i].PlayerId = i + 1;
                slots[i].Reset();
                slotConns[i] = -1;
            }

            myPlayerId = 0;
            mapId = 0;
            isFirst = true;
            gameInitMsg = default;
            networkInput = null;
        }
        #endregion
    }
};
