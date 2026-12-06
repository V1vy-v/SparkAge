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
        /// <summary>对局无法继续（重连耗尽 / 主机消失），应回大厅</summary>
        public event Action SessionLost;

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

        //================ 断线重连 =================
        private const string SessionTokenKey = "SparkAge.SessionToken";
        private const int MaxReconnectAttempts = 6;
        private const float ReconnectInterval = 2.5f;

        /// <summary>本机会话令牌：重连时用它找回原来的槽位（跨进程保留）</summary>
        public string SessionToken { get; private set; }
        /// <summary>是否已经开局（开局后断线要保留槽位等待重连）</summary>
        public bool InMatch { get; private set; }
        private bool userLeft;
        private bool reconnecting;

        public override void Awake()
        {
            base.Awake();
            Instance = this;

            //槽位表由 SlotRegistry 初始化，这里只负责地图
            mapId = 0;

            // 令牌按实例隔离：双开端各自有自己的身份，避免重连时串号
            string tokenKey = SparkAge.Client.InstanceIdentity.Key(SessionTokenKey);

            SessionToken = PlayerPrefs.GetString(tokenKey, "");

            // 旧版本没有实例后缀：首次升级时沿用旧令牌，已连上的对局仍能重连
            if (string.IsNullOrEmpty(SessionToken))
                SessionToken = PlayerPrefs.GetString(SessionTokenKey, "");

            if (string.IsNullOrEmpty(SessionToken))
                SessionToken = System.Guid.NewGuid().ToString("N");

            PlayerPrefs.SetString(tokenKey, SessionToken);
            PlayerPrefs.Save();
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
            // 0) 协议版本：不一致就别往下走，否则后面的消息会静默解析错位
            if (!ProtocolInfo.IsCompatible(msg.ProtocolVersion))
            {
                Debug.LogError($"[Protocol] 拒绝连接：客户端版本 {msg.ProtocolVersion}，服务端版本 {ProtocolInfo.Version}");

                conn.Send(new ProtocolMismatchMsg
                {
                    ServerVersion = ProtocolInfo.Version,
                    Message = ProtocolInfo.DescribeMismatch(msg.ProtocolVersion)
                });

                conn.Disconnect();
                return;
            }

            // 1) 重连：令牌能对上就回到原槽位，并把当前世界补给它
            if (registry.TryReconnect(msg.Token, conn.connectionId, out SlotData back, out int replacedConn))
            {
                Debug.Log($"[Reconnect] 玩家 {back.PlayerId}（{back.Name}）已重连");

                // 旧连接还没被服务端判定断开时，槽位会同时挂两条连接：踢掉旧的，否则会来回抢
                if (replacedConn >= 0 && NetworkServer.connections.TryGetValue(replacedConn, out NetworkConnectionToClient oldConn))
                {
                    Debug.Log($"[Reconnect] 断开重复连接 {replacedConn}");
                    oldConn.Disconnect();
                }

                // 重连后客户端指令序号会从头开始，必须清掉旧记录，
                // 否则新指令全被当作"重复/过期"丢弃 —— 表现就是点了没反应、回合推不动
                gameServer?.Router.ResetPlayer(back.PlayerId);

                // Reconnecting 让客户端直接回对局，不弹房间面板
                conn.Send(new PlayerIdMsg { PlayerId = back.PlayerId, Reconnecting = InMatch });

                if (InMatch)
                    SendSnapshotTo(conn);

                return;
            }

            // 2) 正常加入
            // 对局已开始时不允许新玩家插进来（只有持令牌的老玩家能重连）
            if (InMatch)
            {
                Debug.LogWarning("[Reconnect] 对局已开始，拒绝新连接加入");
                conn.Disconnect();
                return;
            }

            if (!registry.TryAssign(conn.connectionId, msg.Name, msg.Token, out SlotData slot))
                return;

            //单发给客户端Id信息
            conn.Send(new PlayerIdMsg { PlayerId = slot.PlayerId });
            //广播槽位信息
            NetworkServer.SendToAll(new RoomStateMsg { slots = registry.Slots });
        }

        /// <summary>把当前世界的全量快照发给某个连接（读档 / 重连共用）</summary>
        private void SendSnapshotTo(NetworkConnectionToClient conn)
        {
            if (gameServer == null)
            {
                Debug.LogError("[Reconnect] gameServer 为空，无法下发快照");
                return;
            }

            GameSnapshot snapshot = gameServer.State.Capture();
            snapshot.SavedAtUnix = System.DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            conn.Send(new SnapshotMsg
            {
                Payload = JsonConvert.SerializeObject(snapshot),
                LastAppliedSeq = 0
            });
        }

        void OnPlayerReadyMsg(NetworkConnectionToClient conn, PlayerReadyMsg msg)
        {
            // 对局已开始：准备消息不再有"开局"语义，避免重连玩家点准备把开局流程再走一遍
            if (InMatch)
            {
                registry.TrySetReady(conn.connectionId, msg.Ready);
                return;
            }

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
            if (!gameServer.Router.TryAccept(playerId, msg, out Command command, out string reason))
            {
                // 别再静默丢弃：玩家点了没反应是最难查的问题
                if (!string.IsNullOrEmpty(reason))
                    conn.Send(new TipMsg { Tip = reason });

                return;
            }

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
            NetworkClient.ReplaceHandler<SnapshotMsg>(OnSnapshotMsg);
            NetworkClient.ReplaceHandler<ProtocolMismatchMsg>(OnProtocolMismatchMsg);
        }

        /// <summary>服务端说版本不匹配：提示并主动断开，且不再自动重连</summary>
        void OnProtocolMismatchMsg(ProtocolMismatchMsg msg)
        {
            Debug.LogError("[Protocol] " + msg.Message);

            // 避免继续挂着重连循环
            userLeft = true;
            networkInput?.ApplyTip(new TipMsg { Tip = msg.Message });
            ConnectFailed?.Invoke(msg.Message);

            StopClient();
        }

        /// <summary>重连 / 读档：整份世界快照，客户端整体重建</summary>
        void OnSnapshotMsg(SnapshotMsg msg)
        {
            if (string.IsNullOrEmpty(msg.Payload))
                return;

            try
            {
                GameSnapshot snapshot = JsonConvert.DeserializeObject<GameSnapshot>(msg.Payload);

                pendingSnapshot = snapshot;

                // 重连时服务端只发快照，不带房间槽位表：用快照里的玩家补齐名字/角色/是否 AI，
                // 否则 gameInfo 里全是默认的 AI/随机，HUD 和选中信息都会错。
                mapSeed = snapshot.MapSeed;
                mapId = snapshot.MatchId;
                registry.LoadFromSnapshot(snapshot.Players);

                networkInput?.ApplySnapshot(snapshot);
            }
            catch (System.Exception e)
            {
                Debug.LogError("解析重连快照失败：" + e.Message);
            }
        }
        void OnPauseMsg(PauseMsg msg)
        {
            try { networkInput?.ApplyPause(msg); }
            catch (System.Exception e) { LogHandlerError(nameof(OnPauseMsg), e); }
        }

        /// <summary>
        /// Mirror 的默认策略是"消息处理抛异常就断开连接"（NetworkClient.exceptionsDisconnect）。
        /// 表现层的小错误不应该升级成掉线重连，所以在这里兜住并打印真实原因。
        /// </summary>
        private static void LogHandlerError(string handler, System.Exception e)
        {
            Debug.LogError($"[Net] {handler} 处理失败（已忽略，不主动断开）：{e}");
        }
        //联机房间消息处理器
        void OnPlayerIdMsg(PlayerIdMsg msg)
        {
            //本地记录玩家Id
            myPlayerId = msg.PlayerId;

            // 重连进正在进行的对局：直接回到游戏场景，不走房间
            if (msg.Reconnecting)
            {
                InMatch = true;
                EnterMatchScene();
                return;
            }

            // 对局中收到普通 Id 只可能是异常路径，不该再弹房间面板
            if (InMatch)
                return;

            UI.ShowPanel<RoomPanel>();
        }

        /// <summary>确保处于对局场景（重连时可能需要从大厅切进去），并收起所有大厅面板</summary>
        private void EnterMatchScene()
        {
            HideLobbyPanels();

            string current = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;

            if (current == "GameScene")
                return;

            Debug.Log("[Reconnect] 切回对局场景");
            SceneManager.LoadSceneAsync("GameScene");
        }

        /// <summary>
        /// 收起大厅相关面板。UI 的 Canvas 是 DontDestroyOnLoad 的，
        /// 切场景不会自动隐藏，重连时漏了就会和对局 HUD 叠在一起。
        /// </summary>
        private void HideLobbyPanels()
        {
            if (UI == null)
                return;

            UI.HidePanel<LoginPanel>();
            UI.HidePanel<BeginPanel>();
            UI.HidePanel<ConnectPanel>();
            UI.HidePanel<RoomPanel>();
            UI.HidePanel<SaveGamePanel>();
            UI.HidePanel<SettingPanel>();
            UI.HidePanel<GameOverPanel>();
        }
        void OnRoomStateMsg(RoomStateMsg msg)
        {
            try
            {
                registry.ApplyState(msg.slots);
                //更新房间UI状态
                RoomUpdateEvent?.Invoke(registry.Slots);
            }
            catch (System.Exception e) { LogHandlerError(nameof(OnRoomStateMsg), e); }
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

            // 进入对局：之后断线要保留槽位等待重连
            InMatch = true;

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
            HideLobbyPanels();
            //切换场景
            SceneManager.LoadSceneAsync("GameScene");
        }
        //游戏局内消息处理器
        void OnTipMsg(TipMsg msg)
        {
            try { networkInput?.ApplyTip(msg); }
            catch (System.Exception e) { LogHandlerError(nameof(OnTipMsg), e); }
        }
        void OnGameUpdateMsg(GameUpdateMsg msg)
        {
            if (NetworkServer.active) return;

            try
            {
                if (isFirst)
                {
                    networkInput.InitClientWorldState(msg);
                    isFirst = false;
                    return;
                }

                networkInput.ApplyGameUpdate(msg);
            }
            catch (System.Exception e) { LogHandlerError(nameof(OnGameUpdateMsg), e); }
        }

        #endregion

        #endregion

        #region 二、连接状态相关
        //处理服务端侧断连逻辑
        public override void OnServerDisconnect(NetworkConnectionToClient conn)
        {
            base.OnServerDisconnect(conn);

            // 对局中：保留槽位与身份，等玩家带令牌重连回来
            if (InMatch && registry.MarkDisconnected(conn.connectionId))
            {
                Debug.Log("[Reconnect] 有玩家掉线，槽位保留等待重连");
                return;
            }

            if (registry.Release(conn.connectionId))
                NetworkServer.SendToAll(new RoomStateMsg { slots = registry.Slots });
        }
        //处理客户端侧连接逻辑
        public override void OnClientConnect()
        {
            base.OnClientConnect();

            // 新会话/重连都从这里开始，清掉"主动退出"标记
            userLeft = false;

            NetworkClient.Send(new PlayerNameMsg()
            {
                Name = UI.Profile.NickName,
                Token = SessionToken,
                ProtocolVersion = ProtocolInfo.Version
            });
            Connected?.Invoke();
        }
        //处理客户端侧断连逻辑
        public override void OnClientDisconnect()
        {
            base.OnClientDisconnect();

            // 对局中掉线：自动重连，不把玩家踢回大厅
            if (!userLeft && InMatch)
            {
                if (!reconnecting)
                    StartCoroutine(ReconnectRoutine());

                return;
            }

            Disconnected?.Invoke();
        }

        /// <summary>对局中掉线的自动重连：每 3 秒试一次，最多 10 次</summary>
        private System.Collections.IEnumerator ReconnectRoutine()
        {
            reconnecting = true;

            for (int attempt = 1; attempt <= MaxReconnectAttempts; attempt++)
            {
                networkInput?.ApplyTip(new TipMsg { Tip = $"连接断开，正在重连（{attempt}/{MaxReconnectAttempts}）…" });

                yield return new UnityEngine.WaitForSeconds(ReconnectInterval);

                StartClient();

                // 等一小会看是否连上（OnClientConnect 会在连上后发令牌）
                yield return new UnityEngine.WaitForSeconds(0.5f);

                if (NetworkClient.isConnected)
                {
                    networkInput?.ApplyTip(new TipMsg { Tip = "已重新连接，正在同步…" });
                    reconnecting = false;
                    yield break;
                }
            }

            reconnecting = false;
            userLeft = true;

            networkInput?.ApplyTip(new TipMsg { Tip = "重连失败，已断开" });
            Debug.LogWarning("[Reconnect] 重连失败，返回大厅");

            // 专门通知"对局没了"，和普通断线区分开
            SessionLost?.Invoke();
            Disconnected?.Invoke();
        }
        public override void OnClientError(TransportError error, string reason)
        {
            base.OnClientError(error, reason);
            ConnectFailed?.Invoke(reason);
        }
        #endregion

        #region 三、提供给UI的方法
        /// <summary>该玩家是否在线（AI 恒在线）；掉线跳过回合用</summary>
        public bool IsPlayerOnline(int playerId) => registry.IsPlayerOnline(playerId);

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
            userLeft = true;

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
            userLeft = true;

            if (mode == NetworkManagerMode.Host)
                StopHost();
            else if (mode == NetworkManagerMode.ClientOnly)
                StopClient();

            localSeq = 0;
            pendingSnapshot = null;
            gameServer?.Reset();
            InMatch = false;
            reconnecting = false;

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
