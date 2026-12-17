# NGO 多人联机实现步骤

> 状态：阶段 1 实现完成；阶段 2 进行中（3.1 已实现，3.2 进行中；下一步完成 3.2）——2026-12-16 更新
> 项目环境：Unity 2022.3.62f3c1，Netcode for GameObjects 1.12.2，Unity Transport 1.5.0
> 目标：在保留现有单机玩法的前提下，用 NGO 实现局域网/直连 IP 的多人合作波次射击游戏。
>
> 说明：本文已按实际开发中验证过的流程调整，新增「当前进展与实施调整」小节。阶段 1 的实现已完成，2.4 的实测验收项仍待按测试结果逐项勾选。

---

## 0. 当前进展与实施调整（2026-12-16）

### 当前进度

- **阶段 1：实现完成**（LobbyManager 挂载与接线、StartHost/StartClient/Shutdown、IP 校验、具名回调与退订、NetworkManager 常驻与离开清理）。实测验收项见 2.4，需按真实双实例测试结果勾选。
- **阶段 2：进行中**
  - [x] 3.1 联机场景切换（房主调用网络场景管理器，客户端自动跟随加载 MainScene）
  - [ ] 3.2 玩家所有权与输入隔离：**PlayerPrefab 已恢复为 Player.prefab，但 PlayerNetworkSetup 尚未创建和挂载**，输入隔离还没生效
  - [ ] 3.3 本地玩家绑定
  - [ ] 3.4 相机、视角和 UI 晚绑定
  - [ ] 3.5 位置/朝向同步

> 当前 PlayerPrefab 已经重新赋值，但 3.2 的所有权脚本尚未完成；此时直接开房会生成玩家且输入组件仍是启用的。下一步应优先完成 3.2；在 3.4 完成前不要启用 Owner 输入并进入 MainScene 测试。

### 与原计划的差异（重要）

1. **PlayerPrefab 的设置时机后移**
   原计划阶段 1 就设置 `NetworkManager.PlayerPrefab`。实际发现：只要设置了它，NGO 会在**连接成功时**就自动生成玩家（此时还在 LobbyScene），而且房主自己的玩家也是 `IsOwner`。在还没有所有权脚本时，这会导致在大厅点击 UI 也会触发射击。因此阶段 1 先设为 `None`，到阶段 2 配好 `PlayerNetworkSetup` 后再恢复。
2. **NetworkPrefabsLists 暂不配置**
   阶段 1 保持空列表，仅通过 `PlayerPrefab` 自动生成玩家。后续进入阶段 3、需要服务器动态 Spawn 敌人时，再配置网络预制体列表，并加入 Player 和所有敌人预制体。
3. **ServerListenAddress 由代码设置**
   场景里 `UnityTransport` 的序列化值保持 `127.0.0.1`；每次 `OnCreateRoomClick()` 都通过 `SetConnectionData("127.0.0.1", 7777, "0.0.0.0")` 覆盖。不需要在 Inspector 中改动。
4. **所有权与输入禁用的顺序调整**
   原计划顺序是 BindLocalPlayer（3.3）→ PlayerNetworkSetup（3.4）→ 相机/UI 晚绑定（3.5）。实际改为：**先做 PlayerNetworkSetup，再恢复 PlayerPrefab；玩家生成时统一关闭所有输入（包括 Owner）；等 3.3 的本地绑定和 3.4 的相机/UI 晚绑定完成，再由本地绑定逻辑调用 `SetLocalGameplayEnabled(true)`，只给本地 Owner 打开输入。**
   原因：
   - 房主也是 `IsOwner`，只禁用非 Owner 无法阻止房主在 Lobby 点击 UI 开枪；
   - `MyPlayerScores` 在 UI 未绑定时会访问空的 `ScoresText`，所以也要等绑定后再启用；
   - `CameraFollow` 和 `ViewModeController` 目前按 `Player` Tag 查找玩家，场上多个玩家时会随机绑定。若过早恢复 Owner 输入并进入 MainScene，相机和视角可能操作到远端玩家。
5. **「开始游戏」按钮的可见性延后**
   当前复用已有 `ButtonStartGame`，只在 `OnStartGameClick()` 中用 `IsHost` 拦截客户端调用；“仅房主可见/可用”的按钮显隐留到 UI 阶段（见 6.2）。
6. **UI 状态与玩家列表**
   阶段 1 的创建/加入/退出目前用 Console 日志验收；状态文字、玩家数量和完整玩家列表尚未实现。`OnBackToMenu()` 目前是临时入口，与 `OnLeaveRoomClick()` 共用同一套离开流程。

---

## 0.1 初始基线（2026-12-15，阶段 1 开始前）

> 以下为阶段 1 开始前的工程状态，仅作历史记录；当前状态见上一节。

### 场景与入口
- `StartScene`：主菜单，四个中文按钮已统一并绑定：
  - 单人游戏 → `StartUIManager.OnSinglePlayerButtonClick()` → 直接 `SceneManager.LoadScene("MainScene")`
  - 多人联机 → `StartUIManager.OnMultiplayerButtonClick()` → `SceneManager.LoadScene("LobbyScene")`
  - 设置、退出游戏
- `LobbyScene`：新建的大厅场景，包含：
  - 标题、房主 IP 输入框、`创建房间`（ButtonCreateRoom）、`加入房间`（ButtonJoinRoom）、`返回主菜单`（ButtonLeaveRoom）
  - 状态/玩家/本机 IP 文字占位
  - **按钮目前没有任何 OnClick 绑定**
  - `NetworkManager` + `UnityTransport`（Address 127.0.0.1，Port 7777，**ServerListenAddress 127.0.0.1**，PlayerPrefab 为空，NetworkPrefabsLists 为空）
