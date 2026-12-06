# 星火纪元（SparkAge）

简化版《文明6》风格的六边形回合制 4X 联机 Demo：2–4 人（真人 + AI 混编），Host 权威。
重点是**回合制状态机 + 联机同步链路**（指令权威、增量广播、全量快照、断线重连、存档恢复），不是内容量。

## 技术栈

| 项 | 选型 |
|---|---|
| 引擎 | Unity **2022.3.62f3** LTS，URP 14.0.12 |
| 语言 / UI | C#、UGUI、TextMeshPro 3.0.7 |
| 联机 | **Mirror**（源码内嵌 `Assets/Mirror`），KCP 传输 |
| 输入 | Unity Input System 1.14.2（Active Input Handling = Both） |
| 配置 | ScriptableObject（`Assets/Configs/GameConfig.asset` 索引全部条目） |
| 序列化 | Newtonsoft.Json（存档） |

## 运行

- 打开 `Assets/Scenes/BeginScene.unity`，按 Play（入口脚本 `Main`）
- 联机：主实例「创建游戏」，另一实例「加入游戏」输入 `127.0.0.1`
- 多开：`Tools > ParrelSync > Clones Manager` 新建克隆；或直接复制打包目录（不同安装路径会得到独立的本地存档与身份）
- 测试：Test Runner → EditMode，或关闭编辑器后
  `Unity.exe -batchmode -nographics -runTests -testPlatform EditMode -projectPath . -testResults Logs/tests.xml -logFile Logs/tests.log`

## 玩法

程序化六边形地图（确定性 Seed）→ 选角色进房间 → 回合内移动/攻击/建城/造兵 → 结束回合交给下一位 →
城市被攻陷或玩家全灭时判定胜负。AI 与人类共用同一条指令与广播链路。

## 联机同步设计（核心）

### 1. 服务端权威 + 指令模式

```
客户端：只提交意图（CommandMsg），不带 PlayerId
服务端：按连接反查身份 → 校验对局/回合/序号 → 执行 → 广播增量
```

- **身份由连接推导**（`SlotRegistry.PlayerIdOf`），绝不信任消息里自称的 PlayerId
- 每条指令带 `MatchId` / `Turn` / `Seq`：跨局包丢弃、过期包丢弃、重复包幂等
- 指令被拒时回 `TipMsg` 说明原因，不静默失败

### 2. 增量广播

```
GameUpdateMsg {
    Delta  { turnNumber, curPlayer, UnitDatas, CityDatas, PlayerDatas }
    Hint   { 表现指令：移动/攻击/建城/造兵/结束回合… }
    IsGameOver, WinnerId
}
```

- 状态与演出**同一条消息**下发，客户端先应用状态再播表现
- 主机自己执行的指令不走网络回环，走 `PresentLocal` 同一套表现逻辑
- 网络数据一律按不可信处理：脏字段跳过并打 `[Sync]` 日志，不让异常演变成掉线

### 3. 全量快照

`GameSnapshot`（`SchemaVersion` + 地图 Seed + 全部地块 + 实体 + 回合/当前玩家）：

- **存档**：主机暂停面板保存，每槽一文件 + `index.json`，8 个槽位上限
- **读档**：加载后进房间，槽位信息按存档锁定，人类玩家全部就绪后开局
- **重连**：服务端直接下发快照，客户端整体重建世界（清空视图再铺，不做合并）
- 版本高于当前 `SchemaVersion` 直接拒绝并给出可读错误

### 4. 断线重连

```
客户端持 SessionToken（PlayerPrefs，按实例持久化）
  ↓ 掉线
服务端 SlotRegistry.MarkDisconnected：槽位保留、令牌保留、Ready 置 false
  ↓ 客户端每 2.5 秒重试（最多 6 次）
服务端 TryReconnect(令牌)：命中槽位 → 改绑新连接（旧连接自动踢掉）
  ↓
PlayerIdMsg{ Reconnecting = true } → 客户端直接回对局场景（不弹房间）
SnapshotMsg（全量快照）        → ApplySnapshot 重建世界 + 镜头对准自己的单位
```

- 对局中拒绝新玩家加入（只有持令牌的老玩家能回来）
- 重连后清空该玩家的指令序号记录，否则新指令会被判为过期而静默丢弃
- 重连耗尽（约 15 秒）或主机消失 → `SessionLost` → 自动回大厅并清理血条/面板/音乐

### 5. 掉线玩家的回合

主机侧检测当前玩家是否在线：

- 本局第一次轮到他：给 20 秒宽限（等他重连）
- 同一局再次轮到他仍未回来：**立即跳过**
- 他重连回来后重新获得宽限

跳过即由服务端代发 `EndPhaseCommand`，与 AI 走同一条执行/广播路径。

### 6. 协议版本

`ProtocolInfo.Version` 随消息结构变更递增，握手（`PlayerNameMsg`）时校验；
不一致直接拒绝并提示，避免两端按不同布局解析出垃圾数据。

## 架构

```text
Assets/Scripts
├── Core        纯 C#：世界状态 + 规则 + 指令（noEngineReferences，编译期禁止引用 UnityEngine）
├── Protocol    线上格式与同步桥：NetworkMessage / WorldSync / DtoMapper
├── Config      ScriptableObject → Core 纯数据
├── Server      指令执行、槽位与身份、对局校验、存档
├── Client      连接、输入、表现、UI、AI 编排
└── Main.cs     组合根（Assembly-CSharp）
```

依赖方向（asmdef 强制单向）：

```text
Client → Server → { Protocol, Config } → Core
```

关键不变量：

- 唯一改状态的入口是 **Command**；View / UI 不直接改状态
- `Core` 不出现 `UnityEngine` / `MonoBehaviour` / `Time`，由 asmdef 在编译期强制
- `Protocol` 是 Core 与线上格式之间唯一的桥（`WorldSync`），Core 不认识消息类型
- 事件中心只用于表现层内部广播，不做跨层通信

## 测试

EditMode 用例 **35 个**，覆盖：

| 测试类 | 覆盖点 |
|---|---|
| `HexCoordTests` / `FindPathTests` | 六边形坐标、距离、寻路 |
| `GameStateTests` | 可达范围、地形阻断、出生点边界 |
| `ConfigTests` | 配置索引接线与校验 |
| `SnapshotTests` | 快照往返、旧版本回退、版本过高拒绝 |
| `ReconnectTests` | 令牌重连、槽位保留/释放、重置失效 |
| `ProtocolTests` | 协议版本兼容判定 |
| `CommandRouterTests` | 序号去重、重连后可重启序号 |
| `DebugCommandTests` | 调试指令：AI 出局与城市移交 |

## 已知限制

| 项 | 说明 |
|---|---|
| 增量补传 | 未做。重连下发全量快照（约 26 KB），正确性不受影响 |
| 主机迁移 | 未做。主机即服务端，主机退出即对局结束，客户端自动回大厅 |
| 表现队列 | 未做。回合制为单命令单动画，无并发演出需求 |
| 账号系统 | 无注册登录。身份 = 昵称 + 会话令牌，令牌仅用于找回槽位 |
| 内容量 | 单位两种、地形四种，无科技树/建筑/地块改造 |

## 目录速查

```text
Assets/Configs/{Character,City,Map,Unit}   ScriptableObject 条目
Assets/Scripts/{Core,Protocol,Config,Server,Client}
Assets/Editor/Tests                        EditMode 用例
Assets/Scenes/{BeginScene,GameScene}.unity
```
