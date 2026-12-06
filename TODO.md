# TODO — 星火纪元（SparkAge）

> 本文件是**缺陷与路线图**的唯一清单。规则见 [AGENTS.md](AGENTS.md)。
> 约定：修完把 `状态` 改成 `✅ 已修 <commit>`；新增缺陷按 B-xx 顺延编号，不要复用旧号。
> 最后一次全量代码通读：2026-11-29（`Assets/Scripts` 全部 66 个脚本）。

## 一、缺陷清单

### P0 — 会崩溃或明显错误（优先修）

| ID | 问题 | 位置 | 修复建议 | 状态 |
|---|---|---|---|---|
| B-01 | 地块对象被创建两遍：`MapView.Init()` 内已调用 `BuildTiles()`，`GameController.InitView()` 又调一次，地图物件翻倍 | `Assets/Scripts/View/MapView.cs:38`、`Assets/Scripts/Controller/GameController.cs:180` | 只保留一处（建议 `Init` 内建图，`InitView` 删除该行），并确认 `MapRoot` 已就绪 | ✅ 已修（M4） |
| B-02 | 地图边缘造兵/建城搜索出生点会越界：`FindunitspawnNear` 对邻居未做 `IsInMap` 判断就访问 `Map.Tiles[...]` | `Assets/Scripts/Core/GameState.cs:279-291` | 邻居访问前加 `Map.IsInMap(point)` 判断；补 EditMode 测试覆盖四角 | ✅ 已修（M2） |
| B-03 | 移动/攻击范围高亮对象池写死 128 / 32，`ShowRange` 不判上界，移动力高的单位会 `IndexOutOfRange` | `Assets/Scripts/View/SelectionView.cs:118-132`、`Assets/Scripts/View/SelectionView.cs:211-228` | 改为按需扩容（或先算好数量再取），并加边界保护 | ✅ 已修（M4） |
| B-04 | `OtherPlayerAlive(int PlayerId)` 忽略参数，实际返回“是否还有人活着”，语义错误 | `Assets/Scripts/Core/GameState.cs:149-150` | 改为 `Players.Any(p => p.IsAlive && p.ID != PlayerId)` | ✅ 已修（M2） |
| B-05 | 城市易主后表现不换：`UpdateCity` 只改名字颜色，模型仍是旧主 prefab，边界与模型不一致 | `Assets/Scripts/View/CityView.cs:98-123` | 易主时销毁旧对象、按新 owner 重建（模型 + 名字 + 边界），或抽 `RebuildCityView(city)` | ✅ 已修（M4） |
| B-06 | 攻下城市后未重算角色加成：`Owner` 改了但 `MaxHp/Def/ProductionPerTurn` 仍是旧主特性 | `Assets/Scripts/Core/GameState.cs:786-820` | 占领后调用 `RefreshCityCharacterStats(city)`，并同步给客户端 | ✅ 已修（M4） |
| B-07 | 地图过小时除零 / 空噪声网格：`ValueNoise.Generate` 收到 0 尺寸，`Sample` 除以 `(width-1)` | `Assets/Scripts/Core/Map/MapGenerator.cs:14`、`Assets/Scripts/Core/Map/ValueNoise.cs:26` | 对 `gridSize`、`width`、`height` 做下限校验（≥2）并给出配置报错 | ✅ 已修（M4） |
| B-08 | 空引用：找不到 `UnitCfg` 时 `cfg.Prefab` 直接 NRE；`GetPrefab` 在 `tiles` 为空时取模除零 | `Assets/Scripts/View/UnitView.cs:88-92`、`Assets/Scripts/View/MapView.cs:79-81` | 加载后校验配置完整性并 `Debug.LogError` 明确缺失项 | ✅ 已修（M4） |

### P1 — 安全 / 一致性