- `MainScene`：游戏场景，**没有 NetworkManager**
  - `GameManager`（脚本执行顺序 -100）在 `Awake` 里生成单机玩家（Player.prefab）到 `PlayerSpawnPoint`，并把场景 UI 引用绑定到玩家
  - 单机流程已验证可用
  - 之前教程用的 4 个按钮（Start Host / Server / Client / Shutdown）已从 MainScene 删除；`GameManager` 里对应的 4 个方法仍在，但已没有任何按钮引用
- Build Settings 顺序：`StartScene` → `LobbyScene` → `MainScene`

### 脚本与预制体
- `LobbyManager.cs` 已存在，但**没有挂到 LobbyScene 的任何物体上**；字段和三个空壳方法已有：
  - `OnCreateRoomClick()` → `StartHost()`（没有设置连接地址）
  - `OnJoinRoomClick()` → `StartClient()`（没有读取/设置 IP）
  - `OnLeaveRoomClick()` → `Shutdown()` + 回 `StartScene`
- `Player.prefab`：根节点有 `NetworkObject`，Tag 为 `Player`；已加入 `DefaultNetworkPrefabs.asset`；**没有 NetworkTransform，也没有任何 NetworkBehaviour 脚本**
- 单机相关关键点：
  - `GameManager.SpawnLocalPlayer()` 负责生成玩家 + 绑定 UI（血量文本、血条、受击图、分数文本）
  - `MyPlayerHealth.BindUI()` 已存在
  - `FirstPersonShooting.ResolveMuzzleReferences()` 已存在（第一人称枪口特效引用自动解析）
  - `CameraFollow.Awake()` 用 tag 找玩家，`Start()` 在找不到玩家时会空引用
  - `ViewModeController.Awake()` 用 tag 找玩家；`Start()` 找不到玩家会把自己 `enabled = false`
  - `CrosshairView.Start()` 用 tag 找玩家
  - `GameOverWatcher.Start()` 用 `FindObjectOfType<MyPlayerHealth>()` 找“那个玩家”
  - `MyEnemyMovement.Awake()` / `MyEnemyAttack.Awake()` 用 tag 找玩家，多个玩家时会随机拿到其中一个
  - `MyWaveManager` 在每个客户端本地刷怪
  - `MyEnemyHealth.TakeDamage` 在本地直接扣血、加静态 `MyPlayerScores.Scores`
  - `MyPlayerHealth` / 玩家分数全是本地逻辑，没有网络同步
  - `GameRoot.BackToMenu()` 只是 `SceneManager.LoadScene("StartScene")`，没有关闭网络连接

### 初始缺口（2026-12-15，历史）
1. 大厅按钮没有接逻辑，`LobbyManager` 未挂载。
2. NetworkManager 没有跨场景常驻，也没有任何场景切换/清理流程。
3. 联机玩家不会生成（PlayerPrefab 为空），即使生成了也没有本地绑定和所有权控制。
4. 玩家移动、射击、血量、分数完全本地；敌人/波次在每个客户端各自模拟。
5. 没有联机胜负结算和断线/回主菜单清理。

---

## 1. 总体设计决策（开始写代码前先确定）

### 1.1 联机拓扑
- 采用 **Listen Server（Host）模型**：一个玩家当房主（服务器 + 本地玩家），其他人作为 Client 加入。
- 局域网直连 IP（默认端口 7777）。Relay / 匹配服务器、专用服务器构建放到后续阶段，不在第一阶段范围内。
- 测试目标先定为 2 人；设计上不写死人数，尽量兼容 2~4 人。

### 1.2 场景与流程
```
StartScene ──单人──> MainScene（不启动网络）
    │
    └─多人──> LobbyScene
                  │ 创建房间 (StartHost) / 加入房间 (StartClient)
                  │ 房主点“开始游戏”
                  ▼
            NetworkManager.SceneManager.LoadScene("MainScene", Single)
                  │ 客户端自动跟随加载
                  ▼
              MainScene（联机）
```
- `NetworkManager` 放在 `LobbyScene`，启动联机后必须 **跨场景常驻（DontDestroyOnLoad）**，否则加载 MainScene 时连接会断。
- 单机入口必须继续走 `SceneManager.LoadScene("MainScene")`，不启动网络。

### 1.3 权威模型（建议）

| 内容 | 权威端 | 同步方式 |
|---|---|---|
| 玩家移动/朝向 | 拥有者客户端（Owner） | 客户端权威 NetworkTransform |
| 玩家输入、视角、本地 UI | 本地拥有者 | 本地逻辑（远端玩家禁用输入） |
| 敌人位置、寻路、AI | 服务器 | 服务器权威 NetworkTransform |
| 波次与刷怪 | 服务器 | 服务器 Spawn/Despawn NetworkObject |
| 敌人血量/死亡 | 服务器 | 服务器判定 + ClientRpc 表现（或 NetworkVariable） |
| 玩家受伤/血量/无敌 | 服务器 | NetworkVariable / ClientRpc 更新本地 UI |
| 击杀分数 | 服务器 | NetworkVariable；客户端只显示 |
| 胜负判定 | 服务器 | ClientRpc 打开结算面板 / 状态变量 |
| 场景切换 | 服务器 | `NetworkManager.SceneManager.LoadScene` |

### 1.4 单机/联机共存原则
- 单机代码路径尽量保留，通过 `NetworkManager.Singleton == null || !IsListening` 判断是否为单机。
- 不要依赖“场景加载时一次性找玩家”的写法；联机玩家在**连接成功时**就可能由 NGO 生成（此时还在 LobbyScene），不能假设它是在 MainScene 加载后才出现。
- 不要在预制体上绑定场景对象（UI、Camera 下的枪口等），这些必须运行时绑定。
- 每次改动后都要回归单机流程。

---

