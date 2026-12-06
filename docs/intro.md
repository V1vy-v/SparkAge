# 星火纪元（SparkAge）

Unity 2022.3 LTS · C# · Mirror · URP ｜ 六边形回合制 4X 联机 Demo，Host 权威

- **架构**：`Core` / `Protocol` / `Config` / `Server` / `Client` 五程序集，asmdef 强制单向依赖；`Core` 零引擎引用，规则可脱离 Unity 测试。
- **地图**：轴向坐标六边形 + 值噪声/Seed 确定性生成；按地形消耗 A* 寻路，统一可达范围与攻击判定。
- **联机**：客户端只发意图（`CommandMsg`），服务端按连接反查身份并做对局/回合/序号校验，广播 `GameUpdateMsg`（增量 + 表现 Hint），应用端幂等、可丢过期包。
- **存档与重连**：快照（SchemaVersion + Seed + 全量实体）多槽位；令牌找回槽位 → 全量快照重建世界；掉线回合首次宽限 20 秒、之后跳过；协议版本握手，不兼容直接拒绝。
- **AI 与表现**：`AiDecider` + `AiDriver` 复用人类指令链路；`GamePresenter` 把 Hint 翻译成事件驱动视图。
- **测试**：35 个 EditMode 用例。
