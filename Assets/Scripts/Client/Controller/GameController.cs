using Mirror;
using SparkAge.Client;
using SparkAge.Client.Controls;
using SparkAge.Config;
using SparkAge.Controller.Ai;
using SparkAge.Controller.Network;
using SparkAge.Protocol;
using SparkAge.Framework.EventCenter;
using SparkAge.Framework.Hex;
using SparkAge.Core;
using SparkAge.Core.Ai;
using SparkAge.Core.Cities;
using CharacterInfo = SparkAge.Core.StaticInfos.CharacterInfo;
using SparkAge.Core.Hex;
using SparkAge.Core.Commands;
using SparkAge.Server;
using SparkAge.Core.Players;
using SparkAge.Core.Save;
using SparkAge.Core.Units;
using SparkAge.View;
using SparkAge.View.UI;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static SparkAge.Framework.EventCenter.EventDefine;

namespace SparkAge.Controller
{
    /// <summary>
    /// UI层输入接口
    /// </summary>
    public interface IUIInput
    {
        public void RequestBuildUnit(int cityId, UnitType unitType);
        public void RequestFoundCity(int unitId);
        public void RequestEndPhase();
    }
    /// <summary>
    /// 网络层输入接口
    /// </summary>
    public interface INetworkInput
    {
        public ExecuteResult ExecuteOrder(Command order);
        public void ApplyTip(TipMsg msg);
        public void ApplyGameUpdate(GameUpdateMsg msg);
        public void InitClientWorldState(GameUpdateMsg msg);
        /// <summary>主机本地表现：自己执行的指令不会走网络回环</summary>
        public void PresentLocal(GameUpdateMsg msg);
        /// <summary>暂停状态变化（主机广播 / 客户端接收）</summary>
        public void ApplyPause(PauseMsg msg);
        /// <summary>重连：用服务端下发的全量快照重建本地世界</summary>
        public void ApplySnapshot(GameSnapshot snapshot);
    }
    /// <summary>
    /// 游戏控制层：负责装配、输入与驱动；阶段与结算状态交给 <see cref="GameFlow"/>。
    /// </summary>
    public partial class GameController : MonoBehaviour, IUIInput, INetworkInput
    {
        [SerializeField] float hexSize = 1f;                //单位大小
        [SerializeField] CameraController CameraController; //相机控制器

        //输入统一走适配层，不再直接调用 Input / Input System
        readonly InputReader input = new InputReader();

        //控制层引用
        AiDriver aiDriver;
        //数据层引用
        GameState state;
        GameInfo gameInfo;
        //UI 管理器由 Main 创建后经 NetworkMgr 注入，不再是全局单例
        UIManager UI => NetworkMgr.Instance != null ? NetworkMgr.Instance.UI : null;
        //视图层引用
        MapView mapView;
        UnitView unitView;
        SelectionView selectionView;
        CityView cityView;

        //控制器状态
        readonly GameFlow flow = new GameFlow();
        bool isAiTurn = false;

        //暂停与存档
        SaveService saveService;
        PausePanel pausePanel;
        bool pausePanelBound;

        int MyPlayerId => NetworkMgr.Instance.MyPlayerId;
        bool IsMyTurn => NetworkMgr.Instance.MyPlayerId == state.CurrentPlayer;
        bool IsMine(int own) => MyPlayerId == own;
        PlayerInfo CurPlayerInfo => gameInfo?.GetPlayerInfo(state.CurrentPlayer);
        string curPlayerName => CurPlayerInfo?.Name ?? "未知玩家";
        string curCharacterName => CurPlayerInfo?.CharacterInfo?.Name ?? "未知角色";
        Unit selectedUnit => selectionView.SelectedUnit;
        City selectedCity => selectionView.SelectedCity;