## 2. 阶段 1：大厅可用 + NetworkManager 常驻（实现完成；验收待勾选）

目标：两个客户端能在 Lobby 里创建/加入房间、看到状态，并能安全返回主菜单重新开房。

### 2.1 把 LobbyManager 挂上去并接线
- [x] 在 `LobbyScene` 新建根物体 `LobbyManager`，添加 `LobbyManager` 组件。
- [x] 在 Inspector 里给字段赋值：
  - `createRoomButton` → ButtonCreateRoom
  - `joinRoomButton` → ButtonJoinRoom
  - `leaveRoomButton` → ButtonLeaveRoom
  - `addressInput` → AddressInput（InputField）
  - 旧的 `startSearverButton` 字段及 `OnStartServerBtnClick()` 已在阶段一收尾时删除。
- [x] 绑定按钮的 OnClick：
  - 创建房间 → `OnCreateRoomClick`
  - 加入房间 → `OnJoinRoomClick`
  - 退出/离开房间 → `OnLeaveRoomClick`
  - 返回主菜单 → `OnBackToMenu`（阶段一临时复用离开流程）
  - 阶段一收尾时已清空 `ButtonStartServer` 的旧绑定；`ButtonStartGame` 在 3.1 重新绑定到 `OnStartGameClick`。
- [ ] “仅房主可见/可用”的按钮状态、面板切换等 UI 改造见 6.2，尚未实现。

### 2.2 补全 LobbyManager 的网络逻辑
- [x] `OnCreateRoomClick()`：
  - 判空 `NetworkManager.Singleton`、`IsListening` 和 `UnityTransport`。
  - 通过 `UnityTransport.SetConnectionData("127.0.0.1", 7777, "0.0.0.0")` 设置：本机用 127.0.0.1 回连，监听 `0.0.0.0` 让局域网能连进来。
  - 调用 `StartHost()`，处理返回 false 的情况。
- [x] `OnJoinRoomClick()`：
  - 读取 `addressInput.text.Trim()`，用 `IPAddress.TryParse` 校验格式。
  - `SetConnectionData(ip, 7777)`，并设置 `MaxConnectAttempts = 5` 便于调试时快速失败。
  - 调用 `StartClient()`；真正连接成功以 `HandleClientConnected` 回调为准。
- [x] `OnLeaveRoomClick()`：
  - 用 `isLeaving` 防止重复点击。
  - 若正在监听则 `Shutdown()`；等两帧后销毁常驻的 NetworkManager，再加载 `StartScene`。
  - `OnBackToMenu()` 目前临时复用 `OnLeaveRoomClick()`，UI 状态改造时再拆分。
- [x] 网络事件改用具名方法订阅：
  - `Start()` 中 `+= HandleServerStarted` / `HandleClientConnected` / `HandleClientDisconnected`；
  - `OnDestroy()` 中用相同方法 `-=`，避免重复订阅；
  - 连接/断开日志已修正。
- [ ] 大厅 UI 状态（创建/加入禁用、状态文字、玩家数量、本机 IP 显示、`OnTransportFailure` 更新状态）尚未实现；阶段一目前以 Console 日志验收。
- [x] 场景里的 `NetworkManager` 使用 `UnityTransport`，端口 7777 与代码一致。

### 2.3 NetworkManager 配置与常驻
- [x] **PlayerPrefab**：阶段 1 先设为 `None`，避免在还没有所有权脚本时于大厅自动生成并响应输入；阶段 2 的 3.2 再恢复为 `Player.prefab`（目前已恢复，但所有权脚本待补）。
- [ ] **NetworkPrefabsLists**：阶段 1 保持空列表。玩家通过 `PlayerPrefab` 字段自动生成；阶段 3 需要动态 Spawn 敌人时再配置，并加入 Player 及所有敌人预制体。
- [x] **ServerListenAddress**：场景序列化值保持 `127.0.0.1`，由 `OnCreateRoomClick()` 在每次启动前通过 `SetConnectionData("127.0.0.1", 7777, "0.0.0.0")` 覆盖为 `0.0.0.0`。
- [x] **跨场景常驻**：在创建/加入时，`StartHost()` / `StartClient()` 之前执行 `DontDestroyOnLoad(networkManager.gameObject)`；NetworkManager 是场景根物体。
- [x] **重复实例处理**：采用方案 A。离开/返回主菜单时 `Shutdown()`、等待、销毁常驻 NetworkManager，再加载 `StartScene`。方案 B 不采用。
- [x] 删除旧入口：`GameManager` 中 `OnStartHostBtnClick` / `OnStartClientBtnClick` / `OnStartServerBtnClick` / `OnShutdownNetworkBtnClick` 已删除；`LobbyManager` 中旧的 StartServer / StartGame 实验方法及 `startSearverButton` 字段已在阶段一收尾时删除。

### 2.4 阶段 1 验收
> 实现已完成，以下为实测验收项，请按真实双实例测试结果勾选。若在 3.2 尚未完成时补测阶段一，请先把 PlayerPrefab 临时设回 None，避免自动生成的玩家响应输入。

- [ ] 启动两个实例（ParrelSync / 编辑器 + 构建 / 两个构建）：一个创建房间，一个输入房主 IP 加入（本机测试用 127.0.0.1，局域网用房主 IP）。
- [ ] 两边能在 Console 看到连接/断开日志（UI 状态文字尚未实现）；断线/连接失败不会卡死。
- [ ] 从 Lobby 返回 StartScene 再进入 Lobby：没有重复 NetworkManager 报错，能重新开房。
- [ ] 单机流程（StartScene → 单人游戏）仍然正常。

---

## 3. 阶段 2：联机玩家生成、所有权、本地绑定与位置同步（进行中）

目标：Host/Client 进入 MainScene 后，每人一个自己的玩家，各自相机/UI/输入正常，并且能看到对方的移动。

