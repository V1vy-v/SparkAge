# AGENTS.md — 星火纪元（SparkAge）

> 本文件是本项目的**唯一协作契约**。开始任何任务前先读它，再读 [TODO.md](TODO.md)（缺陷与待办）。
> 若本文件与代码冲突，以本文件为准并向用户指出代码需要修正。

## 项目概览

- **名称**：星火纪元（SparkAge）
- **类型**：Unity 游戏（PC / Windows 为主）
- **它是什么**：简化版《文明6》风格的六边形回合制 4X 联机 Demo，2–4 人（真人 + AI 混编），Host 权威。面向求职作品集与面试演示，重点是**回合制状态机 + 联机同步链路**，不是内容量。

## 目标（当前优先级，按顺序）

1. 把核心架构从 MVC（`GameController` 上帝类 + 事件中心驱动 View）迁移为「**模拟核心 / 复制层 / 会话层 / 表现层**」四层，迁移期间 Demo 必须始终可运行。
2. 打通**存档与恢复**、**断线重连**（会话令牌 + 全量快照；增量补传经评估后不做，见 [docs/decisions.md](docs/decisions.md)）。
3. 打通**表现同步**：一条消息同时驱动状态与演出，动画可重放、可跳过、不阻塞输入。

> Gameplay 新内容（地块改造、建筑、科技树等）**暂缓**；只在为上述三条服务时才动规则层。

## 技术栈

- Unity **2022.3.62f3**（LTS），C#
- 渲染：URP（`com.unity.render-pipelines.universal` **14.0.12**）
- 输入：**Unity Input System 1.14.2**，Player Settings → Active Input Handling = **Both**
  （保留旧系统给 UGUI 的 `StandaloneInputModule` 兜底；业务代码只认 `Client/Input/InputReader`，不直接调输入 API）
- UI：UGUI + TextMeshPro **3.0.7**
- 联机：**Mirror**（源码内嵌于 `Assets/Mirror`，非 Package Manager 安装）
- 多开调试：**ParrelSync**（`Assets/ParrelSync`）
- 序列化：`com.unity.nuget.newtonsoft-json` 3.2.1 可用
- 配置：ScriptableObject

坚持以上版本与选型。若发现内容过时，**说明并询问**，不要悄悄升级或替换。

## 命令

- 打开项目：Unity Hub → Add → 选择项目根目录（不要用别的 Unity 版本打开）
- 运行：打开 `Assets/Scenes/BeginScene.unity` 按 Play（入口脚本 `Main`）
- 联机联调：`Tools > ParrelSync > Clones Manager` 新建 1–3 个克隆实例；主实例建房（Host），克隆实例输入 `127.0.0.1` 加入
- 测试：Window > General > Test Runner（EditMode；测试在 `Assets/Editor/Tests`，35 个用例覆盖 Hex/寻路/可达/游戏状态/配置/存档/重连/协议/指令路由）
- 构建：File > Build Settings → Windows x86_64 → 输出到 `Build/`
- 编译检查（无需关闭编辑器）：
  `dotnet build SparkAge.Client.csproj -v q`（Unity 生成的 csproj，逐个构建 Core/Protocol/Config/Server/Client/Assembly-CSharp 即可，约 2 秒/个）
- 完整校验（含 EditMode 测试，需要先关闭编辑器）：
  `Unity.exe -batchmode -nographics -runTests -testPlatform EditMode -projectPath . -testResults Logs/tests.xml -logFile Logs/tests.log`

> 我（AI）无法替你点 Play，也无法看画面。需要验证运行结果时，请给出日志或截图；我也可以读 `Logs/Player.log`。

## 架构约定（最重要的一节）

### 目标分层（程序集）

```text
Core       纯 C#：世界状态 + 规则 + 命令            → SparkAge.Core.asmdef（noEngineReferences）
Protocol   线上格式与同步桥：NetworkMessage + WorldSync → SparkAge.Protocol.asmdef（→ Core, Mirror）
Config     ScriptableObject → Core 纯数据            → SparkAge.Config.asmdef（→ Core）
Server     指令执行、权威会话、存档                  → SparkAge.Server.asmdef（→ Core, Protocol）
Client     连接、输入、表现、UI、AI 编排             → SparkAge.Client.asmdef（→ 以上全部 + Mirror）
Bootstrap  启动装配（Main + Assembly-CSharp）        → 待建：按参数决定 Host/DS/Client
```

目录：`Assets/Scripts/{Core,Protocol,Config,Server,Client}`，五个 asmdef 已全部落地；
`Assembly-CSharp` 只剩 `Main.cs`（组合根）。

依赖方向（编译期强制）：`Client → Server → {Protocol, Config} → Core`，`Client` 另可直接引用 `Protocol/Config/Core`。
**Server 不能引用 Client**——服务端要用的东西必须下沉到 Core/Protocol/Server。

### 目录约定