        private void Awake()
        {
            if (UI == null)
                Debug.LogError("GameController: UIManager 未注入。请从 BeginScene 启动，或检查 Main 是否执行。");

            // 新一局开始：换一条新的事件总线，上一局的订阅整体作废
            EventCenter.Reset();
            ResetTurnTimeoutState();

            // 存档目录：只在主机侧写入
            saveService = new SaveService(SparkAge.Client.InstanceIdentity.SaveDirectory);

            //配置装配
            BuildGameInfo();
            //构建项目结构
            BuildModelAndView();
            //为网络层和UI层注入接口
            RegisterRuntimeEndpoints();

            // 对局无法继续时自动回大厅（重连耗尽 / 主机消失）
            NetworkMgr.Instance.SessionLost += OnSessionLost;

            //音乐控制
            UI?.Audio?.SetBGM(Resources.Load<AudioClip>("Audio/GameSceneMusic"));
        }
        private void Start()
        {
            InitView();
            AddEventListener();

            if (NetworkServer.active)
            {
                if (NetworkMgr.Instance.IsLoadingSave)
                    ResumeFromSnapshot();
                else
                    InitHostWorldState();
            }
            else if (NetworkMgr.Instance.IsLoadingSave)
            {
                // 客户端：世界已在 Awake 里按快照重建，这里只补表现
                ResumeFromSnapshot();
            }

            NetworkMgr.Instance.SendGameReady();
        }

        /// <summary>读档开局：世界已经是快照里的样子，只为现有单位/城市补出表现</summary>
        private void ResumeFromSnapshot()
        {
            // 快照可能在 Awake 之后、Start 之前就到了（ApplySnapshot 已经铺过一次视图）：
            // 先清再铺，保证同一单位只有一个表现对象，否则血条会叠在一起。
            unitView.ClearAll();
            cityView.ClearAll();

            unitView.SpawnAll();
            cityView.SpawnAll();

            // 快照重建不走增量事件，血条要单独补一遍
            UI?.WorldBars?.Rebuild();

            flow.EnterPlayerTurn();
            UI?.ShowPanel<HUD>()?.UpdateHUD(curPlayerName, curCharacterName, state.TurnNumber);

            // 读档/重连没有"初始移民"事件，镜头需要显式定位
            FocusCameraOnOwn();
        }
        private void Update()
        {
            // 暂停/继续：只有主机能发起
            if (NetworkServer.active && flow.Phase != GamePhase.GameOver && input.PausePressed)
                NetworkMgr.Instance.RequestPause(!flow.IsPaused);

            if (flow.IsPaused)
                return;

            // 掉线玩家：到点替他结束回合（仅主机）
            TickDisconnectedTurn();

            // F9：调试 — 让所有 AI 出局，验证结算流程（仅主机）
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (NetworkServer.active && input.DebugEliminateAiPressed)
            {
                Debug.Log("[Debug] 消灭所有 AI，城市移交给本机玩家");
                NetworkMgr.Instance.ExecuteAndBroadcast(new SparkAge.Core.Commands.DebugEliminateAiCommand(MyPlayerId), null);
            }
#endif

            // 动画看门狗：动画协程被打断时避免输入被永久锁死
            TickAnimationWatchdog();

            switch (flow.Phase)
            {
                case GamePhase.PlayerTurn:
                    HandlePlayerInput();
                    break;
                case GamePhase.OtherPhase:
                case GamePhase.Spectator:
                case GamePhase.GameOver:
                case GamePhase.WaitingServer:
                case GamePhase.Animating:
                    return;
            }
        }
        private void OnDestroy()
        {
            if (NetworkMgr.Instance != null)
                NetworkMgr.Instance.SessionLost -= OnSessionLost;

            UnregisterRuntimeEndpoints();
        }

        //================ 初始化相关 ==================
        private void BuildGameInfo()
        {
            //装配游戏房间配置（玩家选择角色和地图）
            gameInfo = new GameInfo();

            var staticInfo = ConfigMgr.Instance.StaticInfo;

            // 地图与角色都用 TryGetValue：槽位里角色 id 可能是 0（还没分配 / 重连尚未补齐），
            // 直接下标会抛 KeyNotFoundException，而这个异常发生在网络消息处理里会被判定成掉线。
            gameInfo.MapInfo = staticInfo.MapInfos.TryGetValue(NetworkMgr.Instance.MapId, out SparkAge.Core.StaticInfos.MapInfo mapInfo)
                ? mapInfo
                : null;

            foreach (var slot in NetworkMgr.Instance.Slots)
            {
                CharacterInfo character = staticInfo.CharacterInfos.TryGetValue(slot.CharacterId, out CharacterInfo found)
                    ? found
                    : FirstCharacter(staticInfo);

                gameInfo.PlayerInfos.Add(new PlayerInfo
                {
                    Id = slot.PlayerId,
                    Name = string.IsNullOrEmpty(slot.Name) ? "玩家" + slot.PlayerId : slot.Name,
                    CharacterInfo = character,
                    IsAi = slot.isAI
                });
            }

            gameInfo.RebuildIndex();
        }