> 实施顺序已调整（2026-12-16）：3.1 场景切换 → 3.2 所有权脚本与输入禁用/恢复 PlayerPrefab → 3.3 本地玩家绑定 → 3.4 相机、视角和 UI 晚绑定 → 3.5 位置/朝向同步 → 3.6 验收。
> 在 3.3 和 3.4 完成之前，不要启用 Owner 输入并进入 MainScene 测试；原因见第 0 节。

### 3.1 进入游戏的流程
- [x] 复用 Lobby 场景中已有的 `ButtonStartGame`，绑定到 `OnStartGameClick()`。
- [x] 房主调用：
  ```csharp
  NetworkManager.Singleton.SceneManager.LoadScene("MainScene", LoadSceneMode.Single);
  ```
  客户端会自动跟随加载 MainScene（`EnableSceneManagement` 默认开启，MainScene 已在 Build Settings）。
- [x] `OnStartGameClick()` 中判断 `networkManager != null && networkManager.IsHost`，非房主直接返回；客户端点击不会自己切场景。
- [x] 确认加载 MainScene 时 NetworkManager 仍在监听：这是 `GameManager.Awake` 里的单机守卫能正确跳过的前提（`DontDestroyOnLoad` 已在阶段 1 实现）。
- [x] LobbyManager 在 `OnDestroy()` 中反注册网络回调，避免悬挂委托。
- [x] 确认 MainScene 已在 Build Settings 中。
- [ ] “开始游戏”按钮仅房主可见/可用（UI 显隐）尚未实现，留到 UI 阶段（6.2）。

### 3.2 玩家所有权与输入隔离（进行中；下一步先完成这里）
- [x] 恢复 `NetworkManager.PlayerPrefab` 指向 `Player.prefab`（已完成；在 `PlayerNetworkSetup` 完成前先不要进房测试）。
- [ ] 新增 `Assets/ShooterGame/Scripts/Player/PlayerNetworkSetup.cs`（`PlayerNetworkSetup : NetworkBehaviour`），挂在 Player 预制体根节点。
- [ ] `OnNetworkSpawn()`：
  - 输出 `OwnerClientId` 与 `IsOwner` 日志，便于确认本机/远端；
  - 联机玩家生成时（此时还在 Lobby）**对所有玩家统一禁用玩法组件**，包括 Owner：
    - `PlayerMovement`
    - `MyPlayerShooting`（在子物体 `GunBarrelEnd` 上，用 `GetComponentInChildren<MyPlayerShooting>(true)` 获取）
    - `FirstPersonMovement`
    - `FirstPersonShooting`
    - `MyPlayerScores`
  - 原因：房主也是 Owner；UI 尚未绑定 `ScoresText` 时启用 `MyPlayerScores` 会空引用；若只禁用 `!IsOwner`，房主在 Lobby 点击 UI 仍会开枪。
- [ ] 提供 `SetLocalGameplayEnabled(bool enabled)`：
  - 非 Owner 强制 `enabled = false`；
  - 只有显式启用时才允许打开 `PlayerMovement`、`MyPlayerShooting`、`MyPlayerScores`；
  - 关闭时同时关闭第一人称运动和射击组件；开启时第一人称组件仍由 `ViewModeController` 在切换视角时负责打开，避免两套移动同时生效；
  - 3.3/3.4 本地绑定完成之前先只调用 `false`，完成后再由 GameManager 对本地 Owner 调用 `true`。
- [ ] 单机模式不触发 `OnNetworkSpawn`，原有单机输入保持不变。
- [ ] 确认 `Player.prefab` 根节点 Tag 仍为 `Player`。
- [ ] 不要保留 MainScene 里任何手动摆放的 Player 实例；联机玩家由 NGO 通过 `PlayerPrefab` 生成。
- [ ] GameManager.Awake 的 `IsListening` 守卫保留，联机时不要再生成单机玩家。
- [ ] 验证（Lobby，暂不点开始游戏）：房主/客户端各自的控制台能区分 IsOwner；点击 UI、WASD、鼠标左键不产生枪声、开火特效或移动。
- [ ] 3.3/3.4 完成后，移除“Owner 输入保持关闭”的临时状态：仅由本地绑定逻辑对本地 Owner 调用 `SetLocalGameplayEnabled(true)`。

### 3.3 本地玩家绑定（待做）
- [ ] 把 `GameManager.SpawnLocalPlayer()` 拆成两部分：
  - `SpawnLocalPlayer()`：只负责单机 `Instantiate`；
  - `BindLocalPlayer(GameObject player)`：绑定 UI（血量文本/血条/受击图/分数文本）、相机跟随（`CameraFollow.SetTarget`）、视角控制（`ViewModeController.BindPlayer`）等本地引用。
- [ ] 单机：`SpawnLocalPlayer()` 生成后调用 `BindLocalPlayer()`，保持现有单机行为。
- [ ] 联机：等本地玩家对象出现后调用 `BindLocalPlayer()`。推荐由 `GameManager.Update` 轮询：
  - 条件：`localPlayer == null && NetworkManager.Singleton != null && IsListening && LocalClient != null`；
  - 取 `NetworkManager.Singleton.LocalClient.PlayerObject`；
  - 拿到后调用 `BindLocalPlayer(playerObject.gameObject)`。
- [ ] 本地绑定完成后，才对本地 Owner 调用该玩家 `PlayerNetworkSetup.SetLocalGameplayEnabled(true)`；非 Owner 永远不调用或强制无效。
- [ ] 不要只依赖 `OnNetworkSpawn` 里 `FindObjectOfType<GameManager>()`：联机玩家可能在 Lobby 连接阶段就已生成，早于 MainScene 里的 GameManager，导致 UI 绑定为空。应依赖 GameManager 的轮询晚绑定。
- [ ] 所有本地绑定必须幂等（只执行一次）。