```text
Assets/Configs/{Character,City,Map,Unit}   ScriptableObject 条目（不放代码目录）
Assets/Configs/GameConfig.asset            配置索引：指向全部条目，场景里只引用它
Assets/Scripts/Core/{Hex,Map,Units,Cities,Players,StaticInfos,Commands,Rules}
Assets/Scripts/Protocol
Assets/Scripts/Config                      只放 .cs 与 asmdef
Assets/Scripts/Server
Assets/Scripts/Client/
├── Controller/{Ai,Network}                流程、网络、AI 编排
├── Input/                                 InputReader（唯一的输入入口）
├── Presentation/                           GamePresenter（Hint → 事件/UI）
├── Framework/{EventCenter,Hex}             事件中心、Hex 表现工具
├── View/{Camera,Map,Units,Cities}          世界表现，一个子系统一个目录
└── UI/{Core,Panels,Widgets,World}          UIManager/BasePanel、面板、控件、世界血条
```

命名：表现层用 `XxxView`，面板用 `XxxPanel`，UI 控件用 `XxxWidget`/`XxxItem`，服务端服务用 `XxxService`/`XxxExecutor`。

### 依赖与边界

- 依赖方向**单向**：`Bootstrap → {Server, Client} → {Protocol, Config} → Core`。禁止反向引用。
- `Core` 不允许出现 `UnityEngine`、`MonoBehaviour`、`Time.deltaTime`、`Transform` —— 已由 `SparkAge.Core.asmdef` 的 `noEngineReferences: true` **在编译期强制**，而不是靠自觉。
- `Protocol` 是 Core 与线上格式之间**唯一的桥**（`WorldSync`），Core 不认识任何消息类型；新增同步字段时改 Protocol，不要改 Core 去迁就消息。
- **唯一改状态的入口是 Command**：客户端只提交意图，服务端负责校验与执行。
- View / UI 不得直接改状态，只能通过 Command。
- 事件中心只用于**表现层内部**广播；不要再用它当跨层通信总线。

### 迁移策略（藤蔓式，禁止推倒重写）

- ✅ M1（2026-11-29）：`Model/` → `Core/`、消息 → `Protocol/`、`Config` 独立程序集，`Core` 已与引擎/Mirror 隔离。
- ✅ M2（2026-11-29）：`Orders` → `Core/Commands`（带 `MatchId/Turn/Seq`），`CommandMsg` 不携带 `PlayerId`，身份一律由服务端按连接反查；服务端做对局/回合/序号校验。
- ✅ M3（2026-12-03）：规则在 `Core/Rules/BoardRules`、指令执行在 `Server/CommandExecutor`、表现翻译在 `Client/GamePresenter`；阶段与结算状态抽到 `Client/GameFlow`；`EventCenter.Reset()` 让事件总线按"一局"划分作用域。
- 新代码一律写在目标分层；旧 MVC 代码只做 [TODO.md](TODO.md) 里的必要修补，不顺手加功能。

### 网络同步专项

- **服务端权威**：客户端发出去的是意图，不是状态。
- 每条同步消息携带 `MatchId` / `Turn`（或 `ServerTick`）/ `Seq`；应用端**幂等**、可去重、可丢弃过期包。
- **重连**：客户端持 `SessionToken`（PlayerPrefs 持久化）→ 重连时随 `PlayerNameMsg` 上报 → 服务端 `SlotRegistry.TryReconnect` 找回原槽位（掉线期间槽位保留，令牌为空才允许新人加入）→ 回 `PlayerIdMsg{ Reconnecting = true }`（客户端据此直接回对局，不弹房间）+ `SnapshotMsg` 全量快照 → 客户端 `GameController.ApplySnapshot` 整体重建世界。重连耗尽（6 次 × 2.5 秒）或主机消失 → `NetworkMgr.SessionLost` → 自动回大厅。重连时清空该玩家的指令序号，否则新指令会被判为过期而静默丢弃。增量补传经评估不做（全量快照即当前状态）。
- **存档**：只在服务端写。快照包含 `SchemaVersion` + 地图 Seed + RNG 状态 + 全部实体；升级必须写迁移函数，不做隐式兼容。
- **表现**：由「旧状态 → 新状态」的 diff 加显式 Hint 生成演出；演出进队列，可中断、可加速、可跳过，绝不阻塞输入与下一次同步。
- **安全**：`PlayerId` 必须由网络连接绑定推导，**绝不信任消息里自称的 PlayerId**（已在 M2 修复：身份一律由连接反查）。
- **消息处理器不要抛异常**：Mirror 的 `NetworkClient.exceptionsDisconnect` 默认开启，处理器里任何异常都会被判定为恶意/损坏消息并**直接断开连接**，症状是"玩得好好的突然开始重连"。所有网络消息入口用 try/catch 包住并打日志（`NetworkMgr.LogHandlerError`），表现层的空引用不要升级成掉线。
- **调试快捷键**（仅主机、Editor/Development Build）：`F9` 让所有 AI 出局、城市移交本机玩家，用于验证结算面板。

