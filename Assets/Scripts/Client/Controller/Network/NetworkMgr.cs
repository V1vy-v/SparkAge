using Mirror;
using SparkAge.Config;
using SparkAge.Core;
using SparkAge.Core.Commands;
using SparkAge.Core.Save;
using Newtonsoft.Json;
using SparkAge.Server;
using SparkAge.Protocol;
using SparkAge.View.UI;
using System;
using System.Collections.Generic;
using UnityEngine;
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

        //房间界面内容：槽位表与"连接 → 玩家"的映射由服务端组件维护
        readonly SlotRegistry registry = new SlotRegistry();
        public SlotData[] Slots => registry.Slots;
        int mapId;
        public int MapId => mapId;
        int mapSeed;
        public int MapSeed => mapSeed;
        int myPlayerId;
        public int MyPlayerId => myPlayerId;

        //UI 管理器：由 Main 在启动时注入，不再使用全局单例
        public UIManager UI { get; private set; }
        public void SetUI(UIManager ui) => UI = ui;

        //权威侧：由 GameController 创建后注入，指令路由与执行都在它里面
        GameServer gameServer;
        public void SetGameServer(GameServer server) => gameServer = server;

        //读档房间：整局快照由主机持有，开局时随 StartGameMsg 下发
        GameSnapshot pendingSnapshot;
        public bool IsLoadingSave => pendingSnapshot != null;
        public GameSnapshot TakePendingSnapshot() => pendingSnapshot;

        //指令序号：客户端本地自增
        int localSeq;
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

            //槽位表由 SlotRegistry 初始化，这里只负责地图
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
            if (!registry.TryAssign(conn.connectionId, msg.Name, out SlotData slot))
                return;

            //单发给客户端Id信息
            conn.Send(new PlayerIdMsg { PlayerId = slot.PlayerId });
            //广播槽位信息
            NetworkServer.SendToAll(new RoomStateMsg { slots = registry.Slots });
        }

        void OnPlayerReadyMsg(NetworkConnectionToClient conn, PlayerReadyMsg msg)
        {
            registry.TrySetReady(conn.connectionId, msg.Ready);
            NetworkServer.SendToAll(new RoomStateMsg { slots = registry.Slots });

            // 开局条件：所有"人类"槽位都点了准备；AI 槽位恒为已准备，不参与等待
            if (registry.AllHumansReady())
            {
                if (IsLoadingSave)
                {
                    // 读档：角色与地图都按存档来，不再随机
                    NetworkServer.SendToAll(new StartGameMsg
                    {
                        AllReady = true,
                        Slots = registry.Slots,
                        MapId = mapId,
                        MapSeed = mapSeed,
                        SnapshotJson = JsonConvert.SerializeObject(pendingSnapshot)
                    });

                    return;
                }

                //此处将随机选择转化成确定选择
                ResolveRandomCharacters();
                ResolveRandomMapSeed();
                NetworkServer.SendToAll(new StartGameMsg { AllReady = true, Slots = registry.Slots, MapId = mapId, MapSeed = mapSeed });
            }
        }
        void OnPlayerCharacterMsg(NetworkConnectionToClient conn, PlayerCharacterMsg msg)
        {
            if (!registry.IsCharacterTaken(msg.CharacterId))
                registry.TrySetCharacter(conn.connectionId, msg.CharacterId);

            NetworkServer.SendToAll(new RoomStateMsg { slots = registry.Slots });
        }
        void OnSelMapMsg(NetworkConnectionToClient conn, SelMapMsg msg)
        {
            mapId = msg.mapId;
            NetworkServer.SendToAll(new GameMapMsg { mapId = mapId });
        }
        //游戏局内消息处理器
        void OnGameReadyMsg(NetworkConnectionToClient conn, GameReadyMsg msg)
        {
            // 读档房间：客户端已经按快照重建世界，不需要初始增量
            if (IsLoadingSave)
                return;

            conn.Send(gameInitMsg);
        }
        void OnCommandMsg(NetworkConnectionToClient conn, CommandMsg msg)
        {
            if (gameServer == null)
                return;

            // 身份只认连接：消息里没有 PlayerId，也绝不采信客户端自称
            int playerId = registry.PlayerIdOf(conn.connectionId);

            // 对局校验 + 去重 + 还原命令，全部交给服务端路由
            if (!gameServer.Router.TryAccept(playerId, msg, out Command command))
                return;

            ExecuteAndBroadcast(command, conn);
        }

        System.Random r = new System.Random();
        public void ExecuteAndBroadcast(Command order, NetworkConnectionToClient requester = null)
        {
            if (order == null)
                return;

            // 网络来源以连接身份为准；AI 等进程内来源沿用调用方给定的身份
            if (requester != null)
                order.PlayerId = registry.PlayerIdOf(requester.connectionId);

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
            List<int> selectable = new List<int>();
            foreach (var cfg in ConfigMgr.Instance.CharacterCfgs)
            {
                if (cfg.Id != 0)
                    selectable.Add(cfg.Id);
            }

            registry.FillRandomCharacters(r, selectable);
        }
        private void ResolveRandomMapSeed()
        {
            mapSeed = r.Next(10000);

            // 对局 id 用地图种子充当，服务端据此丢弃跨局指令
            gameServer?.StartMatch(mapSeed);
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
            NetworkClient.ReplaceHandler<PauseMsg>(OnPauseMsg);
        }
        void OnPauseMsg(PauseMsg msg) => networkInput?.ApplyPause(msg);
        //联机房间消息处理器
        void OnPlayerIdMsg(PlayerIdMsg msg)
        {
            //本地记录玩家Id
            myPlayerId = msg.PlayerId;
            UI.ShowPanel<RoomPanel>();
        }
        void OnRoomStateMsg(RoomStateMsg msg)
        {
            registry.ApplyState(msg.slots);
            //更新房间UI状态
            RoomUpdateEvent?.Invoke(registry.Slots);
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
            registry.ApplyState(msg.Slots);
            mapId = msg.MapId;
            mapSeed = msg.MapSeed;

            // 读档房间：整局快照随开局消息下发，客户端据此重建
            pendingSnapshot = null;
            if (!string.IsNullOrEmpty(msg.SnapshotJson))
            {
                try
                {
                    pendingSnapshot = JsonConvert.DeserializeObject<GameSnapshot>(msg.SnapshotJson);
                }
                catch (System.Exception e)
                {
                    Debug.LogError("解析读档快照失败：" + e.Message);
                }
            }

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

            if (registry.Release(conn.connectionId))
                NetworkServer.SendToAll(new RoomStateMsg { slots = registry.Slots });
        }
        //处理客户端侧连接逻辑
        public override void OnClientConnect()
        {
            base.OnClientConnect();
            NetworkClient.Send(new PlayerNameMsg() { Name = UI.Profile.NickName });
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
        /// <summary>用存档开一局：主机加载快照，槽位按存档填好并锁定，等待人类玩家加入后一起准备</summary>
        public void HostWithSave(GameSnapshot snapshot)
        {
            if (snapshot == null)
            {
                Debug.LogError("HostWithSave: 快照为空");
                return;
            }

            pendingSnapshot = snapshot;
            mapSeed = snapshot.MapSeed;
            mapId = snapshot.MatchId;

            // 先进房间（槽位已锁），再开主机；玩家加入时按存档身份坐进槽位
            registry.LoadFromSnapshot(snapshot.Players);
            StartHost();
        }

        /// <summary>主机请求暂停/继续：广播给所有人，并在本地补一次（主机收不到自己的广播）</summary>
        public void RequestPause(bool paused)
        {
            if (!NetworkServer.active)
                return;

            var msg = new PauseMsg { IsPaused = paused };
            NetworkServer.SendToAll(msg);
            networkInput?.ApplyPause(msg);
        }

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
            pendingSnapshot = null;
            gameServer?.Reset();

            registry.Reset();

            myPlayerId = 0;
            mapId = 0;
            isFirst = true;
            gameInitMsg = default;
            networkInput = null;
        }
        #endregion
    }
};