| ID | 问题 | 位置 | 修复建议 | 状态 |
|---|---|---|---|---|
| B-09 | **订单可伪造**：`OnOrderMsg` 未校验 `msg.PlayerId` 与连接槽位归属，服务端只比对“是否当前玩家”，任何客户端都能替当前玩家下单 | `Assets/Scripts/Controller/Network/NetworkMgr.cs:146-150` | 用 `conn.connectionId → slot → PlayerId` 反查并以该 ID 为准，丢弃消息内的 `PlayerId`；配合 Command 化（见 R-01） | ✅ 已修（M2） |
| B-10 | `GetPlayerId` 未命中时 `Array.FindIndex` 返回 -1，会 `IndexOutOfRange`（当前未被调用，属隐患） | `Assets/Scripts/Controller/Network/NetworkMgr.cs:25` | 找不到就返回 0 / 抛带上下文异常，不要直接索引 | ✅ 已修（M2） |
| B-11 | 友军格被算进“可移动”高亮，但 `CanStand` 不允许停留 → 高亮可点、点了报错 | `Assets/Scripts/Core/GameState.cs:328-333` | `moveTiles` 排除己方单位占位；或允许“穿过不可停”单独标记 | ✅ 已修（M4） |
| B-12 | 相机初始化把六边形尺寸硬编码成 1，与 `GameController.hexSize` 不一致时视野偏移 | `Assets/Scripts/View/CameraController.cs:31` | 由 `GameController` 传入实际 `hexSize` | ✅ 已修（M4） |
| B-13 | 两套音量系统：`GameSettings` 走 `AudioListener.volume`，`SettingPanel` 又直接改 `AudioMgr`；都不持久化，音效滑条/开关是空实现 | `Assets/Scripts/Framework/GameSettings.cs:50`、`Assets/Scripts/View/UI/SettingPanel.cs:21-42` | 统一到一套（建议 AudioMixer + `GameSettings` 持久化），面板只调 `GameSettings` | ✅ 已修（M4） |
| B-14 | 昵称每次启动被清空：`Main` 先 `Reset()` 再 `DeleteLegacySave()`，登录框永远为空 | `Assets/Scripts/Main.cs:10-11` | 保留“每次会话重新输入”的意图，但要删掉误导性的遗留清理，或改为记住上次昵称 | ✅ 已修（M4） |
| B-15 | AI 槽位 `Ready` 恒为 true，导致“四人全准备”实际只等人类，与注释/文案不符 | `Assets/Scripts/Protocol/NetMessages.cs:36-42` | 明确“AI 视为已准备”的规则并写进注释，或改为按实际人数判断开局 | ✅ 已修（M4） |
| B-16 | `OrderMsg` 未知类型落进 `default`，`ToMsg/ToOrder` 默认分支等价于 `MoveUnit`，未来加订单易误判 | `Assets/Scripts/Controller/Network/NetworkMgr.cs:342-344`、`Assets/Scripts/Controller/Network/NetworkMgr.cs:362-364` | 加 `Invalid/Unknown` 枚举值并在两端显式拒绝 | ✅ 已修（M4） |

### P2 — 清理

| ID | 问题 | 位置 | 修复建议 | 状态 |
|---|---|---|---|---|
| B-17 | `TEST.cs` 是遗留调试脚本（挂 `MeshFilter` 跑 `HexMeshFactory`） | `Assets/Scripts/TEST.cs` | 确认无引用后删除 | ✅ 文件已删除 |
| B-18 | `EventCenter.Clear()` 全工程无人调用，切场景后订阅残留 | `Assets/Scripts/Framework/EventCenter/EventCenter.cs:113` | 在场景卸载/会话结束时清理，或改为随 Session 生命周期管理 | ✅ 已修（M4） |
| B-19 | `UIManager.IsBlockingUI` 定义后从未使用 | `Assets/Scripts/View/UI/UIManager.cs:20` | 删除或接入输入判定 | ✅ 已修（M4） |
| B-20 | `CityView.RemoveCity` 空实现，`RemoveCityEvent` 从未触发 | `Assets/Scripts/View/CityView.cs:124`、`Assets/Scripts/Framework/EventCenter/EventDefine.cs:65` | 要么实现，要么删掉事件与空方法 | ✅ 已修（M4） |
| B-21 | `GameState.Init` 里 `points` 取了却没用；`CreateInitialUnits` 假定玩家数 ≤ 4 | `Assets/Scripts/Core/GameState.cs:64`、`Assets/Scripts/Core/GameState.cs:71-81` | 删除冗余变量；对玩家数做上限校验（槽位固定 4） | ✅ 已修（M4） |
| B-22 | 永不产生的失败原因枚举：`WrongCityID` / `WrongUnitID` 从不返回 | `Assets/Scripts/Core/GameState.cs:542`、`Assets/Scripts/Core/GameState.cs:582` | 补校验或删除枚举值 | ✅ 已修（M4） |

## 二、路线图（对齐 AGENTS.md 的目标）