### 3.4 相机、视角和 UI 的晚绑定改造（待做）
- [ ] `CameraFollow`：
  - 加 `SetTarget(Transform)`，设置目标时重新计算 offset；
  - `Awake/Start/FixedUpdate` 都要处理目标为空（加载期间或玩家尚未绑定时）；
  - 联机只跟随本地拥有者，不再用 Tag 随机抓取。
- [ ] `ViewModeController`：
  - 当前 `Start()` 找不到玩家会 `enabled = false`；联机时玩家晚生成，会让视角切换永久失效；
  - 改成：`Start()` 时没玩家就等待；新增 `BindPlayer(GameObject)`，本地玩家出现后执行初始化（俯视偏移、视角设置、第一人称组件、渲染器收集等）；
  - 单机保持原行为；
  - 要重复初始化保护（只初始化一次）；
  - **只允许绑定本地 Owner**；`SetTopDownComponentsEnabled` / `SetFirstPersonLogicEnabled` 只能操作本地玩家的组件，绝不能通过 Tag 绑定远端玩家或在切换视角时重新启用远端输入。
- [ ] `CrosshairView`：`health` 引用在 `Start()` 找玩家；联机时改为玩家生成后再绑定，或允许为空并稍后补取。
- [ ] `GameOverWatcher`：阶段 4 会重写为服务器判定；在此之前至少避免空引用/过期引用。
- [ ] `FirstPersonShooting`：网络玩家可能在 Lobby 阶段生成，`Camera.main` / `Main Camera/WeaponRoot/Muzzle` 在 Lobby 中并不存在或尚未准备好；需要延迟解析或在绑定本地玩家后重新解析，避免枪口引用为 null 和误报警告。
- [ ] `MyPlayerScores`：`Start/Update` 做好空值保护，并在 `ScoresText` 绑定后补初始化；在绑定之前保持组件关闭。
- [ ] `MyPlayerHealth`：受击图/血条/文本可能为空（远端玩家），要做空值保护；`BindUI` 仍只给本地玩家。
- [ ] 本地玩家绑定完成后再启用 `MyPlayerScores` 和本地输入（与 3.3 的 `SetLocalGameplayEnabled(true)` 对应）。

### 3.5 位置/朝向同步（待做）
- [ ] 给 Player 预制体根节点加位移同步组件：
  - 选项 A（推荐先做）：写一个 `ClientNetworkTransform : NetworkTransform`，重写 `OnIsServerAuthoritative()` 返回 `false`（拥有者权威），挂在根节点；客户端本地移动后同步给其他人。
  - 选项 B：先用默认服务器权威 NetworkTransform 验证生成，再根据移动表现改拥有者权威。
- [ ] 注意：脚本目前用 `Rigidbody.MovePosition` / `MoveRotation` 移动，NetworkTransform 需要能配合；如果出现抖动/回弹，再考虑 `NetworkRigidbody` 或调整插值。
- [ ] 动画同步（可选，但建议尽快做）：远端玩家不会播放动画，因为 `PlayerMovement.Animating()` 已被禁用；可加 `NetworkAnimator`，或自己同步 `IsWalking`、`Death` 等参数。

### 3.6 阶段 2 验收
- [ ] Host 启动游戏：只有一个由 NGO 生成的玩家，相机/视角/血条/分数正常，无报错。
- [ ] Client 加入后由 Host 开始游戏：两端各自控制自己的玩家，只能看到自己的相机 UI 与输入；对方角色可见并同步移动/朝向。
- [ ] 本地第一人称（V 键）切换和枪口特效（声音/曳光/粒子）在联机本地玩家上仍正常。
- [ ] 远端玩家没有相机跟随、不会响应本地按键、不写本地 UI。
- [ ] 单机流程无回归。

---

## 4. 阶段 3：敌人与波次网络化

目标：Host 和 Client 看到同一批敌人；只有服务器刷怪和跑 AI；击杀在两端一致。

### 4.1 敌人预制体
- [ ] 给所有会进入波次的敌人预制体根节点加 `NetworkObject`：
  - `Assets/ShooterGame/Prefabs/Zombunny.prefab`
  - `Assets/ShooterGame/Prefabs/ZomBear.prefab`
  - `Assets/ShooterGame/Prefabs/Hellephant.prefab`（如果波次配置里用到）
- [ ] 把它们加入 `DefaultNetworkPrefabs.asset`，并确认 Lobby 的 NetworkManager 引用了这个列表。
- [ ] 给敌人根节点加 NetworkTransform（服务器权威，默认即可）。
- [ ] 检查敌人碰撞体、Animator、NavMeshAgent 是否在根节点/子节点；网络身份识别需要 root 的 NetworkObject。

### 4.2 刷怪与波次
- [ ] `MyWaveManager` 只在服务器运行：
  - 联机模式下客户端禁用/跳过刷怪逻辑（`if (NetworkManager.Singleton != null && !NetworkManager.Singleton.IsServer) return;` 或组件在客户端关闭）。
  - 单机保持现状（不启动网络时照旧）。
- [ ] 服务器刷怪改用网络生成：
  - `Instantiate(cfg.prefab, pos, rot)` 后 `GetComponent<NetworkObject>().Spawn()`，或使用 `NetworkManager.Singleton.SpawnManager.InstantiateAndSpawn(...)`。
- [ ] 服务器出生点、随机逻辑保留，客户端不参与生成。
- [ ] 波次状态（当前波次、剩余波次）如需要显示在 UI，也应由服务器广播。

