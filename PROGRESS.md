# ToyRoom 联机开发进度

2026-12-22 更新。首页装扮和局域网大厅已完成本地界面测试。玩家显示名和睡衣颜色仅保存在本机，尚未实现跨端同步。大厅和敌人受击、死亡反馈仍需双端实测。

## 当前实现

| 模块 | 已实现的功能 | 主要脚本 |
| --- | --- | --- |
| 个人装扮 | 编辑显示名、选择 8 种睡衣颜色、拖动旋转预览，本机保存 | `WardrobeView`、`WardrobeProfile`、`WardrobeTurntable` |
| 大厅界面 | 显示本机角色和 ID，按连接状态切换操作面板 | `LobbyView` |
| 房间与开局 | 创建和加入房间，服务器分配出生点，玩家上报就绪，按统一时间开局 | `LobbyManager`、`MatchLoading`、`PlayerNetworkSetup` |
| 玩家控制 | 角色拥有者控制移动和动画，其他玩家接收同步结果。FPS 下可用反引号键切换鼠标 | `OwnerNetworkTransform`、`OwnerNetworkAnimator`、`ViewModeController` |
| 俯视射击 | 本地播放特效，服务器根据弹道重新检测命中并计算伤害，其他客户端播放射击特效 | `MyPlayerShooting`、`PlayerNetworkSetup` |
| FPS 射击 | 客户端发送瞄准方向，服务器检查射速、检测命中并计算伤害。射手收到命中反馈，其他玩家看到第三人称弹道 | `FirstPersonShooting`、`PlayerNetworkSetup` |
| 敌人生成与追踪 | 联机时服务器生成敌人，选择最近的存活玩家并控制移动。Zombunny 使用服务器权威同步位置和动画 | `MyWaveManager`、`MyEnemyMovement` |
| 敌人血量 | 单机扣本地血量。联机由服务器调用 `TakeDamage()`，写入 `networkHealth`，客户端读取同步值 | `MyEnemyHealth` |

## 2026-12-22 装扮与大厅

### 首页与角色预览

- 首页运行时加载右上角的圆形装扮徽章，点击后打开 [Wardrobe.prefab](Assets/Resources/Panel/Wardrobe.prefab)。显示名最多 12 个字符，空白不能保存。返回或按 Esc 放弃修改。
- [WardrobeProfile.cs](Assets/ShooterGame/Scripts/Customization/WardrobeProfile.cs) 使用 PlayerPrefs 保存显示名 `Wardrobe.DisplayId` 和十六进制 RGB 颜色 `Wardrobe.Outfit`。显示名不参与网络身份识别。大厅读取本机资料，游戏内由 `GameManager` 为本机角色应用颜色。
- [RenderTextures](Assets/ShooterGame/RenderTextures) 统一存放首页视频纹理 `RT_StartMenu` 和角色预览纹理 `RT_CharacterPreview`。预览摄像机与 RawImage 在编辑器内绑定同一资源，分辨率为 896 × 896，使用 2× MSAA 和透明背景。

### 局域网大厅

- [LobbyScene](Assets/Scenes/LobbyScene.unity) 左侧展示可旋转的本机角色和显示名。右侧默认显示创建房间、加入房间和返回主菜单。移除了未绑定事件的启动服务按钮。
- 点击加入房间后显示房主 IP 输入面板。地址格式无效时禁用加入按钮。房主可查看人数并开始游戏，访客等待房主开局。
- [LobbyView.cs](Assets/ShooterGame/Scripts/UI/Panels/LobbyPanel/LobbyView.cs) 读取现有连接状态并切换界面。建房、加入、开局和退出沿用原有事件，`LobbyManager` 与端口 `7777` 未改动。
- 常规 UI 文字优先使用 LuckiestGuy，缺少字形时回退到中文字体。文字统一使用纯白或黄色，黄色按钮上的白字加深色描边。

### 验证范围与下一步

| 验证方式 | 结果 |
| --- | --- |
| Unity Play 模式 | 已验证换色、旋转、空白 ID 拦截、保存与取消、重新打开、单人角色颜色、首页视频与透明预览 |
| 大厅交互 | 已走通主菜单进入大厅、IP 格式检查、取消加入和返回主菜单 |
| 模拟连接状态 | 已核对连接中、房主和访客的按钮显隐，只有房主看到开始游戏 |
| 真实双端联机 | 待验证。用两台电脑测试通过 IP 加入、人数变化、连接失败后重试、房主开局及离开房间 |

## 前次进展：敌人受击与死亡反馈

- **受击反馈**。服务器扣血后，先调用 `PlayHitEffects()`，再通过 `PlayHitEffectsClientRpc(hit.point, amount, isCrit)` 通知普通客户端。两端使用同一命中点、伤害值和暴击结果，触发伤害跳字、受击音效、粒子和闪烁。
- **死亡反馈**。受击反馈完成调用后，服务器判断血量。敌人死亡时，`Death()` 调用 `PlayDeathEffectsClientRpc()`。普通客户端将对应敌人标记为死亡，禁用胶囊碰撞体，将对象层设为 0，设置刚体为运动学模式，并播放死亡音效和粒子。
- **避免重复执行**。两个 RPC 都通过 `if (IsServer) return;` 跳过已在本地处理的 Host。联机时只有服务器扣血和加分。单机继续走本地逻辑。

### 敌人反馈 RPC 接入前的测试记录

在同一个 Unity 编辑器的 StartScene 中运行 Host 和客户端，通过本机回环连接。直接在服务器上对 Zombunny 调用 `TakeDamage()`，未经过玩家开枪流程。

| 检查项        | Host      | 普通客户端     |
| ---------- | --------- | --------- |
| 血量         | 从 60 降至 0 | 从 60 降至 0 |
| 死亡动画、下沉、移除 | 正常        | 正常        |
| 死亡粒子       | 播放        | 未播放       |
| 死亡期间的胶囊碰撞体 | 已禁用       | 仍启用       |

这次测试未覆盖两台电脑的完整对局。FPS 实战伤害同步仍待验证。

## 下一步：双端复测同一只 Zombunny

玩家 A 的电脑运行 Host，玩家 B 的电脑作为客户端加入。由 B 使用 FPS 视角射击同一只 Zombunny，先造成一次非致命伤害，再将其击杀。

| 时机 | 两台电脑上的预期结果 |
| --- | --- |
| 非致命命中 | 敌人血量一致，伤害数字和暴击结果一致，每端只触发一次受击音效、粒子和闪烁 |
| 击杀 | 每端只播放一次死亡音效和死亡粒子，死亡动画正常 |
| 尸体下沉期间 | 两端对应敌人的 `CapsuleCollider.enabled` 均为 `false`，随后敌人在两端移除 |

## 后续待核对

- 单机模式下的受击和死亡反馈仍需回归测试。
- `StartSinking()` 当前在本地延迟销毁对象，需核对联机时服务器与客户端的移除时序。