| ID | 任务 | 说明 | 状态 |
|---|---|---|---|
| R-01 | 架构迁移：Core / Protocol / Server / Client 四层 | 程序集拆分、Command 化、规则下沉、表现抽离均已完成；剩余：`GameController` 门面进一步拆分（可选） | 🟡 基本完成 |
| R-02 | 存档与恢复 | 快照（SchemaVersion + 地图种子 + 全量地块 + 实体）+ 每槽一文件 + 索引；暂停面板保存、加载进房间、8 位上限、版本过高拒绝 | ✅ 完成 |
| R-03 | 断线重连 | 令牌持久化 → 槽位保留 → 接管旧连接 → 全量快照重建 → 清空指令序号；重连耗尽自动回大厅；掉线回合首次宽限、之后跳过。增量补传明确不做（见 docs/decisions.md） | ✅ 完成 |
| R-04 | 表现同步 | 回合制为单命令单动画，无队列需求；加动画看门狗避免协程中断锁死输入 | ✅ 满足当前需求 |
| R-05 | 同步消息基础设施 | MatchId/Turn/Seq + 幂等应用 + 过期包丢弃已在位；握手阶段校验 `ProtocolInfo.Version`，不一致直接拒绝并提示 | ✅ 完成 |
| R-06 | 命令归属校验 | PlayerId 由连接推导 | ✅ 已修（M2） |
| R-07 | EditMode 测试 | 35 个用例：Hex/寻路/可达/游戏状态/配置/存档往返/令牌重连/协议版本/指令路由/调试指令 | ✅ 完成 |

## 三、已完成