        /// <summary>配置里第一个角色，兜底用</summary>
        private static CharacterInfo FirstCharacter(SparkAge.Core.StaticInfos.StaticInfo staticInfo)
        {
            foreach (var pair in staticInfo.CharacterInfos)
                return pair.Value;

            return null;
        }
        private void BuildModelAndView()
        {
            state = new GameState(gameInfo, ConfigMgr.Instance.StaticInfo);

            // 读档房间：世界来自快照，不再生成新地图
            GameSnapshot snapshot = NetworkMgr.Instance.TakePendingSnapshot();
            if (snapshot != null)
            {
                string error = state.Restore(snapshot);

                if (error != null)
                {
                    Debug.LogError("读档失败，退回新开局：" + error);
                    state.Init(NetworkMgr.Instance.MapSeed);
                }
            }
            else
            {
                state.Init(NetworkMgr.Instance.MapSeed);
            }

            // 权威侧统一入口：状态 + 执行器 + 指令路由
            server = new GameServer(state);
            server.StartMatch(state.MapSeed);

            aiDriver = new AiDriver(state, gameInfo, new AiDecider(state), () => flow.IsPaused);

            mapView = gameObject.AddComponent<MapView>();
            mapView.Init(state, hexSize);

            unitView = gameObject.AddComponent<UnitView>();
            unitView.Init(state, hexSize);

            selectionView = gameObject.AddComponent<SelectionView>();
            selectionView.Init(state, hexSize);

            cityView = gameObject.AddComponent<CityView>();
            cityView.Init(state, hexSize);

            presenter = new GamePresenter(
                state,
                UI,
                () => IsMyTurn,
                () => (curPlayerName, curCharacterName),
                () => flow.EnterAnimating());

            UI?.WorldBars?.Init(state, unitView, cityView, Camera.main);
        }
        private void RegisterRuntimeEndpoints()
        {
            NetworkMgr.Instance.SetGameServer(server);
            NetworkMgr.Instance.SetNetworkInput(this);
            UI?.SetUIInput(this);
        }

