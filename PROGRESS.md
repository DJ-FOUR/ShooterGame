# ToyRoom 开发进度

2026-12-26 按 `main` 分支的 `bb96569` 核对。**单机和局域网合作都已接入胜负结算。当前版本的跨电脑完整对局仍待验收。**

本次只核对脚本、场景、预制体和配置，未运行游戏。下文的“已实现”指代码已接入。“历史验证”只覆盖当时记录的版本和环境。可勾选的项目均待本版实测。

## 已实现

| 模块 | 当前行为 | 主要入口 |
| --- | --- | --- |
| 首页与装扮 | 首页和大厅可旋转预览、选 8 种睡衣颜色、编辑最多 12 个字符的非空昵称。保存到本机，进房或房内保存时同步。取消不发布。 | [WardrobeProfile](Assets/ShooterGame/Scripts/Customization/WardrobeProfile.cs)、[PlayerNameplate](Assets/ShooterGame/Scripts/Player/PlayerNameplate.cs) |
| 局域网大厅 | 选择「局域网」后点「搜索房间」。支持 UDP 自动搜房、手动刷新和 IP 直连。Esc 逐级返回，名单标识房主及自己，只有房主能开局。 | [LobbyView](Assets/ShooterGame/Scripts/UI/Panels/LobbyPanel/LobbyView.cs)、[LobbyManager](Assets/ShooterGame/Scripts/Managers/LobbyManager.cs) |
| 加载与出生 | 单机从首页进入加载场景，联机先进入大厅。两种模式都经 LoadingScene 加载 MainScene。联机由服务器分配出生点，等各端绑定本机玩家并上报就绪，再统一开始 3 秒运镜。 | [MatchLoading](Assets/ShooterGame/Scripts/Managers/MatchLoading.cs)、[GameManager](Assets/ShooterGame/Scripts/Managers/GameManager.cs) |
| 战斗 | 空格切换俯视和第一人称。联机由玩家端控制自己的移动和动画，服务器判定射击伤害、控制敌人、同步血量并给击杀者计分。 | [PlayerNetworkSetup](Assets/ShooterGame/Scripts/Player/PlayerNetworkSetup.cs)、[MyEnemyHealth](Assets/ShooterGame/Scripts/Enemy/MyEnemyHealth.cs) |
| 波次与难度 | 当前地图有 3 个刷怪点、4 波敌人。低难度依次生成 4、6、6、8 只。中、高难度增加数量、加快刷怪和移速、提高攻击伤害。联机采用房主难度，进入地图后锁定。 | [Level01](Assets/Config/Wave/Level01.asset)、[GameplaySettings](Assets/ShooterGame/Scripts/Config/GameplaySettings.cs) |
| 设置与数据 | Esc 打开设置，可调音量、视野、切换时长和灵敏度。单机对局暂停，联机仅屏蔽打开者的操作。Tab 查看本机属性，不暂停。 | [SettingsPanel](Assets/ShooterGame/Scripts/UI/Panels/Settings/SettingsPanel.cs)、[GameRoot](Assets/ShooterGame/Scripts/UI/UIFrameWork/GameRoot.cs) |
| 胜负与结算 | 单机死亡或联机全员死亡判负。全部波次结束并持续清场 1.5 秒判胜。收到结果约 1 秒后出现“查看结算”，点击后单机显示个人分数，联机按玩家编号列出全队得分。 | [GameOverWatcher](Assets/ShooterGame/Scripts/Managers/GameOverWatcher.cs)、[MatchHud](Assets/ShooterGame/Scripts/UI/MatchHud.cs) |

## 历史验证

- **12 月 22 日及以前**　编辑器测过装扮保存与取消、空昵称拦截、透明预览、首页视频、单机角色颜色和大厅 IP 输入。早期敌人测试直接调用伤害方法，发现客户端死亡粒子和碰撞体异常。后续已接入反馈 RPC，仍需实战复测。
- **12 月 23 日记录**　同机多实例测过进退房、四人名单、换装同步、两人开局和断线清理。个人计分通过直接调用伤害方法验证。未覆盖真实键鼠击杀和跨电脑完整对局。
- **12 月 24 日提交**　`dc59ff8` 接入团队血条和结算，`bb96569` 加入 UDP 搜房和三档难度。现有记录未覆盖这些改动的完整验收。

## 本版待测

- [ ] **单机**　从首页入场，检查暂停和恢复、两种视角、受击和死亡。分别触发失败及四波清场胜利。返回首页再开一局，核对血量、分数、波次、面板和鼠标状态。
- [ ] **双机局域网**　分别通过自动搜房和 IP 直连进房。验证换装、同步开局、真实射击、团队血条、个人计分、全员死亡和最终清场。两端各自查看结算并重新建房。
- [ ] **难度与异常情况**　核对三档刷怪数量及节奏。覆盖搜房失败、慢端加载、加载中掉线、房主异常退出及恢复单机。

具体步骤、预期结果和历史测试边界见 [NGO 多人联机开发进度](Docs/NGO多人联机开发进度.md)。

## 广域网联机

ToyRoom 主工程已接入 UOS Sync Relay。大厅支持切换网络模式、建房、点击复制房间码、按码加入。主工程与 ParrelSync 克隆经云中继加入同一房间，双方各生成两名玩家。异网双机、交换房主、四人满房与整局战斗待测。见 [UOS Sync Relay 广域网联机开发方案](Docs/UOSSyncRelay广域网联机开发方案.md)。

## 尚未接入

结算页目前支持返回主菜单。再次开局需从菜单重新进入，尚无原地重试按钮。大厅连接失败提示尚未按超时、拒绝加入等原因细分。