- 2026-12-07：**联机链路收口** —— 修 `UnitType` 序列化被截断成 byte（`1002 → 234`，客户端建单位时抛 `KeyNotFoundException`，被 Mirror 判定异常并断线，表现为"造兵/推回合就掉线"）；重连后清空该玩家的指令序号（否则新指令被判过期，点了没反应、回合推不动）；指令被拒时回 `TipMsg` 不再静默；结算统一走 `HandleGameOver`（弹面板 + 按新归属重建视图，修血条残留）。测试 35/35。
- 2026-12-06：**协议版本握手** —— `ProtocolInfo.Version` 随消息结构递增，握手不一致直接拒绝，避免两端按不同布局静默解析错位。
- 2026-12-05：**断线重连闭环** —— 令牌找回槽位、接管旧连接（消除"拒绝→再连→再拒绝"的重连风暴）、快照重建世界、镜头对准自己的单位、重连耗尽自动回大厅；掉线玩家回合首次宽限 20 秒、之后立即跳过。
- 2026-12-04：**存档与恢复** —— `GameSnapshot`（SchemaVersion + Seed + 全量地块 + 实体 + 血量上限）+ 每槽一文件 + `index.json`；暂停面板保存、加载进房间、槽位锁定、人类全部就绪后开局；版本过高拒绝并给出可读错误。
- 2026-12-03：**服务端下沉** —— 新增 `Server/SlotRegistry`（连接↔槽位↔玩家 id）、`Server/CommandRouter`（对局与序号校验）、`Server/GameServer`（状态+执行器）；`NetworkMgr` 不再持有槽位表与去重表，指令校验全部走服务端组件，366 → 340 行。测试 9/9。
- 2026-12-03：**配置索引收敛** —— 新增 `Config/GameConfig`（一个 SO 指向全部条目 + 装配前校验），`ConfigMgr` 从"场景挂 4 个列表"改为"场景挂 1 个资产引用"；新增 `ConfigTests` 3 个用例覆盖资产接线与校验，测试 9/9。
- 2026-12-03：**输入系统迁移** —— 安装 `com.unity.inputsystem` 1.14.2，Active Input Handling 改为 Both；新增 `Client/Input/InputReader` 作为唯一输入入口，`GameController` 与 `CameraController` 不再直接调输入 API；`SparkAge.Client.asmdef` 增加 `Unity.InputSystem` 引用。
- 2026-12-03：**阶段机与事件作用域** —— 阶段与结算状态抽到 `Client/GameFlow`（`GameController` 517 → 448 行）；`EventCenter` 增加静态 `Reset()`，开局换新总线，不再依赖 `Clear()` 的调用顺序。
- 2026-12-02：**代码清理（A/B/C/D）** —— 删除 `OtherPlayerAlive`、`HexMeshFactory`、`HexSpriteFactory`、`CityCfg.Prefab`、`CharacterCfg.Prefab`；`GameSession` 并入 `GameInfo`；`FindSpawnPointsFirst` 去掉无效参数；`IsGameOver/WinnerId` 改只读属性；新增 `ConfigIds`；DTO 映射移到 `Protocol.DtoMapper`；`GameState/GameInfo` 加 id 字典索引；`BasePanel.EnsureInit` 修正面板初始化时机；槽位数组改用 `ConfigIds.MaxPlayers`；`AudioMgr` 与 `PlayerProfile` 改为注入。
- 2026-11-30：**缺陷清单清零** —— 修 B-15（准备判定改为显式「人类槽位全部就绪」，AI 空位恒为已准备）、B-18（开局前 `EventCenter.Clear()`，血条层重开一局时清理残留对象）、B-22（删掉永不产生的 `WrongUnitID` / `WrongCityID` 枚举与文案分支）、B-17（`TEST.cs` 已移除）。至此 22 条缺陷全部处理完毕。
- 2026-11-30：**缺陷修复 + 目录整理** —— 修 B-01（地块重复创建）、B-03（高亮池越界）、B-05（城市易主不换模型）、B-06（攻城不重算角色加成）、B-07（小地图除零）、B-08（配置/预制体缺失空引用）、B-11（友军格误入可移动高亮）、B-12（相机硬编码尺寸）、B-20（`RemoveCity` 空实现）；新增 `GameState.MarkDead` 统一死亡登记，修掉主机端 `FoundCity` 演出的 `NullReferenceException`。
- 2026-11-30：**目录整理** —— SO 资产移到 `Assets/Configs/`；`Client/UI` 拆为 `Core / Panels / Widgets / World`；`Client/View` 拆为 `Camera / Map / Units / Cities`；血条改为 UI 统一管理（`WorldHealthBarLayer` 挂在 Canvas/HealthBarRoot，由 `UIManager` 创建），`HealthBarUI` → `HealthBarView`，`ViewTools` → `PlayerColors`。
- 2026-11-29：**GamePresenter 抽出** —— Hint → 事件/UI 的翻译从 `GameController` 移到 `Client/Presentation/GamePresenter.cs`，阶段切换通过回调交还控制器；`GameController.Presentation.cs` 只剩网络消息入口与流程恢复。
- 2026-11-29：**程序集拆分完成** —— 新增 `SparkAge.Server`（`CommandExecutor` / `ExecuteResult`）与 `SparkAge.Client`（Controller / View / Framework / AudioMgr），`Assembly-CSharp` 只剩 `Main.cs` 与 `TEST.cs`；依赖方向 `Client → Server → Protocol/Config → Core` 由 asmdef 强制，5 个程序集全部产出 DLL，测试 6/6。
- 2026-11-29：**服务端与表现解耦** —— `GameController.Commands` 不再触发 View 事件、不再直接调 UI；主机本地表现改走 `ExecuteAndBroadcast → PresentLocal → ApplyHint` 同一条路径；`UIManager` 由全局单例改为 `Main` 创建并注入（面板由 UIManager 创建时 `Bind`）。
- 2026-11-29：**M3 第一步** —— 棋盘规则抽到 `Core/Rules/BoardRules`（`CanPass` / `CanStand` / `CanFoundCity` / `GetReachableTiles` / 出生点搜索），`GameState` 只留一行转发；`GameController` 按职责拆成三个 partial 文件（流程 / 指令执行 / 表现胶水），新增地图角落出生点回归用例，测试 6/6 通过。
- 2026-11-29：**M2 指令层完成** —— `Core/Orders` → `Core/Commands`（带 `MatchId/Turn/Seq`）；`CommandMsg` 不再携带 `PlayerId`，身份由服务端按连接反查（修 B-09）；服务端做对局/回合/序号三重校验并丢弃过期与重复包；顺带修 B-02、B-04、B-10；EditMode 测试 5/5 通过。
- 2026-11-29：**M1 架构搬迁完成** —— `Model/` → `Core/`（`SparkAge.Core`，`noEngineReferences` 强制零引擎）、消息 → `Protocol/`（新增 `WorldSync`）、`Config` 独立程序集；`GameState.Init(seed)` 去掉对 `NetworkMgr` 的依赖；Unity 2022.3 batchmode 编译零错误。
- 2026-11-29：删除 `docs/` 下 6 份过期设计文档（design / networking / notes / progress / sync-design / tech），避免与新架构判断冲突。
- 2026-11-29：新增 `AGENTS.md`（协作契约）与本清单。