        private void InitView()
        {
            //地图已在 MapView.Init 时构建，这里不再重复建

            //显示HUD
            var panel = UI.ShowPanel<HUD>();
            panel.InitMyInfo(gameInfo.GetPlayerInfo(MyPlayerId));

            //初始化城市UI
            UI.GetPanel<SelCityPanel>().InitBtnItems(ConfigMgr.Instance.UnitCfgs);

            //初始化摄像机脚本
            (HexCoord, HexCoord, HexCoord) keyPos = state.GetMapKeyPos();
            CameraController.Init(keyPos.Item1, keyPos.Item2, keyPos.Item3, hexSize);

            // 诊断：读档/重连时如果地图空白，看这一行就能判断是"没建出来"还是"镜头没对准"
            Debug.Log($"[View] 地图 {state.Map.Width}x{state.Map.Height} 地块 {state.Map.Tiles.Count} " +
                      $"单位 {state.AllUnits.Count} 城市 {state.AllCities.Count} " +
                      $"相机 {(CameraController != null ? CameraController.name : "缺失")} " +
                      $"主相机 {(Camera.main != null ? Camera.main.name : "缺失")}");
        }
        private void InitHostWorldState()
        {
            state.CreateInitialUnits();

            flow.EnterPlayerTurn();
            UI.ShowPanel<HUD>().UpdateHUD(curPlayerName, curCharacterName, state.TurnNumber);

            List<Unit> initUnits = new();
            List<UnitData> initDeltaUnits = new List<UnitData>();
            List<int> initHintUnits = new List<int>();
            foreach (var unit in state.AllUnits)
            {
                initUnits.Add(unit);
                //获取初始世界状态并打包进msg
                initDeltaUnits.Add(new UnitData
                {
                    Id = unit.ID,
                    Owner = unit.Owner,
                    Type = unit.Type,
                    Position = unit.Position,
                    Hp = unit.Hp,
                    MovementLeft = unit.MovementLeft,
                    IsDead = unit.IsDead
                });
                initHintUnits.Add(unit.ID);
            }

            //更新本地表现层
            EventCenter.Instance.EventTrigger<InitialSettlers>(new InitialSettlers(initUnits));

            //打包网络层数据
            GameUpdateMsg msg = new GameUpdateMsg
            {
                Delta = new GameStateDeltaMsg
                {
                    turnNumber = state.TurnNumber,
                    curPlayer = state.CurrentPlayer,
                    UnitDatas = initDeltaUnits
                },
                Hint = new HintMsg
                {
                    Type = HintType.InitialGameUpdate,
                    InitialUnits = initHintUnits
                }
            };
            NetworkMgr.Instance.SetGameInitMsg(msg);
        }
        private void AddEventListener()
        {
            EventCenter.Instance.AddListener<MoveUnitCompletedEvent>(e => 
            {
                if (!IsMyTurn) return;
                RecoverPhase();
            });
            EventCenter.Instance.AddListener<AttackUnitCompletedEvent>(e =>
            {
                if (!IsMyTurn) return;
                RecoverPhase();
                UI.GetPanel<SelCityPanel>().HideMe();
                if (e.Attacker.IsDead)
                {
                    UI.GetPanel<SelUnitPanel>().HideMe();
                }
                else
                {
                    UI.ShowPanel<SelUnitPanel>().UpdatePanel(e.Attacker, gameInfo.GetPlayerCharacterName(e.Attacker.Owner));
                }
            });
            EventCenter.Instance.AddListener<AttackCityCompletedEvent>(e =>
            {
                if (flow.TryConsumeGameOver(out int winnerId))
                {
                    flow.EnterGameOver();

                    UI.GetPanel<SelCityPanel>().HideMe();
                    UI.GetPanel<SelUnitPanel>().HideMe();

                    UI.ShowPanel<GameOverPanel>().SetGameRes(winnerId == MyPlayerId);

                    return;
                }

                if (flow.TryConsumeSpectator())
                {
                    flow.EnterSpectator();

                    UI.GetPanel<SelCityPanel>().HideMe();
                    UI.GetPanel<SelUnitPanel>().HideMe();
                    UI.ShowPanel<SpectatorPanel>();

                    return;
                }

                if (!IsMyTurn)
                    return;

                RecoverPhase();

                UI.GetPanel<SelCityPanel>().HideMe();

                if (e.Attacker.IsDead)
                    UI.GetPanel<SelUnitPanel>().HideMe();
                else
                    UI.ShowPanel<SelUnitPanel>().UpdatePanel(e.Attacker, gameInfo.GetPlayerCharacterName(e.Attacker.Owner));
            });
        }
        public void InitClientWorldState(GameUpdateMsg msg)
        {
            ApplyGameUpdate(msg);

            UI.ShowPanel<HUD>().UpdateHUD(curPlayerName, curCharacterName, state.TurnNumber);
        }

        private void UnregisterRuntimeEndpoints()
        {
            if (NetworkMgr.Instance != null)
                NetworkMgr.Instance.SetNetworkInput(null);

            if (UI != null)
                UI.SetUIInput(null);
        }

