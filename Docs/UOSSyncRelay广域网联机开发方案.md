# ToyRoom 广域网联机开发方案 · UOS Sync Relay

**R1-C 已通过主工程同机建房和按码加入测试。** 2026-12-26 在 `main` 的 `25fe5a6` 工作区接入现有应用 `ShooterGame`。异网双机测试待做，详见 [NGO 多人联机开发进度](NGO多人联机开发进度.md)。

## 1. 首版目标和边界

两名玩家使用同一版本的 Windows 客户端，分别连接家庭宽带和手机热点。房主创建广域网房间并分享房间码，朋友凭码加入。双方能确认名单与装扮，共同完成对局，看到一致的团队成绩，返回菜单后还能再次组队。

- **房主继续运行游戏。** 房主负责敌人、伤害、波次、计分和结算。Netcode for GameObjects（NGO）同步状态。广域网由 UOS 的 `RelayTransportNetcode` 接入中继，局域网沿用 `UnityTransport`。参考 [Sync 服务模式](https://uos.unity.cn/docs/sync/concept.html)。
- **保留离线功能。** 单机、UDP 搜房和 IP 直连都能在断开互联网时使用。仅在选择广域网后初始化中继。本方案通过 UOS APP 配置，无需先关联国际版 Unity Cloud 项目、安装国际版联机包或实现 UGS 匿名登录。
- **首版建议 4 人含房主。** 建房请求、界面和 NGO 审批共用总人数上限。局域网仍沿用现有规则。先实现房间码进房，首版只允许开局前加入。房主退出后结束本局。
- **区分房间码与密码。** `RoomCode` 用于查找房间，`JoinCode` 是私密房间的密码。原型先用公开房验证房间码，公开房可能被列出，不能承诺仅凭邀请进入。私密房、公开列表、快速加入列为扩展项。房主迁移、断线续局和中途加入另行规划。

## 2. R0 第一阶段 · 创建应用并验证官方示例

**2026-12-26 实测记录**　组织 `DJT-4`，应用 `ShooterGame`，房间配置 `default-room-profile`，微型，最长 60 分钟，空房 300 秒。独立测试工程已移至回收站。以下 R0 步骤用于复现，无需重新建应用。

- Unity 2022.3.62f3c1、NGO 1.12.2、UTP 1.5.0、Launcher 2.10.7、Sync Relay 1.2.9、KCP 依赖 1.0.4。Windows 独立进程使用 UTP，经云中继建房、按码查询加入、客户端离开、另一进程搜房加入均成功。
- 首次直接写坐标未通过。复测在隔离刚体干扰后连续驱动角色，双方均收到对方的位置与朝向变化。两次客户端到中继的 RTT 采样为 54 和 47 毫秒。此项未覆盖真实键盘操作、异网质量或 ToyRoom 战斗。
- 两轮房间均回查为 `Closed`。首轮先关闭云房间导致 NGO 报传输失败。复测保留房间 ID，房主先关闭 NGO，再请求关闭云房间，未再出现该提示。移除测试脚本后，手动包构建 0 错误、0 警告，仅做启动检查。
- 试用余额、异网双机和交换房主仍待核实。按当前开发顺序，异网验证放在 R1 主工程双机测试中补做。

### R0-A　创建 UOS APP 与房间配置

1. 从 [UOS 官网](https://uos.unity.cn/) 登录，进入开发者平台。选择组织 `DJT-4`，在已有项目列表中打开 `ShooterGame`。这是 ToyRoom 使用的 UOS 应用。见 [创建 UOS APP](https://uos.unity.cn/docs/others/create-uos-app.html)。
2. 先看账号试用余额和 [Sync 计费规则](https://uos.unity.cn/docs/bill/uos-price.html)。**新用户试用额度为 50 个房间，耗尽后自动转正式计费。** 试用仅供开发测试。账号已无试用额度或页面要求付费时，先核对预算再建房。
3. 在该应用下打开 Sync，选择 **Relay** 中继模式，按页面提示试用或启用。进入「配置」，优先复用适合测试的房间配置。没有时创建 `ToyRoom-Test`，先选微型，确认容量和负载符合两人测试。房间最长存续时间须覆盖等待和对局，空房超时建议保留非零值。记录两项的实际值及单位。
4. 找到「房间配置 ID」（`Room Profile UUID`），留在本机供示例使用。它对应一套房间模板，多局可以共用。每局的 `RoomCode` 要到成功建房后才能取得。若网页未显示配置入口，可先完成 R0-B 的应用关联与服务启用，再回到网页查看。

**完成标志**　开发者平台能进入正确的应用，Sync Relay 已启用，有一条可用的房间配置。只需记录应用名、配置名、规模与超时，不在文档、截图或聊天中发送密钥。

### R0-B　安装 Launcher 与 SDK

1. 在 Unity Hub 用 `2022.3.62f3c1` 新建独立 3D 测试工程 `ToyRoom-RelayTest`，放在正式工程目录之外。它可以关联上一步创建的同一个 UOS APP。
2. 在 `Window > Package Manager` 点 `+`，选 `Add package by name`，安装 `com.unity.netcode.gameobjects`，版本填 `1.12.2`。核对 Transport 实际解析版本，尽量与 ToyRoom 一致。
3. 再点 `+`，选 `Add package from git URL`，填入下方地址。等待编译结束。

   ```text
   https://cnb.cool/unity/uos/UOSLauncher.git
   ```

4. 打开 `UOS > Open Launcher`，点 `Link App`。优先用 `By Unity project`，选组织 `DJT-4` 和 `Select an existing`，选中 `ShooterGame` 后关联。若项目不在列表中，核对账号和组织。也可选 `By App ID/Secret`，从官网应用「设置」页将三个字段仅填入本机 Launcher。核对关联后显示的应用名和 ID，避免误建第二个应用。
5. 在 Launcher 找到 **Sync - Relay**。未启用时点 `Enable`，随后点下载按钮安装 SDK 和依赖。完成后检查 Console、包清单和锁文件。记录实际版本，保留首条编译错误供排查。参考 [Launcher 教程](https://uos.unity.cn/docs/others/launcher.html)。

| 核对项 | 已查到的版本信息 | 验证重点 |
| --- | --- | --- |
| ToyRoom | Unity `2022.3.62f3c1`、NGO `1.12.2`、Transport `1.5.0`、Collections `1.2.4` | 对照 [manifest.json](../Packages/manifest.json) 和 [packages-lock.json](../Packages/packages-lock.json)，先保持现有版本。 |
| [UOS Launcher](https://cnb.cool/unity/uos/UOSLauncher) | 核对时为 `2.10.7`，提交 `76a5a7e`，要求 Unity 2021.3 起 | 主工程已安装并关联 ShooterGame。 |
| [UOS Sync Relay SDK](https://cnb.cool/unity/uos/SyncRelaySDK) | 核对时为 `1.2.9`，提交 `e317a9d`，包名 `cn.unity.uos.sync.relay` | 官方示例推荐 NGO 1.3.1 起，[问答](https://uos.unity.cn/docs/sync/qa.html) 列出 UTP 1.x 和 2.x。先测 UTP，确认 SDK 依赖能编译并完成 Windows 构建。 |

上表只说明仓库和文档信息。Git 地址跟随上游更新，以实际安装的包版本和提交号为准。核对 Launcher 生成的 `Assets/Resources/UOSSettings.asset`、`Assets/Editor/UOSEnvironments.asset` 等文件。含凭据的配置留在本地，提交前检查变更，避免把服务密钥提交到仓库或随客户端分发。

### R0-C　运行官方 NGO 示例

1. 通过 Launcher 或 Package Manager 导入 `Sync Relay Netcode Demo`，打开 `Assets/Samples/UOS Sync Relay/<版本>/Sync Relay Netcode Demo/Scenes/SampleScene.unity`。如有提示，导入 TMP Essentials。
2. 选中带有 `NetworkManager` 的对象，将 `Network Transport` 指向 `RelayTransportNetcode`。在此组件的 `Room Profile UUID` 填入 R0-A 的房间配置 ID，选择 UTP。保存测试场景，将其设为测试工程 Windows 构建的首场景。见 [官方 Netcode 示例](https://uos.unity.cn/docs/sync/relay-netcode.html)。
3. 在 `File > Build Settings` 选择 Windows，勾选示例场景并构建。回到编辑器点 Play，选 `Create Host`，等 Console 出现 `Connect To Relay Server Succeed`。启动构建出的 EXE，点 `Join Game as Client`。仅保留一个测试房间。示例 1.2.9 会选择列表中首个可加入的房间，此处尚未验证按码进房。
4. 两边分别用 W/S 移动、A/D 旋转，验证都看到两个角色及对方动作。退出后观察空房回收，避免反复建房消耗额度。若失败，先检查两端应用、配置、协议和版本一致，再看首条错误。
5. 用相同构建在两台电脑上复测，一台走宽带，另一台走手机热点。交换房主，记录网络、建房和进房耗时、掉线及同步情况。同机双开只证明示例流程正常。

**验收范围**　同机示例验证后开始接入 ToyRoom。异网同步、交换房主和试用余量单独跟踪，正式游戏的按码加入、切场和战斗仍待验证。

## 3. R1 第二阶段 · ToyRoom 最小联机

**目前入口**　从大厅选择「广域网」，点击「创建房间」。房间码出现后，点击旁边的「复制」发给好友。来宾选择「广域网」和「输入房间码」，粘贴后按回车或点击「加入房间」。连接时按 Esc 可取消。房主通过「解散房间」结束会话，再切回局域网。请在退出 Play 前先解散，强制退出时云房间可能需要等空房回收。

**实现边界**　大厅启动时生成模式切换按钮和复制按钮，沿用现有按钮的动效、音效。仅提交广域网请求时添加中继组件。房间为公开房，命名空间 `ToyRoom-v1`，上限含房主 4 人。客户端查询房间状态，房主在 NGO 审批时拦截已开局的请求。云端 Running 状态切换、满员并发与完整战斗仍待后续验证或开发。

**同机复测**　建房超过 2 分钟后，克隆凭原码再次加入成功。关房成功后，旧码被拒绝。两端切回 LAN 后，IP 直连和 UDP 搜房通过。仍须补做 Windows 构建、异网双机与交换房主测试。

### R1-A　安装依赖并保留局域网

1. 保存主工程当前改动。安装前用主工程和 `ToyRoom_clone_0` 分别验证局域网搜房、IP 直连、开局和退出。再关掉克隆编辑器，保留主工程。单机双开直连可用 `127.0.0.1`。
2. 查看 [.gitignore](../.gitignore) 的 UOS 条目。主工程执行 R0-B 第 3 至 5 步，选 `DJT-4` 下已有的 `ShooterGame`，安装 Sync - Relay 及 KCP。保留现有 NGO 和 UTP，不导入官方示例，不替换大厅的默认传输组件。记录实际包版本和锁文件变更。
3. 当前克隆共享 Assets 和 ProjectSettings，但 Packages 是独立目录。主工程编译成功后，在 `ParrelSync > Clones Manager` 对该克隆点 `Sync Packages Folder`。这会替换克隆的 Packages，先确认没有要保留的独立改动。再用 `Open in New Editor` 打开克隆。
4. 确认两个编辑器均无编译错误。重复安装前的 LAN 测试，并做一次 Windows 构建。记录测试结果，区分同机与两台电脑。

### R1-B 至 R1-D　按顺序实现

- **R1-B 传输选择。** 在 `LobbyManager.OnCreateRoomClick` 和 `JoinEndpoint` 中显式选择原有 `UnityTransport`，并在 `HandleServerStarted` 中限制只有 LAN 房主启动 UDP 应答。复测原来的两个 LAN 入口。
- **R1-C 建房和按码加入。** 按 3.1 至 3.3 接入房间服务、连接状态和最小界面。先测两端都能进入同一个大厅，且 LAN 搜房看不到中继房间。
- **R1-D 离房和异网验收。** 保存本局房间 ID，停机后关闭自己创建的云房间。用相同构建完成第 5 节 R1 的双机验收。单独记录尚未通过的项目。

### 3.1 代码分工

| 位置 | 计划改动 |
| --- | --- |
| [UosRoomService.cs](../Assets/ShooterGame/Scripts/Network/Relay/UosRoomService.cs) | 封装玩家标识、UOS 建房、按码查询、超时和回调。保留原有昵称和睡衣存档。每个服务实例生成独立玩家 ID，同机多开也不重复。该 ID 仅用于区分玩家，不能作为可信账号凭证。 |
| [LobbyManager.cs](../Assets/ShooterGame/Scripts/Managers/LobbyManager.cs) | 统一管理连接模式、互斥、审批及 NGO 启动。仅 LAN 房主在 `HandleServerStarted` 启动 UDP 应答。保留 `JoinEndpoint` 的 IP 加入逻辑。 |
| [LobbyView.cs](../Assets/ShooterGame/Scripts/UI/Panels/LobbyPanel/LobbyView.cs) 和 [LobbyScene](../Assets/Scenes/LobbyScene.unity) | 增加模式选择、建房、房间码复制和输入。云请求期间显示当前步骤，避免 `Update()` 在 NGO 尚未监听时误判连接失败。广域网不显示 LAN 搜房警告。 |
| [LanRoomBrowser.cs](../Assets/ShooterGame/Scripts/UI/Panels/LobbyPanel/LanRoomBrowser.cs) | 进入广域网时关闭浏览器并停止广播。局域网仍支持自动刷新和 IP 直连。 |
| [GameRoot.cs](../Assets/ShooterGame/Scripts/UI/UIFrameWork/GameRoot.cs) | 复用 `LeaveRoom`、`BackToMenu` 和 `OnClientStopped`。中继断线、审批状态和超时处理要能跨场景存续。 |

沿用大厅的角色预览、换装、名单和房主开始按钮。新增按钮统一挂 [ButtonHoverScale](../Assets/ShooterGame/Scripts/UI/ButtonHoverScale.cs)，沿用焦点、确认与返回音效。检查四人名单滚动时的按钮布局。开局后隐藏房间码。

### 3.2 传输组件与玩家身份

- 等待上次网络完全关闭后，显式设置 `NetworkManager.NetworkConfig.NetworkTransport`。局域网选择 `UnityTransport` 并调用 `SetConnectionData`，重设地址、端口和重试次数。当前 IP 加入会写入 `MaxConnectAttempts = 5`。
- 广域网选择 `RelayTransportNetcode`。已核对版本会在 `Awake` 初始化部分服务，优先按需创建组件并在建房请求中显式传入 `RoomProfileUUID`。验证首次进入、重复进入与离线启动。保留 `DisableDisconnectRemoteClient = false` 以支持 NGO 拒绝连接，首版关闭自动重连。
- 建房或加入前调用 `SetPlayerData` 与 `SetCallbacks`。注册中继连接、心跳超时和失败事件。不要照搬示例的房主迁移逻辑。名单以 NGO 成功入场的玩家为准。

### 3.3 建房与加入

1. **房主建房。** 调用 `LobbyService.AsyncCreateRoom`，`OwnerId` 与本机玩家 ID 相同，`MaxPlayers = 4` 包含房主。使用一致的应用、配置、协议和版本命名空间。公开房省略 `JoinCode`。等待成功分配到 `ServerAllocated`，再调用 `SetRoomData`，注册审批并启动 `StartHost()`。
2. **显示房间码。** 等待中继连接成功、NGO 房主启动成功且房间可加入，再显示服务返回的 `RoomCode`、复制按钮和人数。缺少房间码时检查响应与配置，禁止用房间配置 ID、内部房间 ID 或密码替代。
3. **来宾加入。** 支持粘贴、去首尾空白和拦截空输入。按 SDK 的实际格式校验，保留大小写，不假定固定长度。用 `LobbyService.AsyncQueryRoomByRoomCode` 查询，核对房间状态、版本和容量。仅对 `Ready` 的兼容房间调用 `SetRoomData`，启用一致的连接审批并执行 `StartClient()`。
4. **确认入场。** 中继连接成功后还需等本机 NGO `OnClientConnectedCallback`。在此之前保持连接页。若后续加入私密房，单独收集密码并调用 `SetJoinCode`。接口依据见 [UOS Relay SDK for NetCode](https://uos.unity.cn/docs/sync/relay-netcode.html)。

### 3.4 开局与离房

- **锁房。** 房主开始时先在 NGO 审批中关门，再调用 `LobbyService.ChangeRoomStatus` 将 `Ready` 改为 `Running`。确认后切场。状态变更或切场未启动时先核对云端状态，恢复 `Ready` 后重新开放。失败无法恢复时提示解散重建。
- **禁止中途加入。** 当前 `LobbySpawns.Approve` 的加载判断在运镜结束后会失效。广域网需要独立的本局锁，持续至结算结束。审批计入房主和已获准但尚未入场的玩家。失败或离开大厅时释放名额。开局瞬间已接纳的玩家纳入 [MatchLoading](../Assets/ShooterGame/Scripts/Managers/MatchLoading.cs) 就绪流程。
- **取消与重试。** 每次请求分配编号，等待中禁用重复提交，保留取消。取消、超时、返回或销毁大厅时作废编号。旧回调不得启动网络、覆盖界面或关闭新会话。云请求、中继和 NGO 握手分别计时。失败后保留输入，允许重试或改用 LAN。
- **断线与结果。** 普通队友离开后更新名单，加载时移出等待列表，对局中其他人继续。房主解散或掉线时终止本局，未收到成绩的队友回菜单并提示。已收到 [GameOverWatcher](../Assets/ShooterGame/Scripts/Managers/GameOverWatcher.cs) 结果的队友可以继续查看成绩。退出后注销回调、清空本局数据，确认网络停机再开放下一次连接。

## 4. 费用、日志与网络质量

- [官方价格表](https://uos.unity.cn/docs/bill/uos-price.html) 按房间规格统计每日同时存在的房间峰值，另计下行流量。当前微型房每个峰值房间每天 0.20 元，下行 1.20 元/GB。若只用微型房，当日峰值 2 间、下行 1 GB，合计 1.60 元。计费系数不代表玩家人数上限。上线前核对最新价格、试用余额、正式服务要求与实际流量。
- 记录请求阶段、错误码、耗时和断线原因。SDK 部分接口会输出完整响应，分享日志前脱敏，发布前检查 SDK 日志。去除密钥、令牌、完整房间码、密码和连接参数。
- `GetRelayServerRtt()` 测的是本机到中继的往返时间。另测来宾到房主的游戏消息往返时间、命中反馈和移动抖动。用目标城市、运营商的结果评估体验，记录一局的下行用量和同时开房峰值。

## 5. 开发顺序与验收

实现、同机试跑、异网双机验收分别记录。

- [x] **R0-A　网站配置。** 已验证应用、Sync Relay、房间配置与超时。试用余量另行核对。
- [x] **R0-B　独立测试工程。** Launcher 关联正确，SDK 依赖解析成功，编辑器无编译错误。
- [x] **R0-C　官方示例同机验证。** Windows 构建、云中继连接及位置和朝向同步通过。
- [ ] **R0-C　异网验证。** 待在 R1 用两台设备完成异网同步和交换房主。
- [ ] **R1　ToyRoom 最小联机。** 记录依赖变更前后的 LAN 回归。两台异网设备使用不同玩家 ID，A 建房、B 凭码加入，双方名单一致。交换房主复测。房主等待 2 分钟仍可加入。LAN 列表看不到中继房间。
- [ ] **R2　大厅交互。** 验证复制粘贴、空码、错码、过期、重复点击、取消和重试。四人满房后拒绝第五人，离开一人可补位。加载、运镜、战斗和结算期间拒绝新玩家。
- [ ] **R3　完整战斗。** 不同本地难度进入同一局，核对换装、名单、同步加载、双视角真实射击、团队血条和击杀分。分别自然完成四波胜利和全员死亡，核对两端成绩。F8/F9 仅辅助验证结算界面。
- [ ] **R4　异常与复用。** 云请求、中继连接、加载、战斗和结算时分别断网或退出。验证无残留、重复回调和无限等待。同进程连续两局，再交替使用广域网、LAN 直连、搜房和单机。断开互联网保留局域网，复测离线入口。
- [ ] **R5　目标网络与成本。** 不同运营商和异地双机多次测试。记录进房成功率、耗时、两种往返延迟、断线和每局流量。模拟高延迟与丢包，评估体验和费用后再决定发布范围。

每轮记录日期、测试编号、提交号、依赖版本、构建类型、两端网络、房主、人数、预期、实测差异及脱敏日志位置。通过后同步更新 [联机进度](NGO多人联机开发进度.md) 和 [项目进度](../PROGRESS.md)。
