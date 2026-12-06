# 星火纪元（SparkAge）— 项目介绍

**技术栈**：Unity 2022.3 LTS（URP）、C#、UGUI + TextMeshPro、Mirror（KCP）、ScriptableObject、Newtonsoft.Json、Unity Input System

**架构分层**：按 asmdef 强制单向依赖拆成 `Core`（纯 C# 世界状态与规则，`noEngineReferences` 编译期禁止引用 UnityEngine）、`Protocol`（网络消息与状态同步桥）、`Config`（SO 静态配置）、`Server`（指令执行、槽位身份、存档）、`Client`（连接、输入、表现、UI、AI 编排）。依赖方向 `Client → Server → {Protocol, Config} → Core`，规则层可脱离引擎在 EditMode 下直接测试。

**地图与寻路**：使用轴向坐标实现六边形网格、距离与范围计算，通过值噪声 + Seed 生成确定性地形；基于每格地形移动消耗实现 A* 寻路，统一处理可达范围、单位移动与攻击寻路判断。

**配置注入**：ScriptableObject 管理角色、单位、城市与地图等静态配置，由一个 `GameConfig` 资产统一索引、`ConfigMgr` 校验后装配成 `StaticInfo` 注入 Core；局内配置（玩家、角色、地图）由 `StartGameMsg` 构建，与静态配置分离。

**联机同步**：Host 权威。客户端只上传意图（`CommandMsg`），服务端按连接反查身份（不信任消息里自称的 PlayerId），经对局 / 回合 / 序号三重校验后执行，再以 `GameUpdateMsg`（状态增量 + 表现 Hint）`SendToAll` 广播；应用端幂等，可丢弃跨局包、过期包与重复包。指令被拒时回 `TipMsg` 说明原因。

**存档与断线重连**：服务端按 `SchemaVersion` + 地图 Seed + 全量地块 + 实体生成快照，每槽一文件并维护索引，支持暂停保存、读档进房间（槽位信息锁定）。重连走会话令牌：掉线时保留槽位与令牌，重连时校验令牌、接管旧连接，并下发全量快照由客户端整体重建世界；掉线玩家的回合首次宽限 20 秒、之后立即跳过，避免整局停摆。协议版本在握手阶段校验，结构不兼容直接拒绝，避免两端静默解析错位。

**AI**：`AiDecider` 按优先级生成指令，`AiDriver` 用协程驱动执行，完全复用人类玩家的指令校验与广播链路，无特权分支。

**表现**：`GamePresenter` 把服务端下发的 Hint 翻译成事件与 UI 刷新，事件中心只在表现层内部广播；单位生成与销毁、城市建立与易主、移动与攻击、血条跟随均由事件驱动，View / UI 不直接修改状态。

**测试**：35 个 EditMode 用例覆盖六边形坐标、寻路与可达范围、游戏状态、配置接线、存档往返与版本迁移、令牌重连、协议版本、指令路由与序号去重。