        //================= 交互相关 ===================
        /// <summary>
        /// 获取点击处地块Hex
        /// </summary>
        /// <returns></returns>
        public HexCoord? GetClickHex()
        {
            //能被射线检测即在地图内
            Ray ray = Camera.main.ScreenPointToRay(input.PointerPosition);
            Plane ground = new Plane(Vector3.up, Vector3.zero);
            if (ground.Raycast(ray, out float dist))
            {
                HexCoord clickHex = HexLayout.PixelToHex(ray.GetPoint(dist), hexSize);

                if (state.Map.IsInMap(clickHex))
                    return clickHex;
            }

            //不在地图内，无高亮
            return null;
        }
        /// <summary>
        /// 玩家输入监听入口
        /// </summary>
        private void HandlePlayerInput()
        {
            //输入锁定：动画锁定+UI锁定
            if (flow.Phase == GamePhase.Animating || UI.IsPointerOverUI)
                return;

            //============= 键盘输入 ==============
            //回合结束
            if (input.EndPhasePressed)
            {
                SubmitOrder(new EndPhaseCommand(MyPlayerId));
            }
            //F键建城
            if (input.FoundCityPressed && selectedUnit != null && selectedUnit.Type == UnitType.Settler)
            {
                SubmitOrder(new FoundCityCommand(MyPlayerId, selectedUnit.ID));
            }
            //1 2键造兵
            if (selectedCity != null)
            {
                if (input.BuildSettlerPressed)
                {
                    SubmitOrder(new BuildUnitCommand(MyPlayerId, selectedCity.ID, UnitType.Settler));
                }
                else if (input.BuildWarriorPressed)
                {
                    SubmitOrder(new BuildUnitCommand(MyPlayerId, selectedCity.ID, UnitType.Warrior));
                }
            }

            //============= 鼠标输入 ==============
            //鼠标左键点击
            if (input.SelectPressed)
            {
                //高亮
                selectionView.HandleClick(GetClickHex());
                //UI显示
                if(selectedUnit != null)
                {
                    var panel = UI.ShowPanel<SelUnitPanel>();
                    panel.UpdatePanel(selectedUnit, gameInfo.GetPlayerCharacterName(selectedUnit.Owner));
                }
                else
                    UI.HidePanel<SelUnitPanel>();

                if (selectedCity != null && IsMine(selectedCity.Owner))
                {
                    var panel = UI.ShowPanel<SelCityPanel>();
                    panel.UpdatePanel(selectedCity);
                }
                else
                    UI.HidePanel<SelCityPanel>();
            }
            //鼠标右键点击
            if (input.CommandPressed && selectedUnit != null)
            {
                HexCoord? hex = GetClickHex();
                if (hex != null)
                {
                    Unit tarUnit = state.GetUnitAt((HexCoord)hex);
                    City tarCity = state.GetCityAt((HexCoord)hex);
                    if (tarUnit == null && (tarCity == null || IsMine(tarCity.Owner)))
                        SubmitOrder(new MoveUnitCommand(MyPlayerId, selectedUnit.ID, (HexCoord)hex));
                    else if (tarUnit != null)
                        SubmitOrder(new AttackUnitCommand(MyPlayerId, selectedUnit.ID, tarUnit.ID));
                    else if (tarCity != null)
                        SubmitOrder(new AttackCityCommand(MyPlayerId, selectedUnit.ID, tarCity.ID));
                }
            }
        }
        /// <summary>
        /// 结束等待消息和动画
        /// </summary>
        private void RecoverPhase()
        {
            if (state.IsGameOver)
            {
                flow.EnterGameOver();
                return;
            }

            if (!state.IsPlayerAlive(MyPlayerId))
            {
                flow.EnterSpectator();
                return;
            }

            if (state.CurrentPlayer == MyPlayerId)
                flow.EnterPlayerTurn();
            else
                flow.EnterOtherPhase();
        }
        private void SetPendingEndState(GameUpdateMsg msg)
            => flow.SetPendingEnd(msg.IsGameOver, msg.WinnerId, !state.IsPlayerAlive(MyPlayerId));

        //================== Ai相关 ===================
        /// <summary>
        /// 处理Ai决策
        /// </summary>
        private void TryStartAi()
        {
            if (isAiTurn) return;

            if (!NetworkServer.active) return;

            if (state.CurrentPlayer == 0) return;
            if (gameInfo.GetPlayerInfo(state.CurrentPlayer)?.IsAi != true) return;

            isAiTurn = true;
            StartCoroutine(RunAiSequence());
        }
        private IEnumerator RunAiSequence()
        {
            yield return null;

            yield return StartCoroutine(aiDriver.Run(state.CurrentPlayer));

            isAiTurn = false;
            RecoverPhase();
        }
        //================== 网络交互相关 ===================
        #region 一、非主机客户端侧

        /// <summary>
        /// 提交Order：主机直接本地执行；非主机将order翻译成msg发送给服务端
        /// </summary>
        /// <param name="order"></param>
        private void SubmitOrder(Command order)
        {
            if (flow.IsPaused)
                return;

            if (state.IsGameOver
                || !state.IsPlayerAlive(MyPlayerId)
                || flow.Phase == GamePhase.Spectator
                || flow.Phase == GamePhase.GameOver)
            {
                return;
            }

            if (!NetworkServer.active)
                flow.EnterWaiting();

            // 带上当前回合，服务端据此拒绝过期指令
            order.Turn = state.TurnNumber;

            NetworkMgr.Instance.SendCommand(order);
        }
        #endregion


        //=============== UI层接口方法 ================
        public void RequestBuildUnit(int cityId, UnitType unitType)
        {
            SubmitOrder(new BuildUnitCommand(MyPlayerId, cityId, unitType));
        }

        public void RequestFoundCity(int unitId)
        {
            SubmitOrder(new FoundCityCommand(MyPlayerId, unitId));
        }

        public void RequestEndPhase()
        {
            SubmitOrder(new EndPhaseCommand(MyPlayerId));
        }

    }
}