### 4.3 敌人 AI 与移动
- [ ] 敌人寻路/追踪/击退/减速都只在服务器执行；客户端禁用 `MyEnemyMovement` / `MyEnemyAttack`。
- [ ] `MyEnemyMovement` / `MyEnemyAttack` 现在通过 `FindGameObjectWithTag("Player")` 在 `Awake` 固定一个玩家：
  - 多玩家时目标不明确，且晚生成的玩家可能找不到。
  - 改成服务器选择目标（例如最近的存活玩家）并持续更新；客户端完全不跑这段。
- [ ] 敌人攻击命中/范围检测在服务器判定，不能靠客户端本地触发扣血。

### 4.4 敌人血量与死亡
- [ ] `MyEnemyHealth.TakeDamage` 只允许服务器调用/生效。
- [ ] 客户端表现（受击粒子、受击闪烁、死亡动画、死亡粒子）通过 ClientRpc 或 NetworkVariable 触发，避免客户端本地血量为独立副本。
- [ ] 敌人死亡后的销毁/下沉由服务器统一控制（`NetworkObject.Despawn` 或 ClientRpc 后在客户端销毁）。
- [ ] 注意当前 `MyEnemyHealth.Death()` 里直接 `MyPlayerScores.Scores += ...`，阶段 4 改成服务器统一加分数。

### 4.5 阶段 3 验收
- [ ] Host 和 Client 看到相同数量/相同位置的敌人，敌人移动同步。
- [ ] 只有 Host（服务器）刷怪；Client 不产生额外敌人。
- [ ] 击杀在两端同时生效（演出可略有延迟），不会一边死一边活。
- [ ] 敌人不会追错目标，也不会因多玩家报空引用。
- [ ] 单机波次流程不变。

---

## 5. 阶段 4：战斗、血量、分数与结算网络化

目标：伤害、击杀、血量、分数、胜负都在服务器统一，客户端只负责操作和显示。

### 5.1 玩家射击与伤害
- [ ] 当前：`FirstPersonShooting.Fire()` / `MyPlayerShooting` 本地射线命中后直接调 `MyEnemyHealth.TakeDamage`。
- [ ] 联机改为“客户端请求、服务器结算”：
  - 客户端保留本地射线用于准星反馈/枪口特效/命中点特效，但伤害改为 `ServerRpc` 发送到服务器（带上目标 `NetworkObjectId`，可带命中点/暴击标记）。
  - 服务器校验：目标存在且是敌人、距离/存活状态、再调用 `TakeDamage`。
  - 暴击率/伤害值建议在服务器计算或校验，避免客户端随意改数值。
- [ ] 第三人称 `MyPlayerShooting` 同样处理。
- [ ] 推动物理道具（`AddForceAtPosition`）目前是本地行为；联机时如需一致，改成服务器处理或限制为装饰（先记录为已知限制）。
- [ ] 命中确认（准星反馈）/伤害跳字目前是 `GameEvents` 本地事件，可按需要保留本地显示；其他客户端是否看到不强制。

### 5.2 玩家血量与受击
- [ ] `MyPlayerHealth` 改成服务器权威：
  - 服务器保存每个玩家的血量/无敌时间；
  - 通过 `NetworkVariable` 或 ClientRpc 同步到客户端 UI；
  - 客户端只发起伤害请求（如果设计需要），敌人攻击直接在服务器结算。
- [ ] 玩家的受击闪屏、死亡动画、死亡音效由本地表现层响应同步结果。
- [ ] `MyPlayerHealth.BindUI` 仍只给本地玩家绑定 UI；远端玩家 UI 字段为空时要能安全跳过。
- [ ] 注意 `MyPlayerHealth.TakeDamage` 现在是 public，本地调用点（敌人攻击）需要改成服务器路径。
- [ ] 玩家死亡逻辑（`IsPlayerDead`、禁用移动/射击）需要客户端本地表现 + 服务器状态一致。

### 5.3 分数
- [ ] 当前 `MyPlayerScores.Scores` 是 static 本地值，`GameOverPanel` 直接读它。
- [ ] 联机时改成服务器权威：
  - 在某个 NetworkBehaviour（如游戏管理器/玩家）上放 `NetworkVariable<int>` 表示团队分数（或每玩家分数），服务器击杀时增加；
  - 客户端通过 `OnValueChanged` 更新分数文本；
  - 单机仍走原有 static 逻辑，或统一成一个分数组件接口。
- [ ] 确认击杀加分只在服务器执行一次，避免每个客户端各自加分。

### 5.4 游戏结束/胜负结算
- [ ] `GameOverWatcher` 当前本地判定：本地玩家死亡即失败；波次刷完且无敌人则胜利。
- [ ] 联机改为服务器判定：
  - 失败：所有玩家都死亡（或按你想要的规则，比如全灭）；
  - 胜利：所有波次刷完且场上敌人清空（稳定一段时间后）；
  - 服务器通过 ClientRpc / NetworkVariable 通知所有客户端显示结算面板。
- [ ] 客户端本地禁用 `GameOverWatcher` 的判定逻辑（只显示服务器结果）。
- [ ] 结算面板 `GameOverPanel` 在客户端能打开：依赖 `GameRoot.Panels`，只要按下文从 StartScene 进入游戏，GameRoot 会常驻；如果直接从 MainScene 测试需注意 `GameRoot.Panels == null` 的情况。
- [ ] 结算结果（胜负、分数）两端一致。

### 5.5 阶段 4 验收
- [ ] 客户端开枪只有服务器扣敌人血；两端敌人死亡同步、分数一致。
- [ ] 敌人攻击玩家时血量在两端一致，玩家死亡与结算一致。
- [ ] 服务器全灭 → 两端弹出失败面板；清完波次 → 两端弹出胜利面板。
- [ ] 单机流程的扣血/加分/结算逻辑不受影响。

---

## 6. 阶段 5：会话生命周期与体验

