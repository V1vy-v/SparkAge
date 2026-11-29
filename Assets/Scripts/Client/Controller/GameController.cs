using Mirror;
using SparkAge.Client;
using SparkAge.Config;
using SparkAge.Controller.Ai;
using SparkAge.Controller.Network;
using SparkAge.Protocol;
using SparkAge.Framework.EventCenter;
using SparkAge.Framework.Hex;
using SparkAge.Core;
using SparkAge.Core.Ai;
using SparkAge.Core.Cities;
using SparkAge.Core.Hex;
using SparkAge.Core.Commands;
using SparkAge.Server;
using SparkAge.Core.Players;
using SparkAge.Core.Units;
using SparkAge.View;
using SparkAge.View.UI;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static SparkAge.Controller.GameController;
using static SparkAge.Framework.EventCenter.EventDefine;
using static SparkAge.Core.GameState;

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
    }
    public enum GamePhase
    {
        PlayerTurn,     //等待玩家输入
        OtherPhase,     //其他玩家操作中
        Spectator,      //观战模式
        WaitingServer,  //等待服务器消息
        Animating,      //动画中
        GameOver
    }
    /// <summary>
    /// 游戏控制层
    /// </summary>
    public partial class GameController : MonoBehaviour, IUIInput, INetworkInput
    {
        [SerializeField] float hexSize = 1f;                //单位大小
        [SerializeField] CameraController CameraController; //相机控制器

        //控制层引用
        GameSession session;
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
        GamePhase phase = GamePhase.PlayerTurn;
        bool isAiTurn = false;

        //游戏结束相关
        bool pendingGameOver;
        int pendingWinnerId;
        bool pendingSpectator;

        int MyPlayerId => NetworkMgr.Instance.MyPlayerId;
        bool IsMyTurn => NetworkMgr.Instance.MyPlayerId == state.CurrentPlayer;
        bool IsMine(int own) => MyPlayerId == own;
        string curPlayerName => gameInfo.GetPlayerInfo(state.CurrentPlayer).Name;
        string curCharacterName => gameInfo.GetPlayerInfo(state.CurrentPlayer).CharacterInfo.Name;
        Unit selectedUnit => selectionView.SelectedUnit;
        City selectedCity => selectionView.SelectedCity;

        private void Awake()
        {
            if (UI == null)
                Debug.LogError("GameController: UIManager 未注入。请从 BeginScene 启动，或检查 Main 是否执行。");

            // 新一局开始前清掉上一局残留的订阅，避免跨场景的重复监听/悬空引用
            EventCenter.Instance.Clear();

            //配置装配
            BuildGameInfo();
            //构建项目结构
            BuildModelAndView();
            //为网络层和UI层注入接口
            RegisterRuntimeEndpoints();

            //音乐控制
            AudioMgr.Instance.SetBGM(Resources.Load<AudioClip>("Audio/GameSceneMusic"));
        }
        private void Start()
        {
            InitView();
            AddEventListener();
            if (NetworkServer.active)
                InitHostWorldState();
            NetworkMgr.Instance.SendGameReady();
        }
        private void Update()
        {
            switch (phase)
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
            UnregisterRuntimeEndpoints();
        }

        //================ 初始化相关 ==================
        private void BuildGameInfo()
        {
            //装配游戏房间配置（玩家选择角色和地图）
            gameInfo = new GameInfo();
            gameInfo.MapInfo = ConfigMgr.Instance.StaticInfo.MapInfos[NetworkMgr.Instance.MapId];
            foreach(var slot in NetworkMgr.Instance.Slots)
            {
                gameInfo.PlayerInfos.Add(new PlayerInfo
                {
                    Id = slot.PlayerId,
                    Name = slot.Name,
                    CharacterInfo = ConfigMgr.Instance.StaticInfo.CharacterInfos[slot.CharacterId],
                    IsAi = slot.isAI
                });
            }
        }
        private void BuildModelAndView()
        {
            state = new GameState(gameInfo, ConfigMgr.Instance.StaticInfo);
            state.Init(NetworkMgr.Instance.MapSeed);

            executor = new CommandExecutor(state);

            session = new GameSession();
            session.Init(NetworkMgr.Instance.Slots);

            aiDriver = new AiDriver(state, session, new AiDecider(state));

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
                () => phase = GamePhase.Animating);

            UI?.WorldBars?.Init(state, unitView, cityView, Camera.main);
        }
        private void RegisterRuntimeEndpoints()
        {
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
            UI.GetPanel<SelCityPanel>().InitBtnItems(ConfigMgr.Instance.unitCfgs);

            //初始化摄像机脚本
            (HexCoord, HexCoord, HexCoord) keyPos = state.GetMapKeyPos();
            CameraController.Init(keyPos.Item1, keyPos.Item2, keyPos.Item3, hexSize);
        }
        private void InitHostWorldState()
        {
            state.CreateInitialUnits();

            phase = GamePhase.PlayerTurn;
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
                if (pendingGameOver)
                {
                    pendingGameOver = false;
                    pendingSpectator = false;

                    phase = GamePhase.GameOver;

                    UI.GetPanel<SelCityPanel>().HideMe();
                    UI.GetPanel<SelUnitPanel>().HideMe();

                    UI.ShowPanel<GameOverPanel>().SetGameRes(pendingWinnerId == MyPlayerId);

                    return;
                }

                if (pendingSpectator)
                {
                    pendingSpectator = false;

                    phase = GamePhase.Spectator;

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
            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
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
            if (phase == GamePhase.Animating || UI.IsPointerOverUI)
                return;

            //============= 键盘输入 ==============
            //回合结束
            if (Input.GetKeyDown(KeyCode.Space))
            {
                SubmitOrder(new EndPhaseCommand(MyPlayerId));
            }
            //F键建城
            if (Input.GetKeyDown(KeyCode.F) && selectedUnit != null && selectedUnit.Type == UnitType.Settler)
            {
                SubmitOrder(new FoundCityCommand(MyPlayerId, selectedUnit.ID));
            }
            //1 2键造兵
            if (selectedCity != null)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1))
                {
                    SubmitOrder(new BuildUnitCommand(MyPlayerId, selectedCity.ID, UnitType.Settler));
                }
                else if (Input.GetKeyDown(KeyCode.Alpha2))
                {
                    SubmitOrder(new BuildUnitCommand(MyPlayerId, selectedCity.ID, UnitType.Warrior));
                }
            }

            //============= 鼠标输入 ==============
            //鼠标左键点击
            if (Input.GetMouseButtonDown(0))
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
            if (Input.GetMouseButtonDown(1) && selectedUnit != null)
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
                phase = GamePhase.GameOver;
                return;
            }

            if (!state.IsPlayerAlive(MyPlayerId))
            {
                phase = GamePhase.Spectator;
                return;
            }

            if (state.CurrentPlayer == MyPlayerId)
                phase = GamePhase.PlayerTurn;
            else
                phase = GamePhase.OtherPhase;
        }
        private void SetPendingEndState(GameUpdateMsg msg)
        {
            if (msg.IsGameOver)
            {
                pendingGameOver = true;
                pendingWinnerId = msg.WinnerId;
                pendingSpectator = false;
            }
            else if (!state.IsPlayerAlive(MyPlayerId))
            {
                pendingSpectator = true;
            }
        }

        //================== Ai相关 ===================
        /// <summary>
        /// 处理Ai决策
        /// </summary>
        private void TryStartAi()
        {
            if (isAiTurn) return;

            if (!NetworkServer.active) return;

            if (session.GetControllerType(state.CurrentPlayer) != ControllerType.AI) return;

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
            if (state.IsGameOver || !state.IsPlayerAlive(MyPlayerId) ||  phase == GamePhase.Spectator || phase == GamePhase.GameOver)
            {
                return;
            }

            if (!NetworkServer.active)
                phase = GamePhase.WaitingServer;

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