## 当前代码现状（legacy，务必注意）

- `Assets/Scripts` 已完成程序集拆分：`Core`（纯规则）、`Protocol`（消息 + WorldSync）、`Config`（SO 装配）、`Server`（`SlotRegistry` 槽位/身份映射、`CommandRouter` 对局与序号校验、`GameServer` 状态+执行器、`CommandExecutor`）、`Client`（连接/输入/表现/UI/AI 编排）。
- **本地持久化按实例隔离**：`Client/InstanceIdentity` 用应用路径哈希生成实例后缀（同一路径双开时自动加 `-2`/`-3`），昵称/音量/会话令牌与存档目录都挂在它下面；需要固定身份时用 `-instance B` 覆盖。旧的无后缀数据在首次运行时自动迁移。
- `GameController` 现在只剩门面职责：流程与装配在 `GameController.cs`，指令入口在 `GameController.Commands.cs`（转发给 `Server.CommandExecutor`），网络消息入口在 `GameController.Presentation.cs`（转发给 `Client.GamePresenter`）。
- 新的表现逻辑写进 `Assets/Scripts/Client/Presentation/GamePresenter.cs`；新的规则逻辑写进 `Assets/Scripts/Core/Rules/`。
- **不要继续往 `GameController` 里加逻辑**，也不要在 `Core` 下新增 `MonoBehaviour` 或引用 UnityEngine；新规则进 `Core/Rules`，新表现进 Client。
- 测试在 `Assets/Editor/Tests`（EditMode）。新增规则逻辑优先补用例，纯逻辑测试不需要进 Play 模式。
- 第三方目录不可改：`Assets/Mirror`、`Assets/ParrelSync`、`Assets/TextMesh Pro`、`Assets/Plugins`。
- 生成物不可改、不可提交：`Library/`、`Temp/`、`obj/`、`Logs/`、`Build/`、`UserSettings/`。
- 项目内没有内置提示词文档；`docs/` 下的旧设计文档已于 2026-11-29 删除，勿再引用。

## 如何与我协作

- 改动超过 2 个文件或涉及架构时：先用几条要点列计划，**等确认**再动手。
- 小修小补直接做，做完给结论：改了什么 / 为什么 / 怎么验证 / 影响面。
- 对 API、版本、文件路径不确定时，**查证后说明**，不要猜；查不到就明确说查不到。
- 一次只做被要求的范围，不顺手重构无关代码、不顺手改格式。
- 注释与回复用中文；标识符用英文；日志用英文短句。
- 需要我在编辑器里操作的步骤，写成「点哪里 → 填什么」的清单。

## 始终

- 使用 `2022.3.62f3` 的 API，对照该版本核对，不使用更新或更旧的写法。
- Inspector 字段用 `[SerializeField] private`，不用 `public` 字段。
- 在 `Awake`/`Start` 缓存组件引用，不在 `Update` 里 `GetComponent`。
- 明确告诉我：脚本挂在哪个 GameObject、Inspector 要赋什么值。
- 修改网络协议时，同时更新收发两端与消息定义，保持向后兼容或明确写出版本号。

## 绝不

- 除非用户要求，不手动编辑 `.unity` / `.prefab` / `.asset` / `.meta`；改为给出编辑器操作步骤。
- 不在编辑器外移动、重命名、删除资源（会破坏 GUID 引用）；**删除任何文件前先问**。
- 不添加许可证不明的插件或素材；不新增依赖/服务/付费 API 而不先问。
- 不把密钥、令牌、密码写进代码、文档、日志或提交；不提交 `.env`。
- 不 `git push`、不 `git reset --hard`、不强制推送。
- 不把未完成的半成品留在主分支可运行路径上（重构要留可运行中间态）。

## 部署

- 目标平台：TODO（当前仅本地演示构建，发布平台未定）
- 发布目录：`Build/`（该目录之外不发布）

## 安全规则

- 破坏性操作（删文件、重置 git、覆盖存档格式）**先确认**，并说明回滚方式。
- 只部署 `Build/`；绝不暴露项目根目录、存档数据或配置文件。
- 存档文件解析要防御：损坏或版本不匹配时给出可读错误，不要崩溃。

## 记忆与备份

- 项目知识入口：`AGENTS.md`（规则）+ `TODO.md`（缺陷与路线图）+ `README.md`（对外说明）。
- 重要技术决策追加到 `docs/decisions.md`（不存在则新建），格式：日期 / 决策 / 原因 / 考虑过的替代方案。
- 每完成一个可运行步骤提交一次，提交信息写清“做了什么、为什么”；经用户同意才推送。
- 用户两次纠正同一个错误时，主动提出把该规则补进本文件。

## 完成定义

- 能在 2022.3.62f3 下编译通过，进入游戏跑通相关流程，无新增报错与新警告。
- 只完成被要求的范围，diff 里没有顺手改动。
- 行为或规则有变化时，`AGENTS.md` / `TODO.md` / `README.md` 同步更新。