### 6.1 返回主菜单/断线
- [ ] MainScene 里通过 `GameRoot.BackToMenu()` 返回主菜单时：
  - 先清面板、恢复 `Time.timeScale`；
  - 若正在联机：`Shutdown()` 并等待（或至少让连接断开），再销毁/清理常驻 NetworkManager；
  - 切到 `StartScene`。
- [ ] Client 端在游戏中断开（房主退出/网络失败）时要有反馈并回到主菜单或大厅（至少不要卡死在 MainScene）。
- [ ] Lobby 中断线/连接失败要恢复按钮可用状态。
- [ ] 返回主菜单后再次进入 Lobby 必须仍是全局只有一个 NetworkManager。

### 6.2 体验完善（可选）
- [ ] Lobby 显示本机局域网 IP 和端口。
- [ ] 显示“创建房间成功/正在连接/连接失败”等状态文字。
- [ ] 显示已连接玩家数量（服务器 `ConnectedClientsIds.Count`）。
- [ ] 房主开始游戏按钮只在房主端显示/可用。
- [ ] 若需要：拒绝在游戏中途加入（由房主在 Lobby 统一开始游戏）或明确晚加入规则。

### 6.3 已知限制（可后续再做）
- 公网联机需要端口映射/中继（Relay）或专用服务器；本阶段只保证局域网/本机直连。
- 不做账号、匹配、房间列表、大厅聊天。
- 远端玩家的第一人称武器特效（其枪口只在进攻方本地有）不广播，属于正常简化。

---

## 7. 阶段 6：测试与验收清单

### 7.1 测试环境
- 两个实例的常用做法：
  - ParrelSync（同工程开两个编辑器）；
  - 编辑器 + 一个构建版本；
  - 两个构建版本（适合测真机/局域网）。
- 本机测试：加入方输入 `127.0.0.1`。
- 局域网测试：加入方输入房主机器的局域网 IP（Lobby 的“本机 IP”提示可以帮你确认）；Windows 防火墙放行 UDP 7777。
- 看 Unity Console 是否零报错；NGO 的日志级别可以临时调成 Developer 排查。

### 7.2 回归测试矩阵

| 场景 | 预期 |
|---|---|
| StartScene → 单人游戏 | 和现在完全一样：玩家生成、相机/视角、血条、分数、第一人称特效、结算正常 |
| StartScene → 多人联机 | 进 LobbyScene，不启动网络 |
| Lobby 创建房间 + 第二实例加入 | 双方连接成功，状态正确 |
| 房主开始游戏 | 双方加载 MainScene，各有一个本地玩家 |
| 移动/转向 | 双方看到对方移动/朝向变化；本地只控制自己的角色 |
| 视角切换 V / 第一人称射击 | 本地拥有者正常，有声音/曳光/枪口效果 |
| 敌人/波次 | 两端一致，仅服务器刷怪/跑 AI |
| 造成伤害/击杀 | 伤害和击杀只在服务器结算，分数两端一致 |
| 玩家死亡 | 血量同步、死亡演出、失败判定两端一致 |
| 清场胜利 | 两端弹出胜利结算，比分一致 |
| 房主返回主菜单 | 连接断开，双方能回到主菜单/大厅，无残留 NetworkManager |
| 再次进入 Lobby | 只有一个 NetworkManager，能重新开房 |
| 单机回归 | 全部通过 |

### 7.3 每个阶段的“完成定义”
- **阶段 1**：两个实例在大厅能连接/断开；返回和重进无重复 NetworkManager 报错；单机不受影响。
- **阶段 2**：双方进入 MainScene，各自本地玩家完整可用，远端玩家可见并同步移动，无报错。
- **阶段 3**：双方共享敌人与波次，击杀/死亡一致。
- **阶段 4**：伤害、血量、分数、结算全部服务器权威，两端一致。
- **阶段 5**：完整的“主菜单 → 大厅 → 游戏 → 主菜单 → 大厅”循环可重复执行。

---

## 8. 预计涉及文件清单

| 文件 | 阶段 | 要做的事 |
|---|---|---|
| `Assets/ShooterGame/Scripts/Managers/LobbyManager.cs` | 1、2 | 阶段 1：StartHost/StartClient/Shutdown、IP 设置、回调、常驻与清理（已实现）；阶段 2：开始游戏网络场景切换（已实现）；UI 状态待做 |
| `Assets/Scenes/LobbyScene.unity` | 1、2 | 挂 LobbyManager、绑定按钮、清理旧入口、恢复 PlayerPrefab；ButtonStartGame 已绑定 OnStartGameClick；开始按钮显隐待做 |
| `Assets/ShooterGame/Scripts/Managers/GameManager.cs` | 2 | 拆出 BindLocalPlayer；网络本地玩家晚绑定；删除旧的无引用网络方法 |
| `Assets/ShooterGame/Scripts/Player/PlayerNetworkSetup.cs` | 2 | 新增：玩家所有权；OnNetworkSpawn 关闭联机输入；SetLocalGameplayEnabled 只允许本地 Owner 启用 |
| `Assets/ShooterGame/Prefabs/Player.prefab` | 2 | 加 PlayerNetworkSetup（NetworkBehaviour）、ClientNetworkTransform |
| `Assets/ShooterGame/Scripts/Camera/CameraFollow.cs` | 2 | SetTarget + 空安全 |
| `Assets/ShooterGame/Scripts/Camera/ViewModeController.cs` | 2 | BindPlayer/晚初始化，避免 Start 时无玩家就禁用 |
| `Assets/ShooterGame/Scripts/UI/CrosshairView.cs` | 2 | 玩家晚绑定处理 |
| `Assets/ShooterGame/Scripts/Player/FirstPerson/FirstPersonShooting.cs` | 2、4 | 延迟解析枪口引用；伤害改 ServerRpc |
| `Assets/ShooterGame/Scripts/Player/ThirdPerson/PlayerMovement.cs` | 2 | 配合 PlayerNetworkSetup 按所有权禁用本地输入 |
| `Assets/ShooterGame/Scripts/Player/ThirdPerson/MyPlayerShooting.cs` | 2、4 | 配合 PlayerNetworkSetup 按所有权禁用；伤害改 ServerRpc |
| `Assets/ShooterGame/Scripts/Player/ThirdPerson/MyPlayerHealth.cs` | 2、4 | UI 空值保护；服务器权威血量/同步 |
| `Assets/ShooterGame/Scripts/Player/ThirdPerson/MyPlayerScores.cs` | 2、4 | 绑定前保持关闭；晚绑定/空值保护；接入网络分数 |
| `Assets/ShooterGame/Scripts/Managers/MyWaveManager.cs` | 3 | 仅服务器刷怪，网络生成敌人 |
| `Assets/ShooterGame/Scripts/Enemy/MyEnemyHealth.cs` | 3、4 | 服务器权威血量/死亡；同步表现 |
| `Assets/ShooterGame/Scripts/Enemy/MyEnemyMovement.cs` | 3 | 仅服务器 AI；多玩家目标选择 |
| `Assets/ShooterGame/Scripts/Enemy/MyEnemyAttack.cs` | 3、4 | 仅服务器攻击/扣血 |
| `Assets/ShooterGame/Scripts/Managers/GameOverWatcher.cs` | 4 | 服务器判定胜负 + 通知客户端显示面板 |
| `Assets/ShooterGame/Scripts/UI/UIFrameWork/GameRoot.cs` | 5 | BackToMenu 清理网络连接/NetworkManager |
| 敌人预制体（Zombunny / ZomBear / Hellephant） | 3 | 加 NetworkObject、NetworkTransform，加入 NetworkPrefab 列表 |
| `Assets/DefaultNetworkPrefabs.asset` | 3 | 阶段 1/2 暂未配置；阶段 3 动态 Spawn 前配置，包含 Player 及所有敌人预制体 |

---

## 9. 风险点与注意事项

1. **玩家晚绑定**：联机玩家在 Lobby 连接成功时就可能已经生成，早于 MainScene 中的场景对象；`Awake/Start` 里用 tag / `FindObjectOfType` 抓玩家的代码在多玩家下会失效。统一用 `LocalClient.PlayerObject` 做本地玩家晚绑定。
2. **静态字段**：`MyPlayerScores.Scores` 是 static 本地值；联机必须换成服务器同步值。其他 static 也要排查。
3. **多玩家下的 Tag 查找**：`FindGameObjectWithTag("Player")` 只会返回其中一个，敌人在多玩家时必须有明确目标规则。
4. **UI 是本地资源**：血量/分数等 UI 引用只能由本地客户端绑定；远端玩家和联机生成玩家的空引用要及时保护。
5. **场景资源引用不能进预制体**：第一人称枪口特效在 Main Camera 下，UI 在 Canvas 下；这些都要运行时绑定/解析。
6. **NetworkManager 只能有一个且跨场景常驻**：加载 MainScene 后不能丢；回 StartScene 前要 Shutdown 并处理掉，避免重进大厅出现两个 NetworkManager。
7. **场景同步**：加载 MainScene 必须走 `NetworkManager.Singleton.SceneManager.LoadScene`；用 Unity 的 `SceneManager.LoadScene` 不会同步客户端。
8. **执行顺序**：`GameManager` 当前执行顺序为 -100（单机时保证它在 CameraFollow/ViewModeController 之前生成玩家）。联机路径下玩家在连接阶段就已经生成，不要依赖这个顺序去做联机玩家绑定。
9. **单机回归**：每次阶段改完都走一遍 StartScene → 单人游戏，确保单机生成、FPS 特效、UI、结算不受影响。
10. **Listen Server 前提**：Host 既是服务器又是玩家；后续若改专用服务器，`StartServer()` 的启动方式、无本地玩家的情况和所有客户端逻辑都要再验一遍。
11. **自动生成玩家的时机**：设置 `NetworkManager.PlayerPrefab` 后，NGO 会在客户端连接成功时立即生成玩家（此时还在 LobbyScene），且房主自己的玩家也是 `IsOwner`。在 `PlayerNetworkSetup` 和本地绑定完成前，不要用该状态直接测试：生成时先禁用所有玩家输入，绑定完成后只给本地 Owner 启用。
12. **只有本地 Owner 能控制组件开关**：`ViewModeController` 会直接写 `enabled`。必须仅在绑定本地 Owner 后操作其组件，禁止用 Tag 选择玩家，或在切换视角时重新启用远端玩家的输入。

---

## 10. 推荐执行顺序（里程碑）

1. **M1 大厅（实现完成，验收项待按 2.4 实测勾选）**：LobbyManager 挂载与接线 + NetworkManager 配置/常驻/清理；两个实例能连上并返回。
2. **M2 联机玩家（进行中）**：3.1 联机场景切换已实现；下一步完成 3.2 的 PlayerNetworkSetup 与输入隔离，再做 3.3/3.4 本地玩家绑定、相机和 UI 晚绑定，随后做 3.5 位置/朝向同步和 3.6 验收。完成后两个玩家互相可见可动。
3. **M3 敌人与波次**：敌人预制体网络化 + 服务器刷怪 + 服务器 AI + 表现同步。
4. **M4 战斗与结算**：ServerRpc 伤害 + 服务器血量 + 分数同步 + 服务器胜负。
5. **M5 收尾**：断线/返回主菜单清理、状态提示、完整循环测试与单机回归。

> 建议每个里程碑完成后都实际跑一次“双实例”验证，再开始下一个里程碑；不要一次性把所有系统改完再测。
