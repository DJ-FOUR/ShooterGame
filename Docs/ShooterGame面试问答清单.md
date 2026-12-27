# ShooterGame 面试问答清单

**从一次开枪看懂整个项目**

假设你一个人打游戏，面前有一只满血的发条兔。你按下鼠标左键，普通命中一次，兔子从 60 点血变成 40 点。屏幕上飘出「20」，你的分数依然是 0。为什么？

| 玩家看到的事 | 程序实际做的事 | 想看细节就点这里 |
| --- | --- | --- |
| 枪响了 | 射击脚本检查按键和开火间隔，用一条看不见的射线检测前方物体 | [枪口和准星](#q27) |
| 兔子剩 40 点血 | 武器配置决定普通伤害为 20，兔子自己的血量组件执行 `60 − 20` | [配置和当前血量](#q20) |
| 屏幕上飘出 20 | 敌人发一条「刚才造成了伤害」的通知，界面收到通知后显示数字 | [事件](#q08)与[跳字](#q38) |
| 分数仍然是 0 | 这只兔子还活着。再普通命中两次，血量从 40 到 20 再到 0，最后一次才加 10 分 | [死亡处理](#q33)与[击杀计分](#q54) |

这同一枪如果由联机的队友打出，就多出一个问题。两台电脑看到的敌人位置可能有一点差别，最终听谁的？先弄懂[房主和角色归属](#q43)，再看[队友开枪的完整过程](#q52)。

**读题方法**　第一遍看例子，能说清楚前后发生了什么就够了。第二遍看引用框里的「面试回答」，换成自己的话讲。最后再练追问和看源码。文中的小数字例题是推演，标为「简化示例」的代码只保留要解释的部分。

**读代码前先认识四个词**

- **对象和组件**　场景里的一只兔子是一个游戏对象。挂在它身上的血量、移动、攻击脚本是不同组件，各管一件事。
- **预制体（Prefab）和实例**　预制体保存一套可复用的对象配置。生成三只兔子，就有三个实例，各自有自己的位置和剩余血量。
- **字段和方法**　`damage` 这样的字段存一个数，`TakeDamage(20)` 这样的写法表示让对象执行一次操作。括号里的 20 是交给它的参数。
- **帧和回调**　游戏不断更新画面，其中一次更新叫一帧。`Update` 是 Unity 每帧主动调用的一个方法。脚本也可以在某件事发生时通知另一个方法执行，那个被通知的方法叫回调。

> **阅读范围**　按 Git 提交 `a3086c3` 的脚本、场景、预制体和配置整理。[Unity 2022.3.62f3c1](../ProjectSettings/ProjectVersion.txt#L1)，[Netcode for GameObjects 1.12.2](../Packages/packages-lock.json#L142)（下称 NGO），[Unity Transport 1.5.0](../Packages/packages-lock.json#L222)。项目行为按源码和资源静态核对，本次未运行对局。示例中的血量变化、时序和测试预期均为代码推演。已有实测范围见[联机记录](NGO多人联机开发进度.md)与[项目进度](../PROGRESS.md)，具体版本以各记录为准。

<a id="contents"></a>

## 面试前优先练的 12 题

刚开始可以只读 [05 结构体](#q05)、[20 配置与血量](#q20)、[28 伤害计算](#q28) 和 [04 击杀加分](#q04)，用同一只兔子把这四题串起来。再按下面的清单练习。

每道题试着脱稿讲 30～60 秒，能说出**项目例子、原因和一个边界条件**再勾选。

- [ ] [01　用 45 秒介绍项目](#q01)
- [ ] [05　结构体、类和复制语义](#q05)
- [ ] [08　委托、事件和数据面板](#q08)
- [ ] [16　协程在哪一帧交还控制权](#q16)
- [ ] [19　代码写的是 V，为什么空格才能切视角](#q19)
- [ ] [21　输入帧和物理步如何配合](#q21)
- [ ] [24　切视角时谁在控制相机](#q24)
- [ ] [29　一个玩家有两个碰撞体，为什么只扣一次血](#q29)
- [ ] [43　房主、客户端和对象拥有者](#q43)
- [ ] [44　加载到 100% 为什么还不能动](#q44)
- [ ] [52　客户端开枪，谁决定命中和伤害](#q52)
- [ ] [59　掉帧时怎样用 Profiler 定位](#q59)

| 题号 | 练习主题 | 建议带着这个问题读 |
| --- | --- | --- |
| [01～04](#q01) | 项目介绍与职责 | 哪些是我的工作，哪些由现成框架提供？ |
| [05～16](#q05) | C# 语言与集合 | 把这段代码改一行，会发生什么？ |
| [17～26](#q17) | Unity 生命周期、运动与相机 | 脚本、Inspector 和运行时谁决定最终行为？ |
| [27～34](#q27) | 射击、敌人、波次与胜负 | 最后一枪之后还有哪些步骤？ |
| [35～40](#q35) | UI、资源与表现 | 反复打开面板或频繁命中时，哪些对象会复用？ |
| [41～46](#q41) | 单机加载与多人开局 | 哪个条件只代表本机就绪？ |
| [47～58](#q47) | 房间、同步与断线 | 每次消息从哪里发出，谁有权写结果？ |
| [59～64](#q59) | 性能、排错、手写与验收 | 如何拿出证据支持简历里的结论？ |

## 一、项目介绍与职责

[01 45 秒介绍](#q01)　·　[02 个人贡献](#q02)　·　[03 单机和联机共用角色](#q03)　·　[04 击杀加分](#q04)

[返回总目录](#contents)

<a id="q01"></a>

### 01　请用 45 秒介绍你的项目。

面试官刚看到简历时，还不知道这个游戏怎么玩。可以分三句讲，先给对方一个具体画面。

1. **玩家做什么。** 玩家在玩具房里抵御四波敌人，既能从上往下看，也能切到角色眼睛的位置瞄准。
2. **你要解决什么。** 单人只要一台电脑判断命中。两人一起玩时，要让两边对「怪物剩多少血、谁拿了分」有一致的结果。
3. **挑一件你能继续解释的事。** 如果你最熟悉加载，就讲快慢两台电脑怎么一起开始。后面的追问通常会围绕你主动提到的细节展开。

> **面试回答**　ShooterGame 是一款 3D 生存射击游戏。玩家能在俯视和第一人称之间切换，也可以组队打四波敌人。项目用 Unity 的 NGO 联机框架，让房主的电脑同时负责执行游戏规则。每个玩家自己控制移动，伤害、得分和胜负交给房主统一计算。开局时还有一个细节，房主的地图先加载完也不能直接刷怪。大家都要先找到自己的角色、绑好相机和界面，再按同一个时间开始。

**追问 · 绑定是什么意思？** 相机需要知道自己跟着谁，血条需要知道读取谁的生命值。把当前这名玩家的引用交给这些组件，就是这里说的绑定。[看完整推演](#q44)

<a id="q02"></a>

### 02　如果用了现成资源和网络框架，你具体做了什么？

先拿「B 在自己的电脑上按 W，A 也能看到 B 移动」来拆。Unity 提供输入和刚体，NGO 负责传递位置变化。项目要决定三件事，谁能读键盘、谁能提交位置、相机跟着哪个角色。如果这三件事没处理好，B 的一次输入就可能让场上多个角色一起移动。

| 现成能力 | 项目里需要编写和配置的逻辑 | 可现场打开 |
| --- | --- | --- |
| Unity 刚体、相机、物理查询 | 两套移动坐标系、俯视瞄准、枪口遮挡、视角切换 | [移动和转向](../Assets/ShooterGame/Scripts/Player/ThirdPerson/PlayerMovement.cs#L53)、[切换协程](../Assets/ShooterGame/Scripts/Camera/ViewModeController.cs#L353) |
| NGO 生成与同步 | 选谁提交变换，谁能写血量，何时绑定本机角色和上报就绪 | [变换权限](../Assets/ShooterGame/Scripts/Player/OwnerNetworkTransform.cs#L8)、[玩家初始化](../Assets/ShooterGame/Scripts/Player/PlayerNetworkSetup.cs#L117) |
| UOS Sync Relay | 切换传输组件、创建和查询房间、处理取消与超时 | [切换传输](../Assets/ShooterGame/Scripts/Managers/LobbyManager.cs#L159)、[连接流程](../Assets/ShooterGame/Scripts/Network/Relay/UosRoomService.cs#L40) |

> **面试回答**　以角色移动为例，位置同步用的是 NGO 的 NetworkTransform。项目通过子类把位置提交权交给角色拥有者，再在角色生成时关掉操作脚本。加载完成后，各端只给自己拥有的角色开输入。这样我按 W 只控制自己的角色，其他人能通过网络看到结果。

**追问 · 哪些是你本人做过并验证过的？** 上面的口述示例只选自己参与过的部分。比如亲自负责的是大厅，就讲怎样选择传输组件、处理取消和迟到的请求。历史记录里有同机多实例进退房和中继按码加入，个人计分也有直接调用伤害方法的记录。异网双机真实射击到自然结算仍待验收。

**对照阅读**　[核对测试记录](NGO多人联机开发进度.md)

<a id="q03"></a>

### 03　单机和多人共用一套代码，怎么避免生成两个玩家？

同一个玩家预制体可以被创建很多次。单机需要自己创建角色，联机进房时 NGO 已经创建了角色。如果加载战斗地图时再无条件创建一次，就可能多出一名不受网络管理的玩家。

| 执行到哪一步 | 单机 | 联机 |
| --- | --- | --- |
| 谁创建玩家 | `GameManager.Awake` 选出生点并调用 `Instantiate` | 房主审批入房时允许 `CreatePlayerObject`，由 NGO 创建 |
| 战斗场景的 `Awake` 做什么 | 继续走创建和绑定流程 | 检查到网络正在运行，提前 `return`，跳过单机的创建语句 |
| 相机和血条交给谁 | 刚创建的那个玩家 | 本机 `LocalClient.PlayerObject` 指向的玩家 |
| 两边共用什么 | `TryBindLocalPlayer` | 同一个绑定方法 |

**读代码时注意**　`return` 只结束当前这次方法调用。`Awake` 提前返回后，Unity 后续仍会调用启用组件的 `Update`。联机分支就是在这里等网络角色、出生位置和绑定条件到齐。

> **面试回答**　两种模式共用玩家预制体，把创建和绑定分开。单机在进图时自己生成角色，联机复用 NGO 在进房时生成的角色。两条路径拿到本机角色后，都调用同一个方法绑定相机、血条、分数和准星。

**追问 · 为什么不用 Player 标签找一个？** A 和 B 的角色都有这个标签。按标签找到的第一个对象未必归本机所有，所以还要检查 `IsSpawned`、`IsOwner` 和出生位置。[联机等待与绑定](../Assets/ShooterGame/Scripts/Managers/GameManager.cs#L70)

**对照阅读**　[生成与绑定](../Assets/ShooterGame/Scripts/Managers/GameManager.cs#L44) · [入房审批](../Assets/ShooterGame/Scripts/Managers/LobbyManager.cs#L42) · [视角绑定检查](../Assets/ShooterGame/Scripts/Camera/ViewModeController.cs#L127)

<a id="q04"></a>

### 04　挑一个功能，说明你怎样把单机逻辑扩展成联机逻辑。

用「两个人一起打一只兔子」解释最直观。假设兔子剩 40 点血，A、B 都是 0 分，各打出一发 20 点伤害的普通攻击。

| 服务器处理顺序 | 兔子血量 | A 的分数 | B 的分数 | 原因 |
| --- | --- | --- | --- | --- |
| 先处理 A | 40 → 20 | 0 | 0 | 只是受伤 |
| 再处理 B | 20 → 0 | 0 | 10 | B 的这一枪让兔子第一次死亡 |

单机可以直接写 `MyPlayerScores.Scores += 10`，因为只有一个玩家。联机时服务器要知道该改谁的分数。`ScoreKeeper` 就是射手身上的计分组件。服务器处理 B 的射击请求时，把 B 的计分组件作为 `attacker` 参数传给兔子的 `TakeDamage`。这次伤害致死，就把同一个组件交给 `Death`，最后调用它的 `AddScore(10)`。

> **面试回答**　从单机改联机时，我会让伤害处理保留射手信息。谁的请求造成了最后一次有效伤害，就由服务器给谁的计分组件加分。这样敌人负责判断自己有没有死，玩家组件负责保存自己得了多少分。

**追问 · 为什么不看名字？** 两个人可以都叫「小玩家」，名字也可以修改。服务器已经知道当前处理的是哪个网络角色的请求，可以直接沿角色找到计分组件。[两人同时打出致命伤怎么办](#q54)

**对照阅读**　[扣血与死亡](../Assets/ShooterGame/Scripts/Enemy/MyEnemyHealth.cs#L84) · [服务器加分](../Assets/ShooterGame/Scripts/Player/ThirdPerson/MyPlayerScores.cs#L35)

## 二、用项目代码回答 C# 基础题

[05 值和引用](#q05)　·　[06 ref、out、in](#q06)　·　[07 静态与只读](#q07)　·　[08 委托和事件](#q08)　·　[09 退订](#q09)　·　[10 闭包](#q10)

[11 集合选型](#q11)　·　[12 删除过期房间](#q12)　·　[13 多态](#q13)　·　[14 装箱和 GC](#q14)　·　[15 可空向量](#q15)　·　[16 协程](#q16)

[返回总目录](#contents)

<a id="q05"></a>

### 05　`struct` 和 `class` 赋值时分别复制什么？

先猜下面两段代码各自的结果。`var` 只是让编译器根据右边推断类型。第一段的 `a` 和 `b` 都是 `PlayerStats`，第二段的 `x` 和 `y` 都是 `RoomInfo`。

```csharp
var a = new PlayerStats { health = 80 };
var b = a;
b.health = 10;             // a.health 仍为 80

var x = new RoomInfo { currentPlayers = 2 };
var y = x;
y.currentPlayers = 3;      // x.currentPlayers 也变成 3
```

**为什么写法一样，结果不同？**

1. `PlayerStats` 用 `struct` 定义，是值类型。执行 `b = a` 后，b 得到一份数据副本。把 b 的血量改成 10，只改了 b 这份数据。
2. `RoomInfo` 用 `class` 定义，是引用类型。执行 `y = x` 后，两个变量各自保存一份引用，都指向同一个房间对象。因此通过 y 改人数，再通过 x 读也得到 3。
3. 如果接着让 `y = new RoomInfo()`，y 就改为指向另一个房间。此时再改 y 的人数，原来 x 指向的房间仍是 3 人。[C# 值类型](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/builtin-types/value-types)

**放回游戏里**　Tab 面板通过 `ReadStats()` 得到当前数据的一份快照。这里的「快照」指调用那一刻读出的数值。把这份快照里的血量改到 100 并不会给玩家回血，真正的血量由 `MyPlayerHealth` 管理。[读取玩家快照](../Assets/ShooterGame/Scripts/UI/Panels/Stats/StatsPanel.cs#L68)

> **面试回答**　赋值时，结构体复制值，类类型的变量复制引用。面板拿到一份玩家数值，修改它不会改到角色本身。两个变量引用同一条房间信息时，从任意一个变量修改人数，另一个都能看到。

**追问 · 结构体一定在栈上吗？** 值类型描述复制方式，存储位置要看它在哪里使用。比如 `MatchScore[]` 的元素存在数组内。如果某个结构体里又有一个类字段，复制结构体时复制的是那个字段里的引用，两个副本仍可能共享同一对象。

**对照阅读**　[玩家快照](../Assets/ShooterGame/Scripts/UI/Panels/Stats/PlayerStats.cs#L4) · [房间信息](../Assets/ShooterGame/Scripts/Network/RoomInfo.cs#L4)

<a id="q06"></a>

### 06　`ref`、`out`、`in` 什么时候用？传类需要 `ref` 吗？

先理解「方法能否改到调用者手里的变量」。下面是简化示例。三次调用前假设你手里有一个整数 `hp`。

```csharp
static void ChangeCopy(int n) { n -= 20; }
static void ChangeOriginal(ref int n) { n -= 20; }
static void GiveStartHealth(out int n) { n = 100; }

int hp = 60;
ChangeCopy(hp);             // 方法里 n 变成 40，外面的 hp 仍是 60
ChangeOriginal(ref hp);     // n 指向外面那份变量，hp 变成 40
GiveStartHealth(out hp);    // 方法写入结果，hp 变成 100
```

`ref` 允许方法读取并修改调用者已有的变量。`out` 表示由方法负责写出结果，调用者事先可以不给值。`in` 通过只读引用传入，方法内不能直接给这个参数重新赋值。[C# 参数传递](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/keywords/method-parameters)

| 写法 | 调用约定 | 项目例子 |
| --- | --- | --- |
| `ref` | 调用者先赋值，方法可读写原变量 | [Next](../Assets/ShooterGame/Scripts/Audio/ToyRoomSound.cs#L95) 更新 `shotIndex`，下次选音效还能记住上一次的位置 |
| `out` | 调用前可以没有值，方法在正常返回前必须赋值 | [TryFireOnServer](../Assets/ShooterGame/Scripts/Player/FirstPerson/FirstPersonShooting.cs#L206) 返回本次射击是否被接受，同时写出终点、是否打中敌人和是否暴击 |
| `in` | 通过只读引用接收参数，适合评估较大结构体的复制成本 | 可考虑用于较大的只读快照，当前 `TeamRow.ShowScore` 仍按值传递 |

**把射击代码读成一句话**　`TryFireOnServer(direction, out end, out hitEnemy, out isCrit)` 的返回值回答「允许开这一枪吗」。三个 `out` 各自回答「终点在哪」「打中敌人了吗」「暴击了吗」。允许开火且打到墙时，方法可以返回 `true`，同时 `hitEnemy` 为 `false`。

> **面试回答**　普通参数按值传递。需要方法改写原变量时可以用 ref，需要一次带回多个结果时可以用 out。项目里服务器开火检查用返回值表示是否接受请求，用 out 额外返回弹道终点和命中信息。

**追问 · 传类都要写 `ref` 吗？** 用普通参数传入 `response`，方法拿到的引用副本仍指向同一个审批结果，所以 `response.Approved = true` 能生效。只有要让调用方的变量也改指向一个新对象时，才需要考虑 `ref` 等方式。

**对照阅读**　[审批回调](../Assets/ShooterGame/Scripts/Managers/LobbyManager.cs#L42)

<a id="q07"></a>

### 07　`static`、`const`、`readonly` 和私有 setter 各解决什么问题？

假设第一局结束得了 120 分。回到菜单再进入战斗，旧玩家对象已经销毁，为什么代码还要主动清零？

`Scores` 是 `static` 字段，属于类型。销毁旧玩家只清除了那个实例，换场景时这份共享的分数仍可能保留。所以 `GameManager.Awake` 在新一局开始时把分数和屏幕文字一起归零。若只把屏幕改成「0」，下一次刷新还有可能显示旧值。

| 写法 | 先问自己什么 | 在项目中怎么读 |
| --- | --- | --- |
| `static int Scores` | 这份数据归谁 | 同一个运行进程的玩家组件共用这份单机分数 |
| `const int CountdownSeconds = 3` | 编译时能确定吗 | 固定倒计时秒数，在代码里不能再给它赋值 |
| `static readonly int AimPitch` | 能等运行时算一次吗 | 运行时把动画参数名转换成整数 ID，初始化后字段不能随意改写 |
| `readonly HashSet<Collider> targets` | 限制换集合，还是限制改内容 | 仍可向同一集合添加、移除碰撞体 |
| `bool IsFinished { get; private set; }` | 哪些代码能修改这个属性 | 其他组件可以读，写入由波次管理器自己负责 |

> **面试回答**　static 解决数据由谁共享的问题。const 和 readonly 限制赋值时机，私有 setter 则限制谁有权写。比如胜负脚本能查看波次有没有结束，但结束状态由刷怪脚本自己维护。

**追问 · 静态字典能把分数同步到另一台电脑吗？** 两个进程各有自己的内存。A 改了自己那份字典，B 的字典不会跟着变，仍需要通过网络交换数据。[单机分数字段](../Assets/ShooterGame/Scripts/Player/ThirdPerson/MyPlayerScores.cs#L9) · [倒计时常量](../Assets/ShooterGame/Scripts/Managers/MatchLoading.cs#L26)

**对照阅读**　[本局初始化](../Assets/ShooterGame/Scripts/Managers/GameManager.cs#L44) · [动画参数 ID](../Assets/ShooterGame/Scripts/Player/PlayerNetworkSetup.cs#L26) · [只读接口](../Assets/ShooterGame/Scripts/Managers/MyWaveManager.cs#L21)

<a id="q08"></a>

### 08　委托、`Action`、`Func` 和 `event` 有什么关系？

假设第三波开始了。游戏要显示横幅，还要播放提示音。刷怪脚本只掌握「现在是第几波，名字是什么」，显示多久、播放哪段音效由其他组件决定。

**从一行声明开始读。** 这是项目里的事件声明。

```csharp
public static event Action<int, string> WaveStarted;
```

- **委托**可以保存符合某种参数和返回值要求的方法。`Action<int, string>` 规定这些方法接收一个整数和一个字符串，不返回结果。
- **事件**用 `event` 声明。外部可以通过 `+=` 登记要执行的方法，通过 `-=` 取消登记。事件由声明它的类型在内部触发。[C# 事件](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/keywords/event)
- **方法名后面有没有括号很重要。** `OnWaveStarted` 表示把这个方法交出去，`OnWaveStarted(3, "第三波")` 表示现在就调用它。

**把第三波走一遍**

1. 横幅启用时执行 `GameEvents.WaveStarted += OnWaveStarted`。这一步只登记，画面还没变化。
2. 当波次开始，`RaiseWaveStarted` 触发事件，把波次号和名字交给已经登记的方法。
3. 横幅的 `OnWaveStarted` 启动淡入淡出动画。音效组件也收到同一条通知，执行自己的 `Wave` 方法。[横幅订阅](../Assets/ShooterGame/Scripts/UI/WaveBannerUI.cs#L29) · [音效订阅](../Assets/ShooterGame/Scripts/Audio/ToyRoomSound.cs#L44)

> **面试回答**　我用事件把刷怪和提示界面分开。波次开始时只发布一次编号和名字，横幅、音效各自响应。这样以后新增一个提示，不需要把播放细节写进刷怪脚本。

**追问 · `Func<PlayerStats>` 又是什么？** `Func` 可以返回结果。`view.Bind(ReadStats)` 把「将来怎么读数据」交给面板。面板执行 `source()` 时才真正读取一份 `PlayerStats`。波次消息由发布者主动推送，属性值由面板在需要时主动获取。

**对照阅读**　[波次事件](../Assets/ShooterGame/Scripts/Core/GameEvents.cs#L12) · [面板数据源](../Assets/ShooterGame/Scripts/UI/Panels/Stats/StatsView.cs#L19) · [绑定方法](../Assets/ShooterGame/Scripts/UI/Panels/Stats/StatsPanel.cs#L55)

<a id="q09"></a>

### 09　为什么反复进场景之后，横幅或音效可能播放多次？

假设你给横幅写了 `OnEnable`，每次启用时登记一次回调，却漏掉了 `OnDisable` 中的退订。下面只看同一个横幅组件和一次波次通知。

| 做的事 | 每次都退订时，登记了几份 | 漏掉退订时，登记了几份 |
| --- | --- | --- |
| 第一次启用 | 1 | 1 |
| 暂时禁用 | 0 | 1 |
| 再次启用 | 1 | 2 |
| 波次开始，发布一次 | 回调 1 次 | 回调 2 次 |

静态事件 `GameEvents.WaveStarted` 可以比场景里的横幅活得更久。如果事件还保存着旧对象的回调，就可能继续调用旧方法，或让相关托管对象迟迟无法被回收。实际横幅里还有 `StopAllCoroutines`，连续调用有可能表现为动画被重启，光看画面不容易判断回调次数。

> **面试回答**　我会让订阅和退订跟着接收者的有效期走。横幅在启用时订阅，禁用时退订。网络分数在网络生成时订阅，网络移除时退订。普通 C# 类 MatchHud 则由创建它的组件在销毁时调用 Dispose 退订。

**追问 · 如何找到重复的源头？** 在同一台机器记录波次号、发送次数、接收次数和接收组件的实例 ID。发一次，同一个 ID 收两次，先查是否重复登记。两个 ID 各收到一次，就看是否多创建了一个界面。[谁调用 Dispose](../Assets/ShooterGame/Scripts/Managers/GameOverWatcher.cs#L48)

**对照阅读**　[横幅](../Assets/ShooterGame/Scripts/UI/WaveBannerUI.cs#L29) · [分数](../Assets/ShooterGame/Scripts/Player/ThirdPerson/MyPlayerScores.cs#L23) · [团队界面](../Assets/ShooterGame/Scripts/UI/MatchHud.cs#L25)

<a id="q10"></a>

### 10　设置面板为什么先写 `int index = i`，再注册 Lambda？

难度有低、中、高三个按钮，编号分别是 0、1、2。初始化时只是给按钮登记点击后要做的事，真正的点击通常发生在很久以后。

```csharp
// 简化示例，先看可能出错的写法
for (int i = 0; i < 3; i++)
    buttons[i].onClick.AddListener(() => SelectDifficulty(i));
```

`() => SelectDifficulty(i)` 读作「点击时，用 i 调用选择难度的方法」。这个稍后执行的方法用到了外面的变量 i，这就是这里的闭包。三个回调都能访问同一个 i。循环结束时 i 已经变成 3，再按第一个按钮也会读到 3。[C# Lambda 与捕获变量](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/operators/lambda-expressions)

```csharp
// 项目采用的方式，每次进入循环体都创建本轮自己的 level
for (int i = 0; i < difficultyButtons.Length; i++)
{
    int level = i;
    difficultyButtons[i].onClick.AddListener(() => DifficultyChanged?.Invoke(level));
}
```

现在第一轮的 `level` 保留 0，第二轮保留 1，第三轮保留 2。`?.Invoke` 表示有订阅者时才发通知。

> **面试回答**　Lambda 可以把稍后才要执行的代码交给按钮。闭包会保留对外部变量的访问。为了让三个按钮各自记住自己的编号，我在循环体里为每次迭代单独声明一个局部变量。

**追问 · 退订时重新写一个同样的 Lambda 行吗？** 两个写法相同的表达式不保证得到相等的委托。需要退订时，可以保存原来的委托，或者用同一个对象上的命名方法。

**对照阅读**　[滑块和难度按钮](../Assets/ShooterGame/Scripts/UI/Panels/Settings/SettingsView.cs#L52)

<a id="q11"></a>

### 11　为什么项目里同时出现数组、`List`、`Stack`、`Dictionary` 和 `HashSet`？

先看要对数据做什么。想按顺序取第四波时，用下标 3 就能找到。想查「这个房间收到过没有」时，直接拿地址去查更方便。想按 Esc 退回上一层界面时，则需要最后打开的先退出。

| 需求 | 选择与原因 | 常见复杂度 |
| --- | --- | --- |
| 固定顺序的波次 | [数组](../Assets/ShooterGame/Scripts/Config/WaveConfig.cs#L37)按下标取当前波 | 索引 O(1) |
| 逐步增加的队员 UI 行 | [List](../Assets/ShooterGame/Scripts/UI/MatchHud.cs#L21) 能扩容和按序复用 | 尾部追加均摊 O(1) |
| 最后打开的面板先关闭 | [Stack](../Assets/ShooterGame/Scripts/UI/UIFrameWork/Managers/PanelManager.cs#L12) 只操作栈顶 | 出栈 O(1)，入栈均摊 O(1) |
| 反复收到同一房间的回复 | [Dictionary](../Assets/ShooterGame/Scripts/Network/LAN/LanRoomManager.cs#L89) 用地址和端口找旧记录 | 查找平均 O(1) |
| 一轮攻击只伤害同一人一次 | [HashSet](../Assets/ShooterGame/Scripts/Enemy/MyEnemyAttack.cs#L59) 用 `Add` 的返回值判断是否首次加入 | 插入平均 O(1) |

**怎么看表里的 O(1)？** 假设有 4 个和 400 个房间。按已知下标读数组，一般都只需一次定位，这类操作记作 O(1)。逐个检查哪些房间过期，房间越多检查越多，遍历 n 个是 O(n)。它们描述工作量怎样随数据规模变化，不代表花了 1 毫秒或 n 毫秒。

> **面试回答**　我按最常做的操作选集合。波次要按序读，所以用数组。面板后开先关，所以用栈。房间要按地址找记录，所以用字典。近战攻击只关心本轮有没有伤过这个人，所以用集合去重。

**追问 · 为什么写「平均」和「均摊」？** 字典用键的哈希值定位，多个键落在相同位置时要额外比较。列表末尾添加通常很快，偶尔容量不够，要换更大的数组并复制旧数据。把这次较贵的操作分摊到许多次添加上，平均每次仍然很小。整个关面板流程还包含清理和暂停判断，不能只按出栈的成本估算。

<a id="q12"></a>

### 12　发现房间过期时，为什么先存键，之后再删除？

客户端每隔一段时间就会再次收到同一房间的回复。如果每次都新增一行，一个房间很快就会在列表里出现多次。项目把「来源 IP + 游戏端口」当作字典的键，用它识别同一个房间。

假设上一次广播后，列表里只有房间 A 和 B。A 最后一次回复在第 2 秒，B 在第 8 秒。

1. 第 9 秒检查，A 没回复的时长为 `9 − 2 = 7` 秒。条件是 `> 7`，此时仍保留。
2. 第 10 秒检查，A 已经 8 秒没回复，B 才 2 秒。先把 A 的键记入 `expiredKeys`。
3. 当前这轮 `foreach` 遍历完，再按收集的键删除 A。最后统一通知 UI 刷新，B 仍显示在列表中。

这样做可以避免一边使用枚举器逐项访问，一边更改同一容器带来的兼容性问题。下次检查前 `Clear()` 清掉上次收集的键，列表本身可以复用。

> **面试回答**　房间字典用地址和端口去重。收到旧房间回复时更新最后出现时间，只有人数等显示信息改变才通知界面。清理时先找出超时项，再统一删除，每轮最多通知一次。

**追问 · 能精确到刚过 7 秒马上消失吗？** 管理器大约每秒检查一次。超过阈值后还得等下一次检查。`IReadOnlyDictionary` 也只限制外部通过这个接口修改字典，管理器仍然可以更新房间。

**对照阅读**　[更新与清理](../Assets/ShooterGame/Scripts/Network/LAN/LanRoomManager.cs#L89)

<a id="q13"></a>

### 13　项目哪里用了多态？抽象类、接口和组合怎么选？

按 Esc 打开设置和打开结算页面时，管理器都调用 `panel.OnEnter()`。设置页要填回音量和视野，结算页却要画出胜负和得分。同一行代码为什么能做不同的事？

```csharp
// 简化示例，假设界面对象已经完成绑定
BasePanel panel = new SettingsPanel();
panel.OnEnter();   // 执行 SettingsPanel 的实现
```

`BasePanel` 是抽象类，描述所有面板共用的身份和操作，不能直接 `new BasePanel()`。基类把 `OnEnter` 声明成 `virtual`，表示子类可提供自己的实现。子类写 `override` 接管这个方法。变量虽然写着 `BasePanel`，运行时仍会根据它实际指向的对象执行对应实现，这就是这里的多态。

| 关系 | 项目例子 | 为什么这样设计 |
| --- | --- | --- |
| 继承 | 设置页是一种面板 | 复用根对象、打开和关闭的规则 |
| 接口 | 结算结构实现 `INetworkSerializeByMemcpy` | 用一个标记表明它适合按内存复制来传输，字段要求见[第 56 题](#q56) |
| 组合 | 玩家身上有移动、生命、计分组件 | 可以单独停用移动，同时保留生命和分数功能 |

> **面试回答**　面板栈只需要认识 BasePanel。入栈时统一调用 OnEnter，各个子类实现自己的打开逻辑。以后加一种面板，管理器通常不需要再加一个判断它类型的分支。

**追问 · 重载和重写呢？** 重载可以是同名的 `Show(int score)` 和 `Show(int score, bool victory)`，调用时按参数选签名。重写则像上面的 `OnEnter()`，签名一致，具体执行哪个版本取决于实际对象。[入栈调用](../Assets/ShooterGame/Scripts/UI/UIFrameWork/Managers/PanelManager.cs#L45) · [结算页实现](../Assets/ShooterGame/Scripts/UI/Panels/GameOver/GameOverPanel.cs#L28)

**对照阅读**　[面板基类](../Assets/ShooterGame/Scripts/UI/UIFrameWork/Base/BasePanel.cs#L7) · [设置子类](../Assets/ShooterGame/Scripts/UI/Panels/Settings/SettingsPanel.cs#L17) · [结算结构](../Assets/ShooterGame/Scripts/UI/MatchHud.cs#L8)

<a id="q14"></a>

### 14　每帧 `new PlayerStats()` 都会引发 GC 吗？什么叫装箱？

GC 是垃圾回收。程序运行时会申请托管内存，一些对象后来不再被使用，运行时可以回收它们占用的空间。**申请内存和执行回收是两个时间点。** 一帧出现内存分配，不能直接断定这一帧就发生了回收。

```csharp
PlayerStats stats = new PlayerStats();  // 得到一个结构体值
int score = 10;
object boxed = score;                   // 把 int 放进 object，发生装箱
int original = (int)boxed;              // 按原类型拆箱，得到 10
```

第一行的 `new` 初始化一个结构体值，本身不要求为它单独创建托管堆对象。第三行要让 `object` 持有这个整数，于是把值复制进一个对象，这叫装箱。把一个装箱的 `int` 直接拆成 `long` 会失败，应先按 `int` 拆箱再做数值转换。[C# 装箱与拆箱](https://learn.microsoft.com/en-us/dotnet/csharp/programming-guide/types/boxing-and-unboxing)

**回到 Tab 数据面板。** 玩家血量连续 60 帧都等于 80，面板仍然每帧重新计算文字。即使每次显示的都是「生命 80 / 100」，数字转字符串、拼接文字仍可能产生临时分配。可缓存上次显示值，只在变化时更新这一行。

> **面试回答**　我不会只看有没有 new。我会区分创建值类型、装箱和字符串分配。这个项目里我会先在 Profiler 查看面板打开前后的 GC.Alloc，再验证只更新变化的文本能减少多少分配。

**追问 · `List<int>` 会给每个整数装箱吗？** 它能直接存整数，正常添加不需要逐个装箱。列表对象和扩容用的数组仍有内存成本。

**对照阅读**　[生成快照](../Assets/ShooterGame/Scripts/UI/Panels/Stats/StatsPanel.cs#L68) · [每帧刷新](../Assets/ShooterGame/Scripts/UI/Panels/Stats/StatsView.cs#L30)

<a id="q15"></a>

### 15　为什么待播放的弹道终点用 `Vector3?`，不直接用零向量？

`Vector3` 表示一个三维向量，可以用来存一枪的世界坐标终点。若规定坐标 `(0,0,0)` 表示「没有射击」，玩家真的打到世界原点时，这枪就被误判成没开火了。

`Vector3?` 表示一个**可空值类型**。它能表达两种状态，有一个坐标，或者现在没有任何坐标。

| 远端执行到哪里 | `pendingFpsHit` | `HasValue` |
| --- | --- | --- |
| 还没收到射击消息 | `null` | 假 |
| 收到这枪打在原点的消息 | `(0,0,0)` | 真 |
| `LateUpdate` 读取 `.Value`，播完这一枪 | 重新设为 `null` | 假 |

为什么先存下来？接收网络消息时先记下终点，等这一帧较晚的阶段再读取角色动画更新后的枪口位置，让曳光从枪口连向命中点。读取 `.Value` 前先检查 `HasValue`，避免没有值时强行读取。

> **面试回答**　这里要分别表达「有无射击」和「射击的位置」。可空向量用 null 表示没有待播放的射击，世界原点仍然是有效命中点。用完清空，下一帧就不会重复播放。

**追问 · 两条消息在同一次 `LateUpdate` 前到达呢？** 当前只有一个位置可存，第二条可能覆盖第一条，远端可能少画一条线。服务器已经分别计算过伤害。若要求逐发显示，可以改成带长度和过期限制的队列。

**对照阅读**　[接收与消费终点](../Assets/ShooterGame/Scripts/Player/PlayerNetworkSetup.cs#L253)

<a id="q16"></a>

### 16　开一个协程会新建线程吗？`yield return null` 到底停在哪里？

把协程理解成一段**可以执行到一半、下帧接着往下走的代码**。先看下面的简化示例，假设脚本和物体始终启用。猜一下四个字母的打印顺序。

```csharp
void Start()
{
    Debug.Log("A");
    StartCoroutine(Flash());
    Debug.Log("B");
}

System.Collections.IEnumerator Flash()
{
    Debug.Log("C");
    yield return null;
    Debug.Log("D");
}
```

1. 第 1 帧进入 `Start`，先输出 A。
2. `StartCoroutine` 开始推进 `Flash`，立即输出 C。碰到 `yield return null`，暂停的是 `Flash`。
3. 控制权回到 `Start`，继续输出 B。游戏这一帧还有其他工作可以做。
4. 下一帧恢复 `Flash`，从暂停处后面开始，输出 D。最终顺序是 **A → C → B → D**。[Unity 协程手册](https://docs.unity3d.com/2022.3/Documentation/Manual/Coroutines.html)

`IEnumerator` 在这里用来保存这段可继续执行的流程。C# 编译器会为包含 `yield` 的迭代器生成记录位置和必要变量的状态。Unity 在主线程推进它。假设在第一次 `yield` 之前做了 100 毫秒的同步计算，本帧仍会被占用 100 毫秒。

> **面试回答**　分数增加时，我用协程让数字先变大再逐帧恢复大小。每次调整一点就 yield，让下一帧继续。如果很快又得分，就先停掉旧动画，防止两段动画一起改同一个缩放值。

**追问 · 只写 `ScorePunch()` 可以吗？** 直接调用这个迭代器方法只得到一个迭代器，需要有人推进它才执行里面的代码。`StartCoroutine` 把这件事交给 Unity。`async/await` 也是可暂停的写法，它等的是可等待操作的完成，单用 `await` 也不保证开启工作线程。

**对照阅读**　[分数动画](../Assets/ShooterGame/Scripts/Player/ThirdPerson/MyPlayerScores.cs#L88)

## 三、Unity 生命周期、角色控制与相机

[17 生命周期](#q17)　·　[18 禁用和销毁](#q18)　·　[19 Inspector 数值](#q19)　·　[20 配置和血量](#q20)　·　[21 物理步](#q21)

[22 移动方向](#q22)　·　[23 鼠标转向](#q23)　·　[24 切换视角](#q24)　·　[25 相机投影](#q25)　·　[26 编辑器预览](#q26)

[返回总目录](#contents)

<a id="q17"></a>

### 17　`Awake`、`OnEnable`、`Start` 和 `OnNetworkSpawn` 怎么分工？

面试时容易把这些名字背成一长串。先想一个具体问题，**同一个面板第一次显示、关闭、再打开，哪些事要重做？**

| 面板经历的事 | 常见回调 | 适合放什么代码 |
| --- | --- | --- |
| 第一次创建并激活 | `Awake` | 找到自己的组件，缓存引用 |
| 组件变为启用且对象处于激活状态 | `OnEnable` | 开始监听需要响应的事件 |
| 第一次执行 `Update` 之前 | `Start` | 只需做一次的启动工作 |
| 每帧更新 | `Update` | 读输入、推进逻辑 |
| 暂时隐藏整个面板 | `OnDisable` | 取消本轮订阅 |
| 同一个面板又显示出来 | `OnEnable` 再执行 | 重新订阅、刷新显示，已经执行过的 `Awake` 和 `Start` 不会重跑 |

以上假设面板实例一直保留。销毁后重新创建，得到的是另一个实例，它会重新初始化。多个不同脚本的同名回调顺序还要看执行顺序设置和创建时机。[Unity 执行顺序](https://docs.unity3d.com/2022.3/Documentation/Manual/ExecutionOrder.html)

**联机角色多了哪一步？** `Awake` 时就可以拿到身上的移动、动画组件，但「这个角色属于哪台电脑」要等网络生成完成才能可靠使用。`PlayerNetworkSetup.OnNetworkSpawn` 在这时检查 `IsOwner`、发布装扮并关掉操作脚本。网络移除时 `OnNetworkDespawn` 清订阅。单机创建相同预制体时没有联网生成过程。

> **面试回答**　我按数据什么时候可用来选回调。自己的组件在 Awake 缓存，每次启用都需要的订阅放在 OnEnable，一次性的启动工作放在 Start。网络角色的身份判断放到 OnNetworkSpawn，避免过早读取所有权。

**追问 · `Start` 总比 `OnNetworkSpawn` 早吗？** 不能这样假设。例如刷怪器调用 `Instantiate` 创建敌人，接着就在同一段代码里调用 `Spawn()`。敌人的初始血量要在 `Awake` 读好，服务器进入网络生成回调时才能直接使用。

**对照阅读**　[生命周期实现](../Assets/ShooterGame/Scripts/Player/PlayerNetworkSetup.cs#L95) · [生成敌人](../Assets/ShooterGame/Scripts/Managers/MyWaveManager.cs#L117) · [初始血量](../Assets/ShooterGame/Scripts/Enemy/MyEnemyHealth.cs#L42)

<a id="q18"></a>

### 18　禁用脚本、隐藏物体和销毁物体有什么区别？Unity 的空判断有什么特殊之处？

观察队友手里的枪。你点鼠标时，队友的枪不应跟着你的输入开火。队友自己开火时，你又得看见他的枪口闪光。这里就需要让「读输入」和「被调用播放效果」分开。

| 代码 | 执行后还剩什么 | 项目里何时需要 |
| --- | --- | --- |
| `shooting.enabled = false` | 对象和脚本都在，这个脚本停止自动执行 `Update`，其他代码仍可以显式调用它的普通方法 | 关闭远端输入，保留播放枪效的能力 |
| `go.SetActive(false)` | 对象还在，整棵受影响的子树失活，挂在这些对象上的协程停止 | 跳字播放完先隐藏，留给下次复用 |
| `Destroy(go)` | 请求销毁对象及其组件，实际移除有延迟 | 离开游戏后移除不再复用的网络管理器 |

只把脚本的 `enabled` 设为 `false`，该脚本已经启动的协程仍可继续执行。隐藏整个物体会停止它上面的协程，再显示也不会自动接着旧进度运行。[Unity 协程](https://docs.unity3d.com/2022.3/Documentation/Manual/Coroutines.html) · [Destroy](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/Object.Destroy.html)

> **面试回答**　我会按需要控制的范围来选。远端玩家只关输入脚本，开枪表现仍由网络消息调用。跳字要复用就隐藏整个物体。结束会话且不再复用管理器时才销毁它。

**追问 · `Destroy` 后为什么还写 `while (network != null) yield return null`？** 请求发出后，Unity 还需要完成销毁，所以退出协程会等到比较结果变成空。Unity 对象有 C# 这一侧的引用，也有引擎内部的实际对象。后者被销毁后，前者仍可能留着。Unity 重载的 `== null` 能识别这种情况，C# 的 `?.` 和 `??` 并不会使用同一套判断。[UnityEngine.Object](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/Object.html)

**对照阅读**　[远端播放](../Assets/ShooterGame/Scripts/Player/PlayerNetworkSetup.cs#L286) · [等待销毁](../Assets/ShooterGame/Scripts/UI/UIFrameWork/GameRoot.cs#L197)

<a id="q19"></a>

### 19　为什么代码写 `KeyCode.V`，游戏里按空格切视角？伤害到底是 25 还是 20？

先做一次查找练习。打开 `ViewModeController.cs` 会看到 `public KeyCode toggleKey = KeyCode.V;`。这一行给字段一个初始值。已经保存到场景里的组件还有另一份信息，就是上次保存在 Inspector（检视面板）里的值。

**沿着切视角这条线找**

1. 打开 `MainScene`，在 Hierarchy（层级窗口）选中 `Main Camera`。
2. 在 Inspector 找到 `View Mode Controller`，看 `Toggle Key`（切换键）。当前场景保存的是空格，对应场景文件里的数字 32。
3. 游戏里执行 `Input.GetKeyDown(toggleKey)` 时读取该组件当前的字段值，所以应检查空格。只改脚本声明里的初值，已经保存的组件可能继续使用旧值。[读取按键](../Assets/ShooterGame/Scripts/Camera/ViewModeController.cs#L260)

**再看伤害。** 这里多绕了一层。预制体保存的是武器配置资源的引用。射击脚本从该资源把伤害读出来，写进运行时字段。第一人称的武器槽留空时，会去找俯视射击组件上的配置。

| 观察点 | 代码初值 | 当前资源与实际读取 |
| --- | --- | --- |
| 切换键 | [KeyCode.V](../Assets/ShooterGame/Scripts/Camera/ViewModeController.cs#L31) | [Main Camera](../Assets/Scenes/MainScene.unity#L1605) 保存 `toggleKey = 32`，对应空格 |
| 第一人称眼高 | [1.55](../Assets/ShooterGame/Scripts/Camera/ViewModeController.cs#L49) | [场景保存 0.66](../Assets/Scenes/MainScene.unity#L1609)，服务器射击也读取该字段 |
| 单发基础伤害 | [25](../Assets/ShooterGame/Scripts/Config/WeaponConfig.cs#L16) | [俯视武器](../Assets/ShooterGame/Prefabs/Player.prefab#L816)引用[玩具枪配置 20](../Assets/Config/Weapon/DefaultGun.asset#L16)。[第一人称武器留空](../Assets/ShooterGame/Prefabs/Player.prefab#L712)，启动时[复用俯视配置](../Assets/ShooterGame/Scripts/Player/FirstPerson/FirstPersonShooting.cs#L370) |

> **面试回答**　我会从最终读取数值的代码往回查。切换键看相机组件保存的值，伤害看玩家实际引用的武器资源。这个版本空格切视角，普通一枪 20 点。读代码时还要检查初始化或存档有没有再改一次数值。

**追问 · 私有字段怎么也能在 Inspector 里看到？** `private` 限制其他 C# 类直接访问。`[SerializeField]` 告诉 Unity 保存这个符合序列化要求的字段。两件事可以同时成立。这里的序列化就是把数据写入场景、预制体或资源，之后再读回来。[Unity 序列化规则](https://docs.unity3d.com/2022.3/Documentation/Manual/script-Serialization.html)

<a id="q20"></a>

### 20　为什么用 ScriptableObject 配表？多只兔子共用配置，血量会一起减少吗？

想象场上同时有三只兔子。它们出生时都应该有 60 点血，移动速度都一样，击杀每只都加 10 分。如果将来把兔子的基础血量调到 80，最好能在一个地方完成。

`ScriptableObject` 允许我们在项目里单独保存一份数据资源。这里的 `EnemyConfig` 定义有哪些字段，`Zombunny.asset` 保存发条兔这组具体数值。兔子预制体上的 `MyEnemyHealth.config` 指向这份资源。

| 数据放在哪里 | 兔子 A | 兔子 B | 兔子 C |
| --- | --- | --- | --- |
| 共同引用的配置 `config.maxHealth` | 60 | 60 | 60 |
| 每只兔子初始化后的当前血量 | 60 | 60 | 60 |
| 只打中 A 一枪后 | 40 | 60 | 60 |

`Awake` 把配置里的最大血量读到每只兔子自己的 `startingHealth`。单机就在这个字段里扣血。联机由服务器把初始值写入每只兔子自己的 `networkHealth`，之后扣这份网络血量。共享的 `config.maxHealth` 一直保持 60。

> **面试回答**　我把同类敌人共用的基础参数放进 ScriptableObject，把每个实例会变化的状态留在组件上。这样调参集中，受伤时又不会影响其他敌人。已经生成的兔子保存了自己的血量，修改配置也不会自动重算这些实例的当前血量。

**追问 · 新增一种怪要做什么？** 新建敌人配置与预制体，配置指向要生成的预制体，预制体的血量组件也要指回正确配置。把它加入某一波的 `enemies` 数组。联机还要检查网络对象组件、预制体注册和死亡动画事件。若新敌人改为远程攻击，还需要为新的攻击方式写逻辑。

**对照阅读**　[配置结构](../Assets/ShooterGame/Scripts/Config/EnemyConfig.cs#L9) · [发条兔数据](../Assets/Config/Enemy/Zombunny.asset#L15) · [实例状态](../Assets/ShooterGame/Scripts/Enemy/MyEnemyHealth.cs#L54) · [网络预制体列表](../Assets/DefaultNetworkPrefabs.asset#L16) · [波次条目](../Assets/ShooterGame/Scripts/Config/WaveConfig.cs#L7)

<a id="q21"></a>

### 21　为什么在 `Update` 读输入，在 `FixedUpdate` 移动？帧率翻倍会跑更快吗？

这里有两个更新节奏。**渲染帧**决定什么时候采样操作、更新画面。**物理步**是引擎按固定游戏时间推进刚体模拟的一次计算。项目的物理步长是 0.02 秒，所以正常时间倍率下，1 秒大约有 50 步。[FixedUpdate](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/MonoBehaviour.FixedUpdate.html)

**假设一直按住 W，角色速度是每秒 6 个单位。**

1. `PlayerMovement.Update` 读到水平输入 `h = 0`、前后输入 `v = 1`，把它们存在字段里。
2. `FixedUpdate` 读取最近一次保存的方向。每一步应走 `速度 × 时间 = 6 × 0.02 = 0.12` 个单位。
3. 若当前坐标是 `(0,0,3)`，直线前进且没有碰撞时，这一步的目标是 `(0,0,3.12)`。脚本把目标交给 `Rigidbody.MovePosition`。

| 大约 1 秒内 | 渲染 100 帧 | 渲染 25 帧 |
| --- | --- | --- |
| 读取输入次数 | 100 次 | 25 次 |
| 物理更新次数 | 约 50 次，有些画面之间没有物理步 | 约 50 次，有些画面之间有两次物理步 |
| 持续满速时理论目标位移 | `50 × 0.12 = 6` | `50 × 0.12 = 6` |

> **面试回答**　我在 Update 采样并缓存输入，在 FixedUpdate 按固定时间步计算刚体目标位置。每一步都用速度乘这一步的时间。这样在持续输入的情况下，提高画面帧率不会把设定移动速度也翻倍。

**追问 · 为什么俯视写 `Time.deltaTime`，第一人称却写 `Time.fixedDeltaTime`？** 在 `FixedUpdate` 调用过程中，`Time.deltaTime` 返回固定步长，这两处并不会因此产生速度差。[Time.deltaTime](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/Time-deltaTime.html)

**再追问 · 你会改哪里？** 俯视的 `MoveRotation` 现在由 `Update` 调用。如果发现转向抖动，可先缓存目标朝向，再在物理步统一提交并做对照。当前玩家预制体的 `Is Kinematic` 未勾选，物理插值关闭。`MovePosition` 文档主要描述运动学刚体的用法，动态刚体的碰撞和推挤表现需要实测。[Rigidbody.MovePosition](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/Rigidbody.MovePosition.html)

**对照阅读**　[0.02 秒](../ProjectSettings/TimeManager.asset#L6) · [6 单位/秒](../Assets/Config/Player/Player.asset#L17) · [俯视移动](../Assets/ShooterGame/Scripts/Player/ThirdPerson/PlayerMovement.cs#L27) · [第一人称移动](../Assets/ShooterGame/Scripts/Player/FirstPerson/FirstPersonMovement.cs#L75) · [玩家刚体](../Assets/ShooterGame/Prefabs/Player.prefab#L496)

<a id="q22"></a>

### 22　为什么斜走不会快 √2 倍？第一人称抬头按 W 为什么不飞起来？

先把地面看成由 X、Z 两个方向组成的平面，Y 表示高度。沿 Z 前进 1 个单位，长度是 1。同时向右 1 个单位再向前 1 个单位，走的是一个正方形的对角线。

| 按键 | 合成方向 | 原长度 | 速度为 6 时直接相乘会怎样 |
| --- | --- | --- | --- |
| W | `(0,0,1)` | 1 | 速度为 6 |
| D | `(1,0,0)` | 1 | 速度为 6 |
| W + D | `(1,0,1)` | `√(1²+1²) ≈ 1.414` | 速度约为 8.49 |

**归一化**就是保留方向，把非零向量的长度变成 1。第三行变成大约 `(0.707,0,0.707)`，再乘 6，总速度仍为 6。

**第一人称还要处理相机朝向。** 假设抬头后相机前方是 `(0,0.6,0.8)`。直接沿它走会向上移动。代码把 Y 清零，得到 `(0,0,0.8)`，再归一化得到 `(0,0,1)`。只清零却不归一化，就会出现抬头时向前走得更慢的情况。

> **面试回答**　俯视按世界坐标移动，第一人称按相机的水平朝向移动。我先把相机方向投到地面，恢复单位长度，再组合前后左右输入。限制合成向量长度可以避免斜走加速。

**追问 · 换成摇杆半推会怎样？** 俯视当前会把任何非零方向归一化，可能把半推也变成满速。第一人称只在长度大于 1 时归一化，能保留较小输入。俯视也可考虑 `Vector3.ClampMagnitude(direction, 1f)`。

**对照阅读**　[世界方向](../Assets/ShooterGame/Scripts/Player/ThirdPerson/PlayerMovement.cs#L53) · [相机相对方向](../Assets/ShooterGame/Scripts/Player/FirstPerson/FirstPersonMovement.cs#L81)

<a id="q23"></a>

### 23　俯视角的鼠标如何让角色转向？`Plane.Raycast` 和 `Physics.Raycast` 有什么差别？

鼠标只告诉程序你指着屏幕上的哪个像素。把手指放在画面上一点，从摄像机看过去，这一点背后可以有很多不同距离的位置。要让角色转身，得先选出一个三维目标点。

1. `ScreenPointToRay(Input.mousePosition)` 生成一条从相机近裁剪面经过该像素、指向世界里的射线。
2. `Plane.Raycast` 计算这条射线和一张假想水平面的交点。项目把水平面放在 `y = 0.31`。这张面只参与数学计算，不需要给它加地板碰撞体。
3. 假设角色在 `(2,0,3)`，交点是 `(5,0.31,7)`。用目标减自身得到 `(3,0.31,4)`，去掉高度就是 `(3,0,4)`，表示朝右前方看。
4. `Quaternion.LookRotation` 把方向换成旋转，`MoveRotation` 再把这个旋转交给刚体。

> **面试回答**　鼠标转向只需要知道玩家希望朝哪边看，所以用数学平面求交。真正开火得判断前面有没有墙、敌人或道具，这时候才用 Physics.Raycast 查询物理世界中的碰撞体。

**追问 · 为什么指在角色脚下可能出问题？** 去掉高度后，若交点正好在角色的水平位置，方向就是零，无法确定该朝哪边。可以在构造旋转前检查 `sqrMagnitude`，也就是长度的平方。太小时保持旧朝向。

**对照阅读**　[鼠标转向](../Assets/ShooterGame/Scripts/Player/ThirdPerson/PlayerMovement.cs#L60) · [物理命中](../Assets/ShooterGame/Scripts/Player/ThirdPerson/MyPlayerShooting.cs#L82)

<a id="q24"></a>

### 24　开场运镜、俯视跟随和第一人称都要改相机，怎样避免互相覆盖？

这几个脚本操作的是 `MainScene` 里的同一台 `Main Camera`。想象一个脚本把它推到玩家眼前，另一个又按俯视偏移把它拉回天上。即使两个脚本各自算得都对，画面也可能抖动。所以先确定每个阶段由谁改相机。

| 阶段 | 谁写相机 | 如何交接 |
| --- | --- | --- |
| 开局倒计时 | [IntroCameraController](../Assets/ShooterGame/Scripts/Camera/IntroCameraController.cs#L40) | 缓存原角度和正交尺寸，临时禁用跟随，结束时恢复 |
| 俯视 | [CameraFollow](../Assets/ShooterGame/Scripts/Camera/CameraFollow.cs#L16) | 记录相对出生参考点的偏移，在 `FixedUpdate` 中向目标插值 |
| 切换途中 | [视角切换协程](../Assets/ShooterGame/Scripts/Camera/ViewModeController.cs#L353) | 置 `IsTransitioning`，停掉原视角控制，逐帧过渡，完成后启用目标视角 |
| 第一人称 | [ViewModeController.LateUpdate](../Assets/ShooterGame/Scripts/Camera/ViewModeController.cs#L267) | 在角色位置上加眼高，用俯仰和水平角更新相机 |

**按下空格，从俯视切到第一人称的过程**

1. `ToggleView` 检查加载、切换中、输入权限和死亡状态。已经在切换就直接返回，连续按键不会再开一段相机动画。
2. `TransitionToFirstPerson` 令 `IsTransitioning = true`，关闭俯视跟随、移动和射击，记下当前相机位置与旋转。
3. 协程每帧算出新位置和角度。过渡过程中逐步接近眼位，还会隐藏本机角色身体，避免镜头进入模型内部。
4. 到达眼位后，恢复常规透视投影，写入第一人称模式，打开对应的移动、射击和武器显示。之后每帧由 `LateUpdate` 继续跟随眼位。[切换前提与入口](../Assets/ShooterGame/Scripts/Camera/ViewModeController.cs#L289)

> **面试回答**　我按阶段分配相机控制权。开场、日常跟随、视角过渡和第一人称各有负责的代码。切换时关掉旧的控制逻辑，再运行过渡，结束时才启用新模式，防止多个脚本同时修改相机。

**追问 · 第一人称死亡后退回俯视，能再次移动吗？** 恢复相机跟随与恢复角色操作是两个判断。即使跟随恢复了，启用移动脚本仍要求角色存活并且输入已经解锁。

**对照阅读**　[组件启用条件](../Assets/ShooterGame/Scripts/Camera/ViewModeController.cs#L493)

<a id="q25"></a>

### 25　正交与透视有什么区别？切视角时为什么要处理投影矩阵？

想象两只一样大的兔子，一只离镜头近，一只远。透视相机里近处的看起来大，远处的小。正交相机里，如果两只姿态和大小相同，单纯离镜头更远不会使它缩小。俯视希望看清场地和相对位置，第一人称希望有明显的远近感。

**从俯视切进眼睛时，画面有三种变化。**

| 玩家看到的变化 | 代码里的做法 | 解决的问题 |
| --- | --- | --- |
| 镜头沿弧线下降 | 起点是俯视位置，终点是眼位，中间布置一个抬高的控制点，计算二次贝塞尔曲线 | 可以调整中间路径，减少直穿角色的情况 |
| 镜头平稳转向 | 用 `Quaternion.Slerp` 在两个旋转之间取中间值 | 让朝向连续变化 |
| 远处的物体逐渐显得更小 | 构造正交、透视两套投影矩阵，对应元素逐一插值 | 避免某一帧突然改变整个画面的透视关系 |

**插值**可以先理解成「知道起点和终点，求走到某个进度时的值」。例如从 10 到 20，线性插值进度为 0.3 时得到 `10 + (20 − 10) × 0.3 = 13`。项目还用 `SmoothStep` 调节进度，让开头和结尾慢一点。

> **面试回答**　相机过渡要同时处理位置、朝向和投影。位置用曲线路径，旋转用四元数插值，投影做矩阵过渡。最后恢复目标相机的正常投影设置。

**追问 · 为什么要 `ResetProjectionMatrix()`？** 投影矩阵规定三维场景如何映射到画面。手动写入后，相机会继续使用自定义矩阵。收尾时重置它，后续调整视野角 FOV 或正交尺寸才会由正常参数重新生成投影。[Camera.projectionMatrix](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/Camera-projectionMatrix.html)

**对照阅读**　[构造两种投影](../Assets/ShooterGame/Scripts/Camera/ViewModeController.cs#L459) · [矩阵插值](../Assets/ShooterGame/Scripts/Camera/CameraProjectionUtils.cs#L7)

<a id="q26"></a>

### 26　你写过哪些编辑器工具？如何防止预览状态污染场景？

想调第一人称眼高和枪的位置时，每次都从菜单开始、等待加载、进入战斗再切视角会很慢。项目里有一个 Unity 编辑器窗口，菜单入口是 `Tools → 第一人称预览`。它可以临时把相机切换到预览姿态。

这里有两类改动，必须分开处理。

- **只为看效果的改动**　进入预览前保存相机位置、旋转、正交开关、视野参数、武器和角色身体的显示状态。结束预览时还原。
- **开发者想保存的参数**　调整眼高或枪模型的局部位置时，用 `Undo.RecordObject` 记录修改，方便编辑器撤销操作。

举个问题。假设原俯视相机很高，预览时降到角色眼前。若直接保存这个姿态，下次运行时 `TryBindPlayer` 会把眼前的位置当成原来的俯视位置，切回俯视就可能回错地方。因此工具在场景保存前、离开编辑模式以及窗口禁用时都检查是否需要退出预览。

> **面试回答**　项目里的第一人称预览窗口把临时预览状态和可保存的参数分开处理。预览开始时缓存原状态，结束或准备保存场景时恢复，对真正的参数修改则保留撤销能力。

**追问 · 为什么打开窗口还可能提示找不到角色？** 当前工具在编辑模式下查 `Camera.main` 和带 Player 标签的角色。若角色要等游戏运行后才创建，此时场景里就可能找不到它。要提高工具可用性，可以让窗口接收指定预制体并管理临时预览实例。[窗口查找对象](../Assets/ShooterGame/Scripts/Camera/Editor/FirstPersonPreviewWindow.cs#L78)

**对照阅读**　[窗口事件](../Assets/ShooterGame/Scripts/Camera/Editor/FirstPersonPreviewWindow.cs#L40) · [进入与恢复](../Assets/ShooterGame/Scripts/Camera/Editor/FirstPersonPreviewWindow.cs#L189) · [俯视基准缓存](../Assets/ShooterGame/Scripts/Camera/ViewModeController.cs#L197)

## 四、从开枪到通关

[27 枪口遮挡](#q27)　·　[28 伤害与概率](#q28)　·　[29 攻击去重](#q29)　·　[30 寻路](#q30)

[31 波次推进](#q31)　·　[32 难度计算](#q32)　·　[33 死亡动画](#q33)　·　[34 胜负判定](#q34)

[返回总目录](#contents)

<a id="q27"></a>

### 27　两种视角的子弹怎么实现？为什么有时枪口在墙后面？

先分开「屏幕上看到的亮线」和「谁被打中」。当前开火时就做物理查询，马上得到命中点。`LineRenderer` 负责把枪口到终点画成一条亮线，粒子、灯光和声音让开火更明显。伤害不需要等一颗实体子弹飞完整段距离。

**为什么俯视要发射两条射线？** 假设玩家身体在一堵薄墙前，枪模型太长，枪口已经伸到墙的另一侧。

1. 若只从枪口向前检测，这堵墙已经在射线起点后面，可能被漏掉。
2. 因此先从身体向枪口做一次短距离检测。如果中间有障碍，就把本次射线起点拉回到命中表面靠玩家一侧约 0.01 个单位。这里调整的是检测起点，枪模型本身没有被缩短。
3. 从调整后的起点沿枪口前方再查一次，最远 100 个单位。前方被墙挡住时，攻击就有机会先命中墙。

**第一人称怎么做？** 玩家用屏幕中心的准星瞄准，所以本地从屏幕中心构造相机射线，用查询结果决定曳光终点。枪模型在画面下方，画线时仍从模型枪口出发。相机和枪口位置不同，近墙时仍需专门验证遮挡。联机的最终伤害另看[第 52 题](#q52)。

> **面试回答**　这个项目采用即时射线射击。俯视先处理身体到枪口的遮挡，再沿枪口方向查询。第一人称用屏幕中心瞄准，枪口曳光负责呈现结果。

**追问 · LayerMask 和 Tag 怎么区分？** `Shootable` 掩码决定本次射线查哪些层，`Enemy` 标签或血量组件帮助代码判断命中的物体该不该扣血。第 6 层对应的单层掩码是 `1 << 6`，即二进制里只打开对应的一位。当前代码没有单独指定触发器查询策略，误命中时还要检查全局设置。[Physics.Raycast](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/Physics.Raycast.html)

**对照阅读**　[俯视开火](../Assets/ShooterGame/Scripts/Player/ThirdPerson/MyPlayerShooting.cs#L74) · [第一人称开火](../Assets/ShooterGame/Scripts/Player/FirstPerson/FirstPersonShooting.cs#L234) · [标签和层](../ProjectSettings/TagManager.asset#L7)

<a id="q28"></a>

### 28　普通一枪多少伤害？打死一只兔子最快要几枪？

先把配置翻译成游戏里的意思。武器的 `damage = 20` 代表普通伤害，`critRate = 0.2` 代表每次有 20% 的概率暴击，`critMultiplier = 2` 代表暴击造成 `20 × 2 = 40` 点伤害。发条兔满血是 60。下面假设每枪都打中同一只兔子，没有其他人帮忙。

| 情况 | 第一枪之后 | 第二枪之后 | 结论 |
| --- | --- | --- | --- |
| 普通、普通 | 60 − 20 = 40 | 40 − 20 = 20 | 还要第三枪 |
| 普通、暴击 | 60 − 20 = 40 | 40 − 40 = 0 | 两枪 |
| 暴击、普通 | 60 − 40 = 20 | 20 − 20 = 0 | 两枪 |
| 暴击、暴击 | 60 − 40 = 20 | 伤害超过剩余血量，最低记 0 | 两枪 |

> **面试回答**　这把枪普通伤害 20，暴击伤害 40，所以一枪打不死满血兔子。最快两枪，前两枪都没暴击时需要三枪。配置里的开火间隔是 0.15 秒，理论射速约每秒 6.67 发，实际还会受帧率和服务器检查影响。

**追问 · 两枪击杀概率为什么是 36%？** 把四行里唯一失败的情况挑出来，两枪都没暴击。假设两次随机独立，每枪不暴击的概率是 0.8，两次都是普通伤害的概率为 `0.8 × 0.8 = 0.64`。剩下的 `1 − 0.64 = 0.36` 就是两枪击杀概率。长期平均单发伤害为 `0.8 × 20 + 0.2 × 40 = 24`，实际单枪只会打出 20 或 40。

**对照阅读**　[武器配置](../Assets/Config/Weapon/DefaultGun.asset#L16) · [满血兔子](../Assets/Config/Enemy/Zombunny.asset#L17) · [本地计时与暴击](../Assets/ShooterGame/Scripts/Player/FirstPerson/FirstPersonShooting.cs#L180)

<a id="q29"></a>

### 29　一只怪同时碰到两名玩家，每名玩家又有多个碰撞体，会扣几次血？

先区分两个对象。`Collider` 是碰撞体，一个角色的身体和脚可能各有一个。`MyPlayerHealth` 是管理整名玩家生命值的组件。攻击覆盖三个碰撞体时，里面可能只有两名玩家。

**为什么需要两个集合？**

1. 敌人用 `OnTriggerEnter` 和 `OnTriggerExit` 增删 `targets` 中的碰撞体，回答「此刻哪些部位还在范围里」。如果 A 的脚离开了，但身体还在，A 仍然可以被打中。
2. 到了攻击时刻，先清空上一轮的 `attackedPlayers`，再移除已经销毁、禁用或失活的碰撞体。
3. 对每个部位调用 `GetComponentInParent<MyPlayerHealth>()`，沿父级找到它属于谁。`attackedPlayers.Add(health)` 第一次加入返回真，重复加入返回假。只有真才调用 `TakeDamage`。

| 遍历到的碰撞体（假设顺序） | 对应角色 | 本轮首次加入 | 结果 |
| --- | --- | --- | --- |
| A 的身体 | A | 是 | 尝试伤害 A |
| A 的脚 | A | 否 | 跳过 |
| B 的身体 | B | 是 | 尝试伤害 B |

> **面试回答**　一个集合记录持续接触的碰撞体，另一个集合只记录这一轮已经攻击过的玩家。这样同一名玩家有多个碰撞体也只尝试扣一次血，其他同时站在范围里的队友仍会受到攻击。

**追问 · 两只怪同时打 A 呢？** 每只怪都有自己的集合。当前玩家无敌时间配置为 0，低难度兔子一次伤害为 8，若两只都成功攻击，A 会从 100 降到 92，再降到 84。若无敌时间大于零，第二次伤害还要过玩家自己的计时检查。[兔子伤害](../Assets/Config/Enemy/Zombunny.asset#L19)

**再追问 · 为什么用 Trigger？** 攻击范围只关心谁进来、谁出去。触发器可以检测重叠而不靠阻挡来表示攻击范围。排查不触发时检查碰撞体、Is Trigger、刚体以及项目的层碰撞设置。[OnTriggerEnter](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/MonoBehaviour.OnTriggerEnter.html)

**对照阅读**　[一次范围攻击](../Assets/ShooterGame/Scripts/Enemy/MyEnemyAttack.cs#L59) · [无敌时间为 0](../Assets/Config/Player/Player.asset#L16) · [扣血保护](../Assets/ShooterGame/Scripts/Player/ThirdPerson/MyPlayerHealth.cs#L89) · [兔子触发器](../Assets/ShooterGame/Prefabs/Zombunny.prefab#L5353)

<a id="q30"></a>

### 30　敌人怎样选目标并绕过障碍？为什么有时会继续追刚死的玩家？

这里有两道不同的问题。**先追谁**由游戏脚本决定，**怎样绕过障碍走到那里**交给 Unity 的导航系统。NavMesh 是地图上提前计算出来的可行走区域，NavMeshAgent 是让敌人在这片区域上寻路和移动的组件。

假设敌人的位置是 `(0,0,0)`，存活玩家 A 在 `(3,0,4)`，B 在 `(0,0,6)`。脚本比较直线距离，A 距离 5，B 距离 6，于是先选 A。

1. 以兔子为例，大约每 0.5 秒调用一次 `FindNearestPlayer`，跳过死亡玩家，记录离自己最近的存活者。
2. 两次重选之间，仍然每帧把当前目标的位置交给 `SetDestination`。目标走动，敌人的目的地也会更新。没有目标就清理旧路径。
3. 如果 A 在选完后立刻死亡，敌人保存的角色引用还可能存在。等下一轮重选时，才会跳过 A 改追 B。

> **面试回答**　联机时由服务器运行敌人寻路，普通客户端关闭自己的导航和移动逻辑。服务器定期选目标，平时持续更新这个目标的目的地。这样减少了找人的次数，代价是换目标可能稍慢。

**追问 · 隔一堵墙还选 A 合适吗？** 直线距离 5 并不能证明路线更短。如果实际绕路要走 15，B 反而更近。可先按平方距离筛少量候选，再检查可达性和路径长度，或者在当前目标死亡时立即触发重选。

**对照阅读**　[寻路与选人](../Assets/ShooterGame/Scripts/Enemy/MyEnemyMovement.cs#L26) · [重选间隔](../Assets/ShooterGame/Prefabs/Zombunny.prefab#L5200)

<a id="q31"></a>

### 31　上一波没打完会刷下一波吗？如何解释这个波次状态机？

会。看这个脚本时，先记住 `remaining` 代表「这一波还有几只没生成」。它不会在玩家击杀敌人时减少。

**沿着低难度第一波走一遍。** 忽略帧调度带来的小误差，假设没有暂停，配置也都有效。

| 时刻 | `waveIndex` | `remaining` | 当前执行的事 |
| --- | --- | --- | --- |
| 开局 | −1 | 0 | 先等 2 秒，尚未进入第一波 |
| 等待到期 | 0 | 4 | `BeginNextWave` 设好第一波，发横幅通知，本帧返回 |
| 下一次允许刷怪的 `LateUpdate` | 0 | 3 | 生成第 1 只，计时器设为 1.2 秒 |
| 再过三个生成间隔 | 0 | 0 | 第 4 只生成，计时器改为 6 秒 |
| 6 秒波间等待结束 | 1 | 6 | 开始第二波，无需检查第一波还有几只活着 |

上表里，玩家看到的波数从 1 开始，数组下标 `waveIndex` 从 0 开始。每次计时到期，代码根据「还有没有待生成数量」决定生成一只，还是切到下一波。最后一次波间等待也走完后，才设置 `IsFinished`。

> **面试回答**　波次管理器按计时器和剩余生成数量推进。第一波四只都生成以后，就开始计算波间等待时间。玩家清怪慢时，上一波和下一波的敌人可以同时留在场上。

**追问 · 第四波一定刷小象吗？** 当前每次从敌人类型数组随机选择，再从三个刷怪点随机选位置。小象进入了候选数组，仍有可能一次都没被抽中。如果要保证至少一只，先固定一个名额，再随机分配剩余名额。

**对照阅读**　[刷怪循环](../Assets/ShooterGame/Scripts/Managers/MyWaveManager.cs#L35) · [关卡数据](../Assets/Config/Wave/Level01.asset#L15) · [随机抽取](../Assets/ShooterGame/Scripts/Managers/MyWaveManager.cs#L94) · [三个刷怪点](../Assets/Scenes/MainScene.unity#L755)

<a id="q32"></a>

### 32　中难度会刷多少只？为什么有人觉得难度增加得特别快？

以中难度第一波为例。难度编号 `Level` 分别是低 0、中 1、高 2。中难度的 `SpawnScale = 1 + 1 × 0.5 = 1.5`，这个值同时参与了两步计算。

1. **数量增加。** 基础 4 只乘 1.5 得到 6 只。每一波都是先乘倍率，再用 `RoundToInt` 取最接近的整数。
2. **计时加快。** 代码每帧执行 `timer -= Time.deltaTime * spawnScale`。现实经过约 0.8 秒时，计时器就扣了 `0.8 × 1.5 = 1.2` 秒，所以 1.2 秒的间隔缩短到了约 0.8 秒。开场和波间等待同样受影响。

| 难度 | 前四波数量 | 合计 | 第一波出怪间隔 | 移速倍率 | 攻击伤害倍率 |
| --- | --- | --- | --- | --- | --- |
| 低 | 4、6、6、8 | 24 | 1.2 秒 | 1 | 1 |
| 中 | 6、9、9、12 | 36 | 0.8 秒 | 1.15 | 1.25 |
| 高 | 8、12、12、16 | 48 | 0.6 秒 | 1.30 | 1.50 |

单只敌人也变强了。中难度兔子的基础移速 3.5 会乘以 1.15，变成 4.025。基础攻击伤害 8 乘以 1.25，变成 10。联机由房主一侧负责实际生成、寻路和攻击，普通客户端本地保存的难度不会另算一轮伤害。

> **面试回答**　中难度计划生成 36 只。玩家感觉压力上升，既因为单位时间内出现的敌人更多，也因为单个敌人跑得更快、打人更疼。上一波还没清完时，存活数量还可能继续累积。

**追问 · 高难度的第一波耗时减半吗？** 4 只之间有 3 个间隔，所以低难度从第一只到第四只约 `3 × 1.2 = 3.6` 秒。高难度 8 只之间有 7 个间隔，约 `7 × 0.6 = 4.2` 秒。单个间隔减半，整波反而稍长。

**对照阅读**　[倍率公式](../Assets/ShooterGame/Scripts/Config/GameplaySettings.cs#L8) · [计算本波数量](../Assets/ShooterGame/Scripts/Managers/MyWaveManager.cs#L67)

<a id="q33"></a>

### 33　敌人血量归零后，为什么没有立刻 `Destroy`？

敌人死亡有三个不同的时刻。**不能再造成伤害、屏幕上播放死亡动画、对象从场景中移除**，它们不必发生在同一帧。

1. **命中这一帧。** 假设兔子剩 20 血，又受到 40 点伤害。扣血后取 `Mathf.Max(0, 20 − 40)` 得到 0。脚本先写 `IsDead = true`，再进入 `Death(attacker)`，避免后续伤害重复结算。
2. **进入死亡表现。** 停掉敌人移动与导航，禁用胶囊碰撞体，设置刚体状态，触发动画参数 `Death`，播放音效和粒子并结算分数。此时仍能看到兔子的模型。
3. **动画播放到指定位置。** 兔子的死亡动画里有一个事件，事件名是 `StartSinking`。Unity 播到这个位置时会调用同名方法，敌人才开始下沉。
4. **下沉开始约 1 秒以后。** 单机延时销毁本地对象。联机时由服务器调用 `NetworkObject.Despawn()`，让网络中的这个敌人退出生成状态，其他端也移除对应副本。

> **面试回答**　我把死亡判定和对象回收分开。血量到零时停止战斗逻辑并结算一次，让动画和粒子有时间显示。等死亡动画事件触发下沉，再由单机本地或联机服务器负责移除对象。

**追问 · 换了一套动画，尸体一直留着，查哪里？** 先看动画状态机是否真的进了 Death，再看新动画有没有 `StartSinking` 事件、对象上有没有对应方法，最后检查服务器是否进入延迟回收协程。这里的 1 秒从开始下沉计算。[下沉与回收](../Assets/ShooterGame/Scripts/Enemy/MyEnemyHealth.cs#L179)

**对照阅读**　[死亡和下沉](../Assets/ShooterGame/Scripts/Enemy/MyEnemyHealth.cs#L141) · [动画事件](../Assets/ShooterGame/Models/Characters/Zombunny.fbx.meta#L332)

<a id="q34"></a>

### 34　最后一只怪死了为什么还没赢？最后一人同时死亡呢？

先记住两个条件。**胜利要看「以后还有没有怪」和「现在场上还有没有怪」。** 只看后者会出错，第一波提前清空、第二波还没出现的 6 秒里，场上也可能一只怪都没有。

- `waveManager.IsFinished` 回答以后还会不会再刷。最后一只生成后，还有最后一次波间等待。
- `CountAliveEnemies()` 的方法名里虽然有 Alive，实际实现是查找场景中的 `MyEnemyHealth` 组件并取长度。死亡后还在下沉的活动对象也会被数到。
- 开局前 3 秒跳过胜利检查。之后约每 0.25 秒更新一次敌人数。波次结束且采样数为零时，`clearDuration` 开始累计，条件中断就归零，持续 1.5 秒才判胜。

**举一个低难度时间例子。** 假设最后一只敌人在第 80 秒生成，第 82 秒死亡，第 84 秒下沉结束并移除。波次管理器要等到约第 86 秒才结束最后的 6 秒等待。两项都满足以后，再持续清场约 1.5 秒，约第 87.5 秒判胜。接收结果后还要等约 1 秒才出现查看按钮。实际时间会受检查间隔和帧率影响。

> **面试回答**　我会分别检查波次是否已经结束、场上的敌人对象是否全部移除，并要求持续清场一段时间。这样可以避免在两波之间误判通关，也能让死亡表现正常播完。

**追问 · 最后一人也死了呢？** 正常流程先查全员死亡，成立就判负并返回。同一次检查里两边都满足时，失败优先。联机至少需要一名在线玩家，所有人的角色和生命组件都就绪且全部死亡才判负。只死了房主，队友仍活着就继续。

**对照阅读**　[判定顺序](../Assets/ShooterGame/Scripts/Managers/GameOverWatcher.cs#L70) · [全员死亡](../Assets/ShooterGame/Scripts/Managers/GameOverWatcher.cs#L200) · [场景参数](../Assets/Scenes/MainScene.unity#L771) · [实际计数](../Assets/ShooterGame/Scripts/Managers/GameOverWatcher.cs#L128)

## 五、UI、资源与表现

[35 面板栈](#q35)　·　[36 滑块与 MVP](#q36)　·　[37 暂停](#q37)　·　[38 伤害跳字和对象池](#q38)　·　[39 换装与材质](#q39)　·　[40 视频和音效](#q40)

[返回总目录](#contents)

<a id="q35"></a>

### 35　面板为什么需要栈和字典两套容器？它们会重复存对象吗？

假设你按 Esc 打开设置，又点击「返回主菜单」，游戏弹出确认框。此时需要回答两个问题，按返回先关哪个页面，下次打开设置还需不需要重新创建按钮和滑块。

| 动作 | `PanelManager` 的栈，从底往顶读 | `UIManager` 的字典 |
| --- | --- | --- |
| 第一次打开设置 | 设置 | 载入设置预制体，保存创建出的界面对象 |
| 弹出确认框 | 设置 → 确认 | 多缓存一个确认框对象 |
| 取消返回 | 设置 | 隐藏确认框，保留对象 |
| 关闭设置 | 空 | 设置对象也隐藏，仍可复用 |
| 再次打开设置 | 设置 | 按路径找到旧对象，重新显示 |

栈里放的是 `BasePanel` 逻辑对象。`Push` 会调用上一层的 `OnPause`，再绑定新界面并调用 `OnEnter`。`Pop` 时执行 `OnExit`，移除栈顶，再调用下层的 `OnResume`。这些是项目自己定义的方法。字典里保存的则是通过 `Resources.Load` 加载预制体、再用 `Instantiate` 创建的 GameObject。它负责真正显示按钮和文字。

> **面试回答**　栈解决的是页面顺序，字典解决的是界面复用。关闭常用的设置面板时，我可以让逻辑退出、界面隐藏。再次打开时可以复用同一个界面对象。属性和结算这种只服务一局的页面，关闭时则从缓存移除并销毁。

**追问 · 上一层 `OnPause` 等于整个游戏暂停吗？** 它只是给上一层面板一个通知。基类默认实现甚至可以什么都不做。时间是否暂停由 `ApplyPause` 检查整个栈决定，见[第 37 题](#q37)。

**再追问 · 切回首页时怎么防止出现两套 UI？** `GameRoot.Awake` 先检查静态 `Instance`。已有实例就销毁新出现的重复对象，首个实例用 `DontDestroyOnLoad` 保留自身和子级 `GlobalCanvas`。场景加载完成后调用 `PopAll` 清理面板。单例负责去重，跨场景存活由 Unity 的对象生命周期机制负责。[单例与切场清理](../Assets/ShooterGame/Scripts/UI/UIFrameWork/GameRoot.cs#L32)

**对照阅读**　[入栈与出栈](../Assets/ShooterGame/Scripts/UI/UIFrameWork/Managers/PanelManager.cs#L45) · [界面缓存](../Assets/ShooterGame/Scripts/UI/UIFrameWork/Managers/UIManager.cs#L25) · [关闭策略](../Assets/ShooterGame/Scripts/UI/UIFrameWork/Managers/PanelManager.cs#L103)

<a id="q36"></a>

### 36　用拖动一次音量条说明 MVP。为什么要 `SetValueWithoutNotify`？

MVP 将一个界面分成三个角色。**View（视图）** 管理屏幕上的控件，**Presenter（协调者）** 负责接收操作、安排读写，**Model（数据模型）** 负责保存数据和约束数值范围。

**把音乐滑块从 80% 拖到 50% 时，跟着 0.5 这个值走。**

1. `SettingsView` 收到滑块的 `onValueChanged`。滑块给出的值是 0.5，界面把它乘 100 显示成「50%」，再发出 `VolumeChanged` 通知，包含音乐通道和 0.5。
2. `SettingsPanel.OnVolumeChanged` 收到通知，调用 `AudioSettings.Set` 写入音乐通道。
3. `AudioSettings` 用 `Clamp01` 把值限制在 0～1，保存后触发 `Changed`。这个数据类不用知道滑块长什么样。
4. `AudioManager.Apply` 收到变化，找到混音器的 `musicVol` 参数。混音器用分贝，脚本用 `20 × log10(0.5) ≈ −6.02 dB` 换算。输入接近零时直接用 −80 dB，避免对零取对数。
5. 关闭面板时再保存设置。下一次打开，直接用当前数据填回滑块。

> **面试回答**　界面负责读操作和显示百分比，设置面板负责把这次操作交给数据模型。模型变化后，音频管理器才去修改混音器。这样更换滑块样式时，音量保存和换算逻辑可以继续用。

**追问 · 回填为什么用 `SetValueWithoutNotify`？** 假设模型已经是 0.5，打开界面只是想把滑块摆到一半。如果程序赋值也触发控件事件，就可能重新走一遍刚才的写入流程。这个方法只设置显示值，不触发该回调，所以代码会另外更新百分比文字。

**对照阅读**　[控件事件](../Assets/ShooterGame/Scripts/UI/Panels/Settings/SettingsView.cs#L99) · [设置逻辑](../Assets/ShooterGame/Scripts/UI/Panels/Settings/SettingsPanel.cs#L76) · [数据修改](../Assets/ShooterGame/Scripts/Audio/AudioSettings.cs#L31) · [写入混音器](../Assets/ShooterGame/Scripts/Audio/AudioManager.cs#L70)

<a id="q37"></a>

### 37　为什么单机按 Esc 能暂停，联机却不能让所有玩家一起停下来？

先把「我能不能按键」和「世界里的时间还走不走」分开。**模态面板**指打开后会接管当前操作的面板。你在点设置时，鼠标左键应该点按钮，不能同时让角色开枪。

| 在战斗中做的事 | 本机能否继续正常移动射击 | 游戏时间 | 原因 |
| --- | --- | --- | --- |
| 单机按 Esc | 否 | 暂停 | 设置页既是模态面板，又要求暂停 |
| 联机按 Esc | 打开设置的这一端不能正常操作 | 继续 | 本机输入被拦截，队友仍要继续游戏 |
| 按 Tab 看属性 | 可以 | 继续 | 属性面板为非模态，也没有请求暂停 |

**用一个容易漏掉的情况理解恢复逻辑。** 假设单机原时间倍率是 0.5，打开设置时先记住 0.5，再设成 0。随后又打开确认框。关闭确认框时，栈里仍有设置页，所以不能恢复。等设置页也关掉，才恢复成原先的 0.5。如果直接写死为 1，就会丢失原来的速度。

> **面试回答**　设置面板根据当前场景和是否联网决定要不要暂停。单机通过 timeScale 暂停，联机只限制本机输入，所以玩家开设置期间仍可能被敌人攻击。恢复时间时要看栈里还有没有其他请求暂停的面板。

**追问 · 时间倍率为 0，UI 为什么还能动？** `Update` 仍可被调用，受缩放的 `deltaTime` 为零，常规物理步和 `WaitForSeconds` 的等待不再推进。横幅使用不受该倍率影响的 `unscaledDeltaTime` 和 `WaitForSecondsRealtime`。另外，已经收到结果后打开的结算面板有自己独立的暂停设置。[Time.timeScale](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/Time-timeScale.html)

**对照阅读**　[暂停条件](../Assets/ShooterGame/Scripts/UI/Panels/Settings/SettingsPanel.cs#L47) · [恢复原时间](../Assets/ShooterGame/Scripts/UI/UIFrameWork/Managers/PanelManager.cs#L111) · [本机输入判断](../Assets/ShooterGame/Scripts/UI/UIFrameWork/GameRoot.cs#L26) · [横幅动画](../Assets/ShooterGame/Scripts/UI/WaveBannerUI.cs#L46) · [结算选项](../Assets/ShooterGame/Scripts/UI/Panels/GameOver/GameOverPanel.cs#L22)

<a id="q38"></a>

### 38　伤害数字怎么从世界坐标落到 UI 上？连发时怎么复用？

一枪打中兔子，服务器或单机逻辑知道的是「打在房间里的哪个位置」。UI 需要的是「在画布的哪个位置画数字」。中间要做两次转换。

1. `MyEnemyHealth` 把命中点上移 0.6 个世界单位，发出 `DamageDealt`。上移是为了把数字显示到更容易看清的位置。
2. `WorldToScreenPoint` 用相机把三维坐标换成屏幕上的像素位置。若点在相机背后，代码跳过显示。
3. `ScreenPointToLocalPointInRectangle` 再将像素位置换成画布内部的局部坐标。当前使用屏幕空间覆盖模式（Overlay），这一步相机参数传 `null`。之后再加少量随机水平偏移，减少数字重叠。[Unity 坐标转换 API](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/RectTransformUtility.ScreenPointToLocalPointInRectangle.html)

**对象池具体省了什么？** 假设同时出现三个数字，开始时池为空，于是创建甲、乙、丙三个对象。动画播完后隐藏它们，用 `Finished` 通知生成器，把它们压回栈。下一枪来时直接弹出其中一个，重设文字、字号、位置、颜色和动画。若上一枪是红色暴击，这一枪是普通伤害，就不能沿用旧颜色。

> **面试回答**　我会先把世界命中点转换成画布局部坐标，再取一个空闲的跳字对象播放。池里没有可用对象才创建，播放结束就隐藏并归还，减少连续射击时反复创建和销毁界面对象。

**追问 · 项目里所有特效都池化了吗？** 当前跳字池按需增长，没有容量上限。第一人称打墙粒子仍会创建并延时销毁。优化前要分别看两条路径的频率和成本。

**对照阅读**　[坐标转换](../Assets/ShooterGame/Scripts/UI/DamagePopupSpawner.cs#L28) · [画布模式](../Assets/Scenes/MainScene.unity#L1240) · [第一人称墙面特效](../Assets/ShooterGame/Scripts/Player/FirstPerson/FirstPersonShooting.cs#L295) · [借出与归还](../Assets/ShooterGame/Scripts/UI/DamagePopupSpawner.cs#L48) · [重置与播放](../Assets/ShooterGame/Scripts/UI/DamagePopup.cs#L36)

<a id="q39"></a>

### 39　两名玩家用同一个睡衣材质，怎么做到颜色不同？点取消会同步吗？

想象 A 穿红色睡衣，B 穿蓝色睡衣。两人可以共用相同的布料贴图和材质，只给各自负责绘制模型的 Renderer 指定不同的颜色。

1. **预览。** 点蓝色色块，`SelectColor` 先给预览模型着色。此时只是看看效果。
2. **取消或保存。** 取消会关闭界面。保存才调用 `WardrobeProfile.Save`，把昵称和颜色写进本地 `PlayerPrefs`，再触发 `OutfitSaved`。
3. **联机发布。** 本机拥有的玩家组件收到通知后，把颜色和昵称分别写进自己的网络变量。其他电脑拿到变化后，对那名玩家的模型和名字进行更新。
4. **实际绘制。** `ApplyOutfit` 指定共享材质。`Tint` 用 `MaterialPropertyBlock` 给指定 Renderer 覆盖 `_Cloth` 颜色。这样 A 的颜色可以单独变化。

> **面试回答**　装扮分成预览、保存和联机发布三步。预览时只改预览模型，保存后才写本地记录并同步给队友。渲染时共用基础材质，各个角色通过属性块设置自己的衣服颜色。

**追问 · 直接改材质会怎样？** 修改大家共用的那份材质属性可能让所有引用它的角色一起变色。访问 `renderer.material` 则可能生成该渲染器自己的材质副本。项目里敌人受击闪白用了这种访问方式，可以在大量刷怪时检查材质实例数。单凭用了属性块，还无法断言实际绘制次数下降。[Renderer.material](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/Renderer-material.html)

**对照阅读**　[预览与保存](../Assets/ShooterGame/Scripts/Customization/WardrobeView.cs#L57) · [本地持久化与着色](../Assets/ShooterGame/Scripts/Customization/WardrobeProfile.cs#L15) · [更新昵称](../Assets/ShooterGame/Scripts/Player/PlayerNameplate.cs#L28) · [敌人材质](../Assets/ShooterGame/Scripts/Enemy/MyEnemyHealth.cs#L48)

<a id="q40"></a>

### 40　菜单背景视频和战斗音效各怎么做？怎么避免它们干扰操作？

**先看首页。** `VideoPlayer` 负责解码视频，输出到 `RT_StartMenu`。这是一个 Render Texture，可以理解成一张内容不断被更新的纹理。`VideoBackground` 上的 `RawImage` 把这张纹理画在按钮后面。背景关闭了 `Raycast Target`，这样 UI 点击检测不会选中它。

假如首页只有黑屏，可以分两步看。先检查播放器的帧号是否推进、目标纹理里有没有画面。纹理已经有内容，才继续查 `RawImage` 引用、颜色、透明度和显示层级。这样能把「视频本身没播」与「播了但 UI 没显示」区分开。

**再看战斗。** `ToyRoomSound` 预先准备 16 个声源供一部分短音效复用。举例来说，本机枪声的优先级数值是 48，远端枪声是 130，这套代码里数值越小越优先。若声源都在用，本机枪声可以优先替换重要性更低的声音。没有合适的声源时就跳过这次播放。

> **面试回答**　菜单视频由播放器输出到纹理，再由 UI 显示，背景不参与点击。战斗里的一部分短音效用固定数量的声源复用，满载时按优先级取舍，让本机开枪等重要反馈更容易听清。

**追问 · 16 是所有声音的总上限吗？** 敌人自己身上的声源和结算声源还有单独的播放路径。音效挑选还用了独立的 `System.Random`，这样多播一次随机音效不会额外消耗玩法使用的那一组随机数。[本机与远端枪声](../Assets/ShooterGame/Scripts/Audio/ToyRoomSound.cs#L133)

**对照阅读**　[视频输出](../Assets/Scenes/StartScene.unity#L386) · [UI 取样](../Assets/Scenes/StartScene.unity#L1036) · [声源与随机数](../Assets/ShooterGame/Scripts/Audio/ToyRoomSound.cs#L17) · [选择播放通道](../Assets/ShooterGame/Scripts/Audio/ToyRoomSound.cs#L102)

## 六、单机加载与多人开局

[41 单机加载](#q41)　·　[42 进度条](#q42)　·　[43 房主和拥有者](#q43)　·　[44 联机就绪](#q44)　·　[45 出生点](#q45)　·　[46 统一倒计时](#q46)

[返回总目录](#contents)

<a id="q41"></a>

### 41　从点击「单人游戏」到能操作角色，按顺序讲一遍。

这题先只看**单机**。三个场景按 `StartScene → LoadingScene → MainScene` 排列。中间场景的用途是尽快显示一张能更新的加载界面，让它在战斗地图加载和开场运镜期间继续工作。

1. **点击按钮。** 首页按钮调用 `StartUIManager.OnSinglePlayerButtonClick`，再进入 `LoadOnce`。第一次点击把 `switching` 设为真并开始异步加载 `LoadingScene`。如果马上再点一次，会被这个标志拦住。
2. **加载界面出现。** `LoadingScene` 的 `LoadingCanvas` 上挂着 `MatchLoading`。它在 `Awake` 里把 `Current` 指向自己，通过 `DontDestroyOnLoad` 让这张画布切到战斗地图后还能保留。
3. **让出一帧，再开始载入地图。** 这个脚本的 `Start` 是协程。先 `yield return null`，等下一帧再调用 `SceneManager.LoadSceneAsync("MainScene")`。返回的 `AsyncOperation` 是一个可以查询进度与完成状态的对象，代码把它保存在 `mapLoad`。加载操作在继续，`Update` 也能继续刷新百分比。
4. **创建单机玩家。** 当 `MainScene` 被激活时，`GameManager.Awake` 生成玩家并绑定相机、血条、分数和准星。角色已经存在，`MatchLoading.Current` 也还存在。因此 `IsLoading` 仍然为真，输入和刷怪都被限制。
5. **倒计时结束。** 本机完成加载并达到最短展示时间后，开始约 3 秒的开场运镜。运镜结束时请求销毁加载对象。`OnDestroy` 清掉 `Current`，后续检查时 `IsLoading` 才变为假。

> **面试回答**　我把进入战斗拆成显示加载页、载入地图、创建并绑定玩家、开场运镜四步。地图激活后仍保留加载画布和加载状态，让玩家不会在运镜期间提前移动，怪物也不会提前生成。

**追问 · 为什么单机没调用联机的解锁方法，也能移动？** 单机没有 `OnNetworkSpawn` 里统一关闭输入脚本的那一步。单机移动脚本每帧会自己检查是否仍在加载，加载标志消失后才能正常读输入。[俯视输入检查](../Assets/ShooterGame/Scripts/Player/ThirdPerson/PlayerMovement.cs#L27)

**对照阅读**　[按钮入口](../Assets/ShooterGame/Scripts/UI/StartUIManager.cs#L54) · [LoadingCanvas](../Assets/Scenes/LoadingScene.unity#L139) · [加载入口](../Assets/ShooterGame/Scripts/Managers/MatchLoading.cs#L41) · [单机玩家](../Assets/ShooterGame/Scripts/Managers/GameManager.cs#L44) · [输入条件](../Assets/ShooterGame/Scripts/UI/UIFrameWork/GameRoot.cs#L26) · [倒计时与清理](../Assets/ShooterGame/Scripts/Managers/MatchLoading.cs#L206)

<a id="q42"></a>

### 42　为什么加了 2 秒保底，地图加载 5 秒却不用等 7 秒？

先分清「Unity 报告地图加载了多少」和「界面决定显示多少」。这两个值可能不同。地图非常小时，加载画面可能一闪而过，所以这里设置了 2 秒最短显示时间。保底计时与加载同时进行。

假设进入计时后的第 0.5 秒，Unity 报告地图进度为 0.8。

1. 时间完成比例是 `0.5 ÷ 2 = 0.25`。`Clamp01` 用来把结果限制在 0 到 1。
2. 地图完成比例是 0.8。`Min` 取两者较小的值，得到 0.25，所以界面显示 25%。
3. 显示之前还会向下取整。只要 `mapLoad.isDone` 和最短时间两个条件没有同时满足，最高只能显示 99%。两者都满足才显示 100%。

| 示例 | 地图状态 | 预期显示 |
| --- | --- | --- |
| 已过 0.5 秒 | 已完成 | 25%，受时间进度限制 |
| 已过 2 秒 | 进度 0.4，未完成 | 40%，受地图进度限制 |
| 已过 5 秒 | 刚完成 | 100%，可以继续检查下一阶段 |

> **面试回答**　进度条受真实加载进度和最短展示时间共同限制。快地图至少展示 2 秒，慢地图如果第 5 秒才完成，计时早就满足了，所以第 5 秒就能进入下一步。之后的开场运镜另外计算。

**追问 · 为什么网上常说进度卡在 0.9？** 如果代码主动设置 `allowSceneActivation = false`，Unity 可以把操作停在 0.9，等重新允许激活才继续，此时 `isDone` 仍为假。当前单机路径没有这样设置。排查时同时看 `mapLoad.progress`、`mapLoad.isDone`、`elapsed` 和屏幕百分比。[Unity 场景激活规则](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/AsyncOperation-allowSceneActivation.html)

**对照阅读**　[进度公式](../Assets/ShooterGame/Scripts/Managers/MatchLoading.cs#L152) · [配置值](../Assets/Scenes/LoadingScene.unity#L162)

<a id="q43"></a>

### 43　Host、Server、Client、Owner 到底分别描述谁？

**先把 A、B 当成两台电脑，PA、PB 当成游戏里的两个角色。** A 点击创建房间，B 点击加入。A 和 B 的屏幕上都能看见 PA 和 PB，所以两台电脑内存里都各有一份 PA 和一份 PB。下文说「A 上的 PB」，指房主电脑里代表 B 那名角色的对象。

- **Server（服务器）** 负责整局统一的判断，例如谁扣血、谁得分。
- **Client（客户端）** 负责本机玩家操作、显示画面和接收结果。
- **Host（房主）** 在这个项目里同时承担前面两种角色。所以房主那台电脑的 `IsServer` 和 `IsClient` 同时为真。
- **Owner（拥有者）** 针对某个网络对象。`IsOwner` 回答「我这台电脑的本地客户端，是眼前这个对象的拥有者吗」。

假设角色正常生成，PA 属于 A，PB 属于 B。表中的前三个布尔值看本机 `NetworkManager`，最后一个看当前这个角色。

| 所在机器 | 检查的副本 | IsHost | IsServer | IsClient | IsOwner |
| --- | --- | --- | --- | --- | --- |
| A | PA | 真 | 真 | 真 | 真 |
| A | PB | 真 | 真 | 真 | 假 |
| B | PA | 假 | 假 | 真 | 假 |
| B | PB | 假 | 假 | 真 | 真 |

**手算最容易混的第二行。** 假设 A 的本地编号是 0，B 的是 1。PB 的 `OwnerClientId` 为 1。在 A 上检查 PB，比较的是 `1 == 0`，所以 `IsOwner = false`。A 依然是服务器，所以 `IsServer = true`。在 B 上检查同一个 PB，比较变成 `1 == 1`，所以 `IsOwner = true`。

> **面试回答**　我先确定代码在哪台机器上跑，再看它正在处理哪个对象。A 可以不拥有 B 的角色，却能以服务器身份给 B 扣血。B 拥有自己的角色，可以读本机输入，但不能直接写由服务器管理的血量。

**追问 · B 明明拥有 PB，为什么加载期间还不能走？** 看这一行 `bool allow = allowGameplay && IsOwner;`。`&&` 要求两边都为真。刚生成时传入 `false`，所以 `false && true` 仍为假。倒计时结束传入 `true`，B 上的 PB 才满足 `true && true`。如果换成 B 上的 PA，就算传入 `true`，结果也是 `true && false`。

**对照阅读**　[血量权限](../Assets/ShooterGame/Scripts/Player/ThirdPerson/MyPlayerHealth.cs#L35) · [输入开关](../Assets/ShooterGame/Scripts/Player/PlayerNetworkSetup.cs#L167)

<a id="q44"></a>

### 44　房主已经显示 100%，客户端还在加载。服务器在等什么？

沿用[第 43 题](#q43)的两台电脑。A 是房主，B 是普通客户端。屏幕上的 100% 只告诉 A「我的地图和展示时间都好了」。服务器还要知道两件事，网络切场这一轮有没有结束，各个玩家能不能实际进入战斗。

**第一段，谁发起加载？**

A 点开始后，`LobbyManager.OnStartGameClick` 让 NGO 载入 `LoadingScene`。各端的 `MatchLoading` 在 `Awake` 订阅加载事件。等加载场景这一轮结束，`loadingSceneReady` 才为真。A 再通过 NGO 发起 `MainScene` 的加载，B 跟随这次网络切场。各端在 `OnLoad` 里记录自己的地图操作。

**第二段，假设 A 快、B 慢。**

1. A 的 `mapLoad.isDone` 已为真，2 秒也过去了，A 显示 100%。B 还在加载，A 的 `mapReady` 仍为假。`Update` 末尾的 `else if (mapReady) WaitForPlayers();` 不成立，这一帧就到此为止。
2. 网络地图加载事件结束，各端收到 MainScene 那一轮的完成通知。处理超时情况后，`mapReady` 变真。现在 `GameManager.Update` 可以进行出生位置分配和本机绑定。
3. 假设 A 的相机已经绑好，B 还没有。A 调用 `PlayerBound` 保存本机角色。等 A 的 `WaitForPlayers` 再执行时，只发一次就绪报告。服务器检查到 PB 还没好，会提前返回，下帧继续查。
4. B 绑定成功后，也通过 PB 调用 `ReportReadyServerRpc`。服务器在 PB 那份组件上检查已分配出生点且仍在加载，条件通过才把 `ReadyOnServer` 改成真。
5. A 再检查当前在线的所有玩家，PA 和 PB 都就绪了，才下发一个共同的开局时刻。此时还要经历[第 46 题的倒计时](#q46)。

这里的 **RPC** 是远程过程调用。B 在自己的电脑上发出请求，由 A 这台服务器执行指定的方法。发送和执行可能隔着若干帧。

| 检查点 | 由谁改变 | 只证明了什么 |
| --- | --- | --- |
| `ready` | 每台机器的 `MatchLoading.Update` | 本地地图操作完成且展示时间达标 |
| `mapReady` | 本机收到 MainScene 这一轮 `OnLoadEventCompleted` | 此轮网络切场已有结果，超时者另行处理 |
| `localPlayer` | 本机 `GameManager` 成功绑定后调用 `PlayerBound` | 已找到本机玩家，应用出生点并绑定视角和 UI |
| `reportedReady` | 本机调用就绪 RPC 前置为真 | 本机已走到发送分支，避免每帧重复发 |
| `ReadyOnServer` | 服务器在该玩家的 RPC 中检查出生点和加载状态 | 服务器已接受这名玩家的就绪报告 |

> **面试回答**　我把联机开局分成本机加载、网络切场、角色绑定、就绪上报和统一倒计时。房主到 100% 只说明本机加载完了。要等服务器确认当前在线玩家都完成绑定，才能下发开局时刻。

**追问 · 到了 100% 一直不动，先查哪三个值？** 先看 A 的 `mapReady`。如果为真，再看 B 的 `MatchLoading.localPlayer` 是否已经拿到 PB。若已拿到，就对照 B 的 `reportedReady` 和 A 上 PB 的 `ReadyOnServer`，区分「发过」和「服务器已接受」。

**再追问 · B 永远没准备好呢？** 切场事件带有超时名单，服务器会断开超时远端。地图这一轮完成后还有单独的绑定期限，服务器等绑定超时会回菜单。当前配置取 120 秒。判断剩余人数时看的是当前在线列表。

**对照阅读**　[房主开始游戏](../Assets/ShooterGame/Scripts/Managers/LobbyManager.cs#L346) · [切场与事件](../Assets/ShooterGame/Scripts/Managers/MatchLoading.cs#L57) · [逐个检查玩家](../Assets/ShooterGame/Scripts/Managers/MatchLoading.cs#L176) · [服务器接收报告](../Assets/ShooterGame/Scripts/Player/PlayerNetworkSetup.cs#L48) · [120 秒](../Assets/Scenes/LobbyScene.unity#L3487) · [两类超时](../Assets/ShooterGame/Scripts/Managers/MatchLoading.cs#L95)

<a id="q45"></a>

### 45　为什么出生位置由服务器分配，却由玩家自己执行传送？

假设 A、B 各自在自己电脑上随机选一个出生点。A 可能认为 B 在左边，B 认为自己在右边，两人也可能刚好选中同一个位置。所以由服务器统一分配地点。至于谁能提交玩家的真实位置变化，本项目交给拥有者，见[第 51 题](#q51)。

**服务器怎样判断这个点能不能用？** 战斗地图先检查九个预设偏移点，相邻间距 2.5。对于已经分配过的玩家，同时看对方的预留出生点和当前位置。代码比较的是平方距离 `sqrMagnitude < 4`。

- 假设只考虑水平距离，A 已在 `(0,0)`，候选点在 `(1,0)`。距离平方是 1，小于 4，太近。
- 若候选点在 `(2.5,0)`，距离平方是 6.25，通过这项检查。用平方比较就不必先求平方根。
- 预设点都不可用时，才往更外面的圈查找，并用 `NavMesh.SamplePosition` 检查附近有没有可行走区域。

**B 怎么知道分给自己的位置？** `AssignPosition` 把 xyz 位置与玩家编号 w 一起放进网络变量。比如 `(2.5,0,0,2)` 的前三个数是位置，最后的 2 表示局内 2 号玩家。`w > 0` 也表示已经分配。B 确认自己有权限后清掉刚体原速度，设置位置和朝向，再调用 `Teleport`，让网络同步组件按传送处理。

> **面试回答**　服务器统一选点解决分配冲突，角色拥有者负责应用位置，符合本项目的移动同步权限。编号与坐标放在同一个值里，也能用编号判断位置有没有分配完成。

**追问 · 这样能保证绝不出生在墙里吗？** 预设点依赖场景布置，现有检查主要防止玩家互相重叠。扩圈时检查了附近的导航网格，也没有完整验证角色体积。可以进一步使用采样命中点，再按角色的胶囊碰撞体检查障碍。

**对照阅读**　[分配算法](../Assets/ShooterGame/Scripts/Managers/GameManager.cs#L115) · [候选坐标](../Assets/Scenes/MainScene.unity#L1147) · [位置与编号](../Assets/ShooterGame/Scripts/Player/PlayerNetworkSetup.cs#L38) · [应用出生点](../Assets/ShooterGame/Scripts/Player/PlayerNetworkSetup.cs#L69)

<a id="q46"></a>

### 46　为什么广播一个开局时刻，不能每端收到消息后各数 3 秒？

假设 A 和 B 都收到了「三秒后开始」这句话。A 在第 100 秒立刻收到，B 的网络慢了 0.4 秒才收到。各自从收到消息的时间再等 3 秒，A 会在 103.00 秒开始，B 要到 103.40 秒。如果把「开始的绝对时刻」告诉两边，就能减少这部分差异。

项目里的计算可以拆成两行读，以下为简化表示。

```csharp
double playAt = serverNow + 0.25 + 3; // 服务器确定开局时刻
double remaining = playAt - now;      // 每台电脑按当前服务器时钟估算剩余时间
```

`0.25` 是预留给消息传递的秒数，`3` 是运镜秒数。假设服务器发送时读到 100.00 秒，两台机器拿到的目标都是 103.25 秒。

| 观察时刻（按服务器时钟） | 剩余时间 | 预期行为 |
| --- | --- | --- |
| A 在 100.00 收到 | 3.25 秒 | 继续显示加载页 |
| B 在 100.40 收到 | 2.85 秒 | 运镜从约 5% 位置接上 |
| 任一端在 103.25 或之后检查 | ≤ 0 秒 | 完成运镜、解锁本机角色并销毁加载对象 |

**B 为什么从 5% 开始？** 收到消息时剩 `103.25 − 100.40 = 2.85` 秒。3 秒运镜已经过去了 0.15 秒，`0.15 ÷ 3 = 5%`。因此 B 直接从这个位置开始看，不需要重新从头等满 3 秒。

> **面试回答**　服务器发统一的开局时间，各端每帧都用目标时间减当前服务器时钟。晚到的消息会让运镜从相应进度开始，减少因为接收先后造成的开局偏差。

**追问 · 能保证同一帧解锁吗？** 两台电脑的帧率不同，对服务器时间的估计也可能有偏差。各端会在自己的某一帧检查到剩余时间小于等于零，再执行解锁。验证时分别记录目标时刻和本机解锁那一帧读到的服务器时间，比较两者之差。

**对照阅读**　[统一时间与倒计时](../Assets/ShooterGame/Scripts/Managers/MatchLoading.cs#L202)

## 七、房间、同步与断线

[47 局域网搜房](#q47)　·　[48 中继房间](#q48)　·　[49 取消和重试](#q49)　·　[50 网络变量和 RPC](#q50)　·　[51 移动同步](#q51)　·　[52 队友开枪](#q52)

[53 两种射击校验](#q53)　·　[54 击杀归属](#q54)　·　[55 血量与红屏](#q55)　·　[56 团队结算](#q56)　·　[57 房主断线](#q57)　·　[58 退出清理](#q58)

[返回总目录](#contents)

<a id="q47"></a>

### 47　局域网自动搜房是怎么做的？能搜到房却进不去，查什么？

局域网里，B 刚打开房间列表时，可能根本不知道 A 的 IP 地址。**IP 用来找到哪台电脑，端口用来找到那台电脑上哪个服务。** 所以先通过广播寻找愿意回复的房主，再按指定地址建立游戏连接。

1. **找房。** B 的 `LanDiscoveryClient` 使用临时 UDP 端口，每隔 2 秒向局域网的 `47777` 端口广播 `TOYROOM_DISCOVER`。UDP 可以直接发一条数据报，搜房阶段还不需要为每个房主建立游戏连接。
2. **应答。** A 建好局域网房间后，`LanDiscoveryServer` 监听 `47777`。收到匹配消息，向发来请求的地址回复一段 JSON 文本，里面有房间名、当前人数和游戏端口。
3. **列出房间。** B 先检查数据长度、游戏标识、协议版本和端口。假设消息来自 `192.168.1.20`，正文说游戏端口为 `7777`，B 就把这个组合交给房间列表去重。
4. **真正加入。** B 点击那一行才交给 Unity Transport，连接 `192.168.1.20` 的 `7777` 端口。输入 IP 直连则可以跳过前面的广播步骤。

> **面试回答**　自动搜房负责获得连接地址，NGO 和传输组件负责真正进房。发现服务使用 47777，默认游戏端口是 7777。UDP 回复可能丢失，也可能重复，所以用周期广播、去重和过期清理维护列表。

**追问 · 搜得到却连不上呢？** 先确认房主仍在大厅，列表可能还留着最近几秒的旧记录。用相同地址直连做对照。若直连成功，查列表中的 IP、端口和加入条件。若也失败，继续查游戏端口、房主审批和两端网络预制体配置。搜房接收循环每帧最多处理 10 条，避免消息积压时一帧做太多工作。[过期判断见第 12 题](#q12)

**对照阅读**　[搜房客户端](../Assets/ShooterGame/Scripts/Network/LAN/LanDiscoveryClient.cs#L63) · [房主应答](../Assets/ShooterGame/Scripts/Network/LAN/LanDiscoveryServer.cs#L47) · [加入游戏](../Assets/ShooterGame/Scripts/Managers/LobbyManager.cs#L300)

<a id="q48"></a>

### 48　广域网怎么联机？有云中继，为什么房主退出仍会影响整局？

局域网广播通常只在当前局域网里使用。A 和 B 各自在家上网，B 就不能指望按同样的广播流程找到 A。广域网模式换成「房间码找到房间，中继负责转发数据」的方式。

| 阶段 | A 创建房间 | B 输入房间码加入 |
| --- | --- | --- |
| 拿到房间信息 | 申请创建房间，检查是否已经分配中继服务 | 按码查询，检查房间版本、是否开放、是否已满 |
| 启动网络 | 交给 `RelayTransportNetcode` 房间数据并启动 `StartHost` | 配置同一类传输组件并启动 `StartClient` |
| 确认真正连上 | 等待中继连接并查询房间是否就绪，取得有效房间码 | 等待中继连接和 NGO 客户端连接确认 |

代码还会检查 `relayConnected`、`network.IsConnectedClient` 和有效的非空房间码，条件全满足才把 `Joined` 置为真。拿到一串房间码，只能说明拿到了查房或展示房间的信息。

> **面试回答**　这里把传输数据和执行游戏规则分开。UOS 中继负责帮两端建立通信并转发数据，房主那台电脑仍负责敌人、伤害和胜负。当前没有房主迁移功能，所以 A 退出后，中继不会接手运行游戏逻辑。

**追问 · 两种模式都最多四个人吗？** 广域网配置的 `Capacity` 为 4，包括房主，查询和审批都有检查。局域网名单的 `VisibleRows = 4` 只说明一屏显示四行。不能根据这个界面数字推出局域网容量上限。

**再追问 · 开局后还能加入吗？** 房主开局就停止局域网应答。中继模式下审批还会检查是否已开始。局域网在加载结束后的战斗期，审批条件与中继模式不同。要单独测试战斗中输入 IP 直连，才能确认这条路径的实际表现。

**对照阅读**　[传输选择](../Assets/ShooterGame/Scripts/Managers/LobbyManager.cs#L159) · [建房和加入](../Assets/ShooterGame/Scripts/Network/Relay/UosRoomService.cs#L65) · [连接状态](../Assets/ShooterGame/Scripts/Network/Relay/UosRoomService.cs#L153) · [房主审批](../Assets/ShooterGame/Scripts/Managers/LobbyManager.cs#L42) · [可见行数](../Assets/ShooterGame/Scripts/UI/Panels/LobbyPanel/LobbyRoster.cs#L10)

<a id="q49"></a>

### 49　点了取消后，上一轮的云请求才返回，怎么避免误加入？

这个问题发生在操作和返回结果不同步时。假设你查找房间甲，感觉网络慢就点取消，紧接着又查找房间乙。此时两次请求可能按照相反顺序返回。只看「现在是否正在连接」很容易把甲的旧回复当成乙的结果。

`attempt` 是当前连接尝试的编号，`ticket` 是某次请求发出时记住的编号。`int ticket = ++attempt` 会先把 `attempt` 加 1，再把新值存进 `ticket`。

| 动作 | 服务当前的 `attempt` | 那次请求记住的 `ticket` | 是否应该使用结果 |
| --- | --- | --- | --- |
| 开始查询甲 | 1 | 甲记住 1 | 等待 |
| 点击取消 | 2 | 甲仍记着 1 | 甲已失效 |
| 开始查询乙 | 3 | 乙记住 3 | 等待 |
| 甲的旧回复到达 | 3 | 1 与 3 不相等 | 直接返回 |
| 乙的回复到达 | 3 | 3 与 3 相等 | 继续检查房间状态 |

这里还能联系[第 10 题的闭包](#q10)。每次请求创建的回调都保留了自己那次的编号，执行时再读服务当前的编号进行比较。

> **面试回答**　每次开始连接和取消时我都会更新尝试编号。异步结果回来时先比较编号，旧结果就不再改变当前房间状态。如果失效的是建房请求，而且返回了已创建的房间 ID，代码会尝试把那个房间关掉。

**追问 · 点取消就代表云端不会创建房间了吗？** 本地决定忽略结果时，服务端可能已经完成创建。所以既要防止旧结果污染新请求，又要考虑已创建资源的清理。关房也可能失败，需要查看回调结果。

**对照阅读**　[生成编号和捕获回调](../Assets/ShooterGame/Scripts/Network/Relay/UosRoomService.cs#L40) · [迟到建房结果](../Assets/ShooterGame/Scripts/Network/Relay/UosRoomService.cs#L75) · [离开与关房](../Assets/ShooterGame/Scripts/Network/Relay/UosRoomService.cs#L173)

<a id="q50"></a>

### 50　什么时候用 `NetworkVariable`、RPC 或普通 C# 事件？

以一只兔子挨枪为例。你希望所有人知道「它现在剩 40 血」，还希望看到「刚才中了一枪」，本机屏幕还要「飘出伤害数字」。三个需求的持续时间不同。

- **网络变量 `NetworkVariable`** 保存需要跨机器同步的当前值。例如角色血量从 60 变成 40，之后再同步这个对象的客户端需要拿到 40。
- **远程过程调用 RPC** 让另一端处理一次请求或通知。`ServerRpc` 在服务器处理，例如 B 请求开枪。`ClientRpc` 由服务器通知客户端，例如播放这次命中的特效。
- **普通 C# 事件**只在这一台电脑的进程里传递通知。B 收到受击表现消息后，B 自己调用 `RaiseDamageDealt`，B 的界面再画数字。A 调一次普通事件不会把消息自动送去 B。

| 需求 | 项目做法 | 选型理由 |
| --- | --- | --- |
| 玩家、敌人当前血量 | [NetworkVariable](../Assets/ShooterGame/Scripts/Player/ThirdPerson/MyPlayerHealth.cs#L35)，服务器写、所有人读 | 获得对象同步的客户端需要当前值 |
| 睡衣和瞄准角 | [NetworkVariable](../Assets/ShooterGame/Scripts/Player/PlayerNetworkSetup.cs#L21)，拥有者写、所有人读 | 保存该角色当前的外观和姿态 |
| 请求开枪 | [ServerRpc](../Assets/ShooterGame/Scripts/Player/PlayerNetworkSetup.cs#L246) | 从玩家对象发送一次请求，交给服务器处理 |
| 本波开始 | [ClientRpc](../Assets/ShooterGame/Scripts/Managers/MyWaveManager.cs#L131) | 服务器告诉当前接收端发生了一件事 |
| 本机波次横幅和音效 | [C# event](../Assets/ShooterGame/Scripts/Core/GameEvents.cs#L12) | 同进程内多个组件响应同一个通知 |

> **面试回答**　我先看数据需不需要保留当前值。生命值、颜色这种持续状态用网络变量。开一枪、播一次受击反馈用 RPC。收到网络消息后，再用本机事件让界面和声音各自响应。

**追问 · A 有波次横幅，B 没有，查哪里？** 沿着 `BeginNextWave → WaveStartedClientRpc → RaiseWaveStarted → WaveBannerUI.OnWaveStarted` 逐个检查。先看 A 有没有发送，再看 B 有没有收到，最后查 B 有没有订阅和显示。若要让后来加入的人知道当前第几波，应额外保存当前波数，早先发出的 RPC 不会自动重播。

**再追问 · `Instantiate` 和 `Spawn` 的差别？** 前者先在本机创建一个对象。服务器接着调用 `NetworkObject.Spawn()`，NGO 才会把它作为网络对象生成并让其他端建立对应副本。`NetworkBehaviour` 是可以在这些对象上使用网络变量和 RPC 的脚本基类。本项目已注册玩家和三种敌人的网络预制体。

**对照阅读**　[EnemyManager 上的网络对象和波次组件](../Assets/Scenes/MainScene.unity#L718) · [服务器生成](../Assets/ShooterGame/Scripts/Managers/MyWaveManager.cs#L117) · [预制体注册](../Assets/DefaultNetworkPrefabs.asset#L16)

<a id="q51"></a>

### 51　移动同步是自己写的吗？为什么不用服务器控制所有移动？

假设 B 按住 W。B 希望自己的角色马上动起来，A 则希望看见 B 连贯地往前跑。项目用了两种机制分别处理。

1. B 的输入脚本驱动 PB 的刚体和动画。`OwnerNetworkTransform`、`OwnerNetworkAnimator` 都重写了 `OnIsServerAuthoritative()`，返回 `false`，让角色拥有者提交相应变化。
2. NGO 负责同步这些变化。A 收到 B 的多个位置后，可以通过网络插值，在收到的位置之间展示中间状态。比如从 2 到 3 之间可以显示 2.4、2.7 等过渡位置。这些数字只用于说明插值概念。
3. 预制体上的网络插值是打开的，玩家刚体自身的物理插值是关闭的。两者分别处理网络更新和本地物理更新，检查时要分开找。

**为什么还要传一个俯仰角？** 两个人都朝北走，一个向上瞄准，另一个向下瞄准，身体的水平朝向看起来完全相同。项目额外取瞄准的上下角度，限制到 ±80°，乘 2 取整存成 `short`。例如 15.5° 变成 31，远端乘 0.5 还原。正常连续瞄准时两次更新间隔约 0.05 秒，量化结果相同就跳过写入，所以不能据此宣称实际每秒发送 20 个包。

> **面试回答**　位置和动画使用 NGO 的已有组件，我在项目中选择由拥有者提交，减少本机输入等待。远端使用网络插值，第一人称抬枪还单独传了俯仰角。代价是服务器更依赖玩家端提交的位置。

**追问 · 这能叫预测和回滚吗？** 这里是拥有者提交变换。完整的服务器权威预测通常还需要给输入编号、在服务器模拟、收到确认后修正状态并重放未确认输入。当前工程没有实现这整套流程。

**对照阅读**　[变换](../Assets/ShooterGame/Scripts/Player/OwnerNetworkTransform.cs#L8) · [动画](../Assets/ShooterGame/Scripts/Player/OwnerNetworkAnimator.cs#L6) · [网络插值](../Assets/ShooterGame/Prefabs/Player.prefab#L769) · [俯仰编码和显示](../Assets/ShooterGame/Scripts/Player/PlayerNetworkSetup.cs#L194)

<a id="q52"></a>

### 52　B 用第一人称打中兔子，A 和 B 各执行什么？谁播枪声，谁扣血？

假设 A 是房主，B 是普通客户端。PB 是 B 控制的角色。兔子还剩 60 点血，B 发出一枪，服务器判定普通命中。先问三个问题，**谁按了鼠标，谁有权改血量，谁需要看到特效？**

答案分别是 B、A 的服务器逻辑、两台电脑上的玩家。下面按一次正常命中的逻辑顺序走。

| 顺序 | 执行位置 | 做了什么 |
| --- | --- | --- |
| 1 | B 上的 PB | `Fire` 检查输入与拥有权，算屏幕中心射线，立即播放本地枪口、曳光和后坐力。联机分支不直接扣敌人血量。[本地开火](../Assets/ShooterGame/Scripts/Player/FirstPerson/FirstPersonShooting.cs#L234) |
| 2 | B 发给 A | 调用 PB 的 `FirstPersonShotServerRpc(ray.direction)`，传射击方向。A 在自己机器上的 PB 副本处理。[服务器入口](../Assets/ShooterGame/Scripts/Player/PlayerNetworkSetup.cs#L246) |
| 3 | A 上的 PB | `TryFireOnServer` 检查玩家存活、方向长度和射速，从 PB 的位置加场景眼高重做射线，命中才计算暴击和伤害。[服务器判定](../Assets/ShooterGame/Scripts/Player/FirstPerson/FirstPersonShooting.cs#L206) |
| 4 | A 上的兔子 | `TakeDamage` 将网络血量从 60 改为 40。A 本地播放受击反馈，用 ClientRpc 通知其他端。[敌人扣血](../Assets/ShooterGame/Scripts/Enemy/MyEnemyHealth.cs#L84) |
| 5 | 各端上的 PB | 射击结果 RPC 到达后，B 是拥有者，只在确认命中时更新准星反馈。A 看的是远端射手，暂存终点，等 `LateUpdate` 再从枪口播放远端效果。[射手与旁观者](../Assets/ShooterGame/Scripts/Player/PlayerNetworkSetup.cs#L253) |

**有两个细节容易搞混。**

- **A 怎么知道从谁的眼睛发射？** B 从 PB 这个网络对象发出请求，A 在自己机器上的 PB 副本执行方法。方法里的 `transform.position` 取 PB 的位置。假设 PB 在 `(3,0,5)`，场景眼高为 0.66，服务器射线起点就是 `(3,0.66,5)`。即使 A 此时正用俯视相机看地图，射线也从 PB 的眼位发出。
- **为什么不用 `IsServer` 过滤所有特效？** B 已在本机播过枪火，所以处理射击结果时用 `IsOwner` 判断谁是射手。敌人受击效果则已经在服务器本地播过，所以处理敌人反馈时用 `IsServer` 过滤。A 看 B 开枪仍需要看到 B 的枪火，不能把 A 的所有表现一起跳过。[受击反馈如何跳过重复播放](../Assets/ShooterGame/Scripts/Enemy/MyEnemyHealth.cs#L229)

> **面试回答**　B 按下开火后先做本地枪口表现，只把方向发给服务器。A 在 B 的角色副本上重建射线，确定命中、暴击和扣血。之后 B 收到确认更新准星，其他端播放远端射击效果。血量更新和视觉反馈通过各自的途径传递。

**追问 · B 看到曳光，就一定有伤害吗？** 不一定。服务器可能拒绝过快的射击，也可能接受了这一枪却只打中墙。前一种情况下 `TryFireOnServer` 返回假。后一种返回真，但 `hitEnemy` 仍是假。表中是逻辑依赖，消息和血量在各端的实际到达帧要分别记录。

<a id="q53"></a>

### 53　既然服务器重做射线，能说两种视角都实现了完整的服务器权威射击吗？

「服务器权威」在这里指某个游戏结果最终由服务器决定。面试官如果继续问「服务器是拿什么数据做决定的」，就得把两个视角分开。

| 检查项 | [第一人称 TryFireOnServer](../Assets/ShooterGame/Scripts/Player/FirstPerson/FirstPersonShooting.cs#L206) | [俯视 ApplyServerDamage](../Assets/ShooterGame/Scripts/Player/ThirdPerson/MyPlayerShooting.cs#L163) |
| --- | --- | --- |
| 客户端提交 | 射线方向 | 曳光起点、终点 |
| 服务器起点 | 服务器上该角色位置加眼高 | 沿用传入起点 |
| 重做射线 | 方向平方长度须在 0.99 与 1.01 之间，归一化后按射程检测 | 用 `(end - start).normalized` 取方向，重查 100 单位，终点没有限制实际查询距离 |
| 其他校验 | 检查存活和服务器射击间隔，允许四分之一间隔的提前量 | 此方法内没有同等的存活、起点和射速检查 |
| 远端表现 | 广播服务器求出的终点 | 广播客户端提供的起止点 |

**拿第一人称的射速检查算一次。** 假设上一枪在服务器上 `Time.time` 的读数为 10.00 秒时通过，下一次计划开火时刻是 10.15 秒。代码留了 `0.15 × 0.25 = 0.0375` 秒容差，应对消息到达时间的小幅波动。

- 10.10 秒就收到下一枪，`10.10 + 0.0375 < 10.15`，仍然太早，返回假。
- 如果这次请求在 10.13 秒才到，`10.13 + 0.0375 ≥ 10.15`，可以通过这项检查。假设其他检查也通过，下一次计划时刻按 `max(10.13, 10.15) + 0.15 = 10.30` 计算，避免每次提前一点越射越快。

俯视路径会在服务器调用 `ApplyServerDamage`，但起点和方向仍依赖收到的起止点。举例说，提交的两个点距离 8 个单位，归一化之后只留下方向，实际查询长度仍是代码里的 100。

> **面试回答**　可以明确说两种视角最终都由服务器结算敌人伤害。第一人称还会检查射手是否存活、方向长度和开火间隔，并重建射线起点。俯视目前仍信任传入起点，两条路径的校验还没有统一。

**追问 · 如果继续优化呢？** 先让两种视角共用服务器的射手状态和冷却检查，再分别计算合理起点。把服务器实际命中点用于远端表现。移动位置仍由拥有者提交，移动的合理性还要独立处理。

**对照阅读**　[俯视 RPC](../Assets/ShooterGame/Scripts/Player/PlayerNetworkSetup.cs#L275)

<a id="q54"></a>

### 54　A 和 B 都打中了最后一枪，到底谁加分？为什么不会各得 10 分？

假设这次兔子只剩 20 点血，A、B 几乎同时按下鼠标，各自这发普通攻击都是 20 点伤害。即使两人都在自己屏幕上看到枪口闪光，服务器执行伤害方法时仍有先后。

| 在 A 的服务器逻辑中 | 兔子血量 | `IsDead` | A、B 本次得分 |
| --- | --- | --- | --- |
| 收到两发之前 | 20 | 假 | 0、0 |
| 先处理 B 的有效命中 | 20 → 0 | 设为真，调用 `Death` | 0、10 |
| 接着处理 A | 仍为 0 | 已经死亡 | 仍是 0、10 |

第一发让敌人死亡时已经禁用了胶囊碰撞体，下一枪可能查不到它。即使另一次处理又进入 `TakeDamage`，第一道 `if (IsDead) return;` 也会让方法直接结束。交换服务器处理顺序，得分者也可能交换。

**B 的 10 分怎么显示？** 服务器拿到的是 PB 上的 `MyPlayerScores`，执行 `AddScore(10)` 写它的 `networkScore.Value`。B 的 PB 在网络生成时已经登记了 `OnScoreChanged`，收到新值后刷新 B 的界面并播放数字缩放动画。A 不应把这个变化写进 A 自己的个人分数栏。

> **面试回答**　服务器根据第一次让血量从正数降到零的有效伤害判断击杀者。敌人先标记死亡，再把分加到射手的计分组件。后续处理会被死亡状态挡住，所以这只兔子只奖励一次。

**追问 · 个人分数设置为 Owner 读，房主为什么还能看？** 读和写是两项权限。`networkScore` 由服务器写。当前 NGO 1.12.2 的 `NetworkVariableBase.CanClientRead` 对 Owner 读权限也允许服务器读取。其他普通客户端不能靠这个变量直接查看 B 的个人分数，团队成绩由[结算快照](#q56)提供。

**对照阅读**　[死亡保护](../Assets/ShooterGame/Scripts/Enemy/MyEnemyHealth.cs#L84) · [计分分支](../Assets/ShooterGame/Scripts/Enemy/MyEnemyHealth.cs#L159) · [计分权限和监听](../Assets/ShooterGame/Scripts/Player/ThirdPerson/MyPlayerScores.cs#L18)

<a id="q55"></a>

### 55　为什么别人掉血，我能看到他的血条，但自己的屏幕不会闪红？

假设 B 受到一只低难度兔子的攻击，生命值从 100 降到 92。A 需要看见「B 只剩 92」，但 A 自己没有受伤，屏幕不该变红。这里分开处理**共享血量**和**本机受击表现**。

1. A 的服务器逻辑调用 PB 的 `TakeDamage(8)`，检查权限、死亡状态和无敌时间，通过后写入 `networkHealth.Value = 92`。
2. 各端 PB 的血量组件通过 `OnValueChanged` 获得旧值和新值，`ApplyHealthChange` 把本地保存的当前血量更新为 92。
3. B 上的 PB 是 B 拥有的角色，具备受击红屏条件。A 上的 PB 属于 B，A 不会为这个角色把自己的界面染红。
4. `MatchHud` 读取每个已经出生的玩家的当前生命值，刷新队伍各行。它大约每 0.15 秒更新一次，所以血条刷新和收到网络消息可能在不同帧。

> **面试回答**　血量是服务器写、所有人可读的网络状态。个人屏幕效果额外检查自己是否拥有这个角色。队伍列表则逐个读取所有玩家的当前血量，这样既能看见队友受伤，自己的红屏也不会误触发。

**追问 · 有变化回调，为什么还要读一次初始值？** 假设订阅时血量已经是 92，随后一直没人攻击 B。只等变化事件，界面可能一直等不到下一次回调。所以 `OnNetworkSpawn` 里先取当前值，之后再听变化。若 UI 绑定得更晚，`BindUI` 也得立即显示当时的值。[绑定血条时先填当前值](../Assets/ShooterGame/Scripts/Player/ThirdPerson/MyPlayerHealth.cs#L68)

**对照阅读**　[血量同步与反馈](../Assets/ShooterGame/Scripts/Player/ThirdPerson/MyPlayerHealth.cs#L148) · [团队行刷新](../Assets/ShooterGame/Scripts/UI/MatchHud.cs#L45) · [绑定时补刷新](../Assets/ShooterGame/Scripts/Player/ThirdPerson/MyPlayerScores.cs#L46)

<a id="q56"></a>

### 56　既然战斗中只能看自己的分，结算时又怎样显示全队成绩？

战斗中要及时更新的是个人分数。到了结算，所有人需要看到同一份最终成绩单。服务器有权读取每名玩家的计分组件，因此可以在判定结束的这一刻把分数集中起来。

**假设结算时有两位玩家。**

| 玩家编号 | 昵称 | 睡衣颜色 | 当前服务器记录的分数 |
| --- | --- | --- | --- |
| 1 | 小熊 | 蓝 | 25 |
| 2 | 小兔 | 红 | 10 |

1. `Finish` 遍历仍在线的玩家，从各自的玩家对象读取编号、昵称、颜色和 `ServerScore`。
2. 每人生成一条 `MatchScore`，放进数组，按编号排序。即使当前列表先读到 2 号玩家，结果仍然按 1、2 排列。
3. `ResultClientRpc` 把胜负和这份数组发给各端。各端收到后先记下结果，再等待约 1 秒显示「查看结算」按钮。
4. A 马上点开，B 晚 5 秒点开，读取的仍然是各自收到的那份成绩记录，不用等大家一起按按钮。

> **面试回答**　个人分数的同步权限只服务战斗中的需要。结算时由服务器读取全队的最终数值，整理成有序数组一次下发。发的是当时的数据副本，所以查看界面和判定胜负可以分开进行。

**追问 · 为什么昵称不用 `string`？** 这份结构使用 `INetworkSerializeByMemcpy`，意思是允许直接复制表示这条数据的内存字节。普通字符串字段保存的是指向托管对象的引用，另一台电脑拿到这些引用字节也找不到原来的文字。`FixedString64Bytes` 把文字内容放在固定容量的结构里。容量按字节计算，不代表能放 64 个汉字。

**再追问 · 退出过的玩家也有成绩吗？** 现在遍历的是结算时的在线名单。如果要保留中途离开者，需要服务器另存本局参赛记录，并约定重连后怎样合并身份。

**对照阅读**　[构造与下发](../Assets/ShooterGame/Scripts/Managers/GameOverWatcher.cs#L133) · [展示团队成绩](../Assets/ShooterGame/Scripts/UI/Panels/GameOver/GameOverView.cs#L37) · [字段定义](../Assets/ShooterGame/Scripts/UI/MatchHud.cs#L8)

<a id="q57"></a>

### 57　房主 A 退出，B 收到的 `wasHost` 为什么是 `false`？能否据此判断原因？

这里最容易把「谁引发了断线」和「谁正在执行这段代码」混在一起。假设 A 关掉游戏，**现在只看 B 这台电脑的控制台和代码**。

1. B 成功加入房间时，`LobbyManager.HandleClientConnected` 在 B 本机登记了 `GameRoot.OnClientStopped`。
2. A 退出后，B 的网络层发现连接中断。等 B 自己的客户端停止，B 的网络管理器调用上面登记的方法。网络检测可能要等一段时间，两台电脑不必在同一帧处理。
3. 在项目安装的 NGO 1.12.2 中，`NetworkManager.cs` 第 1245 行调用 `OnClientStopped?.Invoke(ConnectionManager.LocalClient.IsServer)`。这个 `LocalClient` 是执行回调的 B。B 之前没有承担服务器，所以传入的 `wasHost` 是 `false`。
4. 这时还要继续看 `HasResult`、`IsLeaving` 和网络管理器状态。只有需要处理意外断线时，才会设置提示并启动返回菜单流程。

| 情况 | 关键分支 | 预期行为 |
| --- | --- | --- |
| B 自己点击离房 | 本机退出流程已设置 `IsLeaving` | 正常离开，不重复弹掉线提示 |
| 已连接的 B 在结算前失去 A | B 未主动离开，网络组件有效，找到能运行协程的对象 | 写入提示标志并回菜单，首页消费并显示约 5 秒 |
| B 已收到结果，A 先退出 | `HasResult` 为真 | 跳过这次自动回菜单，保留查看结果的机会 |

**把条件翻译成中文。** 下面截取自 `GameRoot.OnClientStopped`，只分了几行，方便逐项看。

```csharp
if (GameOverWatcher.HasResult || wasHost || IsLeaving ||
    network == null || !network.isActiveAndEnabled) return;
```

`||` 表示满足任意一项就进入分支，`return` 表示这次方法到此为止。B 自己点离房时，虽然 `wasHost` 仍为假，但 `IsLeaving` 为真，因此不会再弹一次意外断线提示。B 被动断线且这些条件全部为假时，才继续寻找可运行退出协程的对象。

> **面试回答**　wasHost 描述收到回调的这台电脑之前是否同时担任服务器。B 主动离开和失去 A 时都可能传入 false。我还会检查 B 自己有没有发起退出、是否已经收到结算，才决定要不要回菜单并提示掉线。

**追问 · 能区分房主主动关闭和网络超时吗？** 单看这个参数做不到。还要结合断开原因、传输层回调和房主日志。首页显示的通用断线提示也无法证明具体原因。

**对照阅读**　[普通客户端订阅](../Assets/ShooterGame/Scripts/Managers/LobbyManager.cs#L135) · [停止回调](../Assets/ShooterGame/Scripts/UI/UIFrameWork/GameRoot.cs#L113) · [显示一次断线提示](../Assets/ShooterGame/Scripts/UI/StartUIManager.cs#L21)

<a id="q58"></a>

### 58　`NetworkManager.Shutdown()` 之后为什么还要等？离房和回主菜单有什么区别？

先区分三样东西。**会话**是 A、B 现在建立的这次连接。**NetworkManager** 是负责管理连接的 Unity 对象。**大厅**是显示创建、加入等按钮的场景。一次会话结束，大厅和管理器都可能继续留着，供下一次建房使用。

**跟着 B 主动离房走一遍**

1. `LeaveRoom` 传入 `stayInLobby = true`。`ExitSession` 选择一个能运行协程的组件，存进 `exitRunner`。只要它还在，`IsLeaving` 就是真，第二次点击会直接返回。
2. 如果有中继服务，先调用 `BeginLeave`，让旧请求失效。网络仍在运行且还没开始关闭时，才调用 `Shutdown()`。
3. 假设本帧 `ShutdownInProgress = true`，协程执行 `yield return null`。下一帧继续检查。仍为真就再等，变为假才离开等待循环。这里用真实经过时间做 7 秒超时限制，不依赖游戏时间倍率。
4. 如果自己拥有中继房间，就尝试关房。最后根据目标页面和当前网络状态决定是否复用管理器。

- 留在大厅且网络已停干净时，清空审批回调并保留管理器，便于下一次连接。
- 返回主菜单或无法复用时，请求销毁网络管理器并等实际移除，然后清面板、恢复时间倍率、异步加载目标场景。`finally` 负责清理退出标志。

**为什么这里有 `finally`？** 复用管理器的分支会提前 `yield break`。正常离开 `try` 块时仍会走 `finally`，所以 `exitRunner` 会被清空。否则下一次再点击离开，代码可能还认为上次退出没结束。

> **面试回答**　Shutdown 发起会话关闭，结束需要一定时间。我用协程在后续帧检查进度。正常留在大厅时可以复用已经停止的管理器，返回主菜单时再销毁它并恢复界面、时间倍率，避免下一局带着上一局的状态。

**追问 · 点退出后 7 秒一定能回菜单吗？** 7 秒只约束等待 NGO 关闭的循环。关中继房、等待对象销毁、加载场景都有自己的耗时。第二次进房和随后切换单机也需要单独测。

**对照阅读**　[退出协程](../Assets/ShooterGame/Scripts/UI/UIFrameWork/GameRoot.cs#L145) · [关闭已创建房间](../Assets/ShooterGame/Scripts/Network/Relay/UosRoomService.cs#L181)

## 八、性能、排错、现场手写与验收

[59 定位卡顿](#q59)　·　[60 敌人性能](#q60)　·　[61 排错案例](#q61)　·　[62 手写扣血](#q62)　·　[63 验证联机](#q63)　·　[64 改进计划](#q64)

[返回总目录](#contents)

<a id="q59"></a>

### 59　第四波开始掉帧，你怎么证明瓶颈在哪里？

先把「卡」变成可以比较的数字。目标 60 FPS 表示 1 秒显示 60 帧，平均每帧约 `1000 ÷ 60 = 16.7` 毫秒。如果某一帧突然花 45 毫秒，玩家可能感到画面顿了一下，即使大多数帧都很快。这里用的数字只是讲解例子。

**如果让我实际定位，我会这样做。**

1. 固定电脑、分辨率、难度、视角和玩家数量。用 Development Build（开发构建）连接 Unity Profiler（性能分析器），分别录一段平稳期和第四波交战期。房主和普通客户端要分开观察。
2. 在 CPU Usage 模块找到耗时明显增加的帧。用 Timeline（时间线）看这一帧的时间花在哪个线程和哪段工作上，再用 Hierarchy（调用层级）看哪些方法耗时上升、调用了多少次。[Unity CPU Profiler](https://docs.unity3d.com/2022.3/Documentation/Manual/ProfilerCPU.html)
3. 区分 CPU 脚本、物理或寻路、GPU 绘制以及等待。假设开火时尖峰明显，先对照有无命中特效。如果打开 Tab 才开始卡，就优先看文字刷新。
4. 看 `GC.Alloc`（本次采样产生的托管内存分配）和垃圾回收耗时。分配多是一条线索，需要对照出现卡顿的帧才能判断是否相关。[Memory Profiler 模块](https://docs.unity3d.com/2022.3/Documentation/Manual/ProfilerMemory.html)

| 假设 | 代码证据 | 单独改一个变量做对照 |
| --- | --- | --- |
| 敌人越多，目标扫描和寻路越贵 | [每只定期找玩家、持续更新目的地](../Assets/ShooterGame/Scripts/Enemy/MyEnemyMovement.cs#L51) | 记录搜索调用数，对比复用玩家列表、降低更新频率前后 |
| UI 打开后出现持续分配 | [每帧格式化属性](../Assets/ShooterGame/Scripts/UI/Panels/Stats/StatsView.cs#L30)、[单机刷新分数字符串](../Assets/ShooterGame/Scripts/Player/ThirdPerson/MyPlayerScores.cs#L68) | 固定数值，分别开关面板，并对照只在值变化时更新 |
| 连射导致瞬时分配、渲染负担增加 | [命中特效创建与销毁](../Assets/ShooterGame/Scripts/Player/FirstPerson/FirstPersonShooting.cs#L295)、[材质闪白](../Assets/ShooterGame/Scripts/Enemy/MyEnemyHealth.cs#L167) | 区分粒子数量、材质实例数和脚本分配，分别做对照 |

> **面试回答**　我会先稳定复现，再用 Profiler 找出慢帧，对照没有卡顿的帧看变化最大的部分。之后一次只改一件事，复测相同场景。比如怀疑每只敌人都在查找玩家，就先量搜索次数和耗时，再验证缓存名单有没有帮助。

**追问 · 具体怎样量化？** 同一测试条件下，记录采样时长、帧时间中位数、P95、每帧分配量。把 100 帧按耗时从小到大排列，用简单排序法可以看第 95 帧的耗时，了解偏慢的那一批帧。没有这些实测数据时，简历可以写做过什么改动，暂时别写提升了多少百分比。

<a id="q60"></a>

### 60　如果同时有 100 只敌人，你先优化哪一段？直接给所有敌人套对象池吗？

这是压力测试假设。当前高难度全局计划生成 48 只，实际同一时刻在场的数量还取决于击杀速度。先用 100 只理解工作量为什么会上升。

- 每只怪大约每 0.5 秒找一次玩家，相当于每秒 2 次。100 只一起运行，就是每秒大约 200 次 `FindGameObjectsWithTag`。
- 若每次找到 4 个候选玩家，单看距离判断每秒就有约 `200 × 4 = 800` 次，还没计算查场景、取得组件和导航的成本。
- 假设 60 帧且每只都有目标，也没有击退，每只每帧调用一次 `SetDestination`，每秒最多约 6000 次调用。这是脚本调用量估算，不能从中推出引擎一定重算了 6000 次完整路径。

**怎么选改法？** 如果主要成本来自查人，服务器可维护存活玩家列表，加入、死亡和离场时更新，比较平方距离并把各只怪的查找时刻错开。如果主要成本来自设置目的地，就尝试等玩家移动超过一定距离再更新，观察追踪是否仍然自然。

> **面试回答**　对象池主要解决频繁创建、销毁和重复初始化的问题。敌人即使已经在池里，取出后每帧查目标或寻路的成本仍然存在。我会根据 Profiler 先判断慢在生成还是持续更新，再决定先改哪里。

**追问 · 网络敌人回池需要重置什么？** 要配合 NGO 的生成和移除流程，重新初始化血量、死亡和下沉标志、导航、碰撞体、动画和事件订阅。若改用在场计数代替全场扫描，也要在敌人实际移除时减数，否则会改变[第 34 题](#q34)里等待尸体消失的通关规则。

**对照阅读**　[现有查询](../Assets/ShooterGame/Scripts/Enemy/MyEnemyMovement.cs#L84) · [原来的统计口径](../Assets/ShooterGame/Scripts/Managers/GameOverWatcher.cs#L128)

<a id="q61"></a>

### 61　讲一次项目里真实出现过的问题，你怎么定位和验证？

可以拿「兔子血量已经为零，队友却看不到死亡粒子」这个问题练习。先说真实观察，再解释判断依据，最后说明怎么检查修改有没有生效。

**第一步，从现象缩小范围。** [早期受击测试记录](NGO多人联机开发进度.md#L72)写到，测试人员直接调用 `TakeDamage`，两端兔子的生命值都从 60 降到了 0。但客户端没有死亡粒子，胶囊碰撞体仍启用。两端读到的血量已经一致，所以优先检查客户端有没有运行死亡表现相关的方法。

**第二步，分清数值和行为。** 服务器执行 `networkHealth.Value = 0` 后，客户端可以接收到数字 0。但粒子系统要实际收到 `Play()`，碰撞体要实际执行 `enabled = false`，才会发生相应变化。复制一个数值不会自动让另一台电脑执行服务器刚运行过的所有代码。

**第三步，对照当前实现。** 现在服务器处理伤害及计分，同时发送受击和死亡反馈 RPC。普通客户端在 `PlayDeathEffectsClientRpc` 里关闭胶囊碰撞体、调整刚体、播放声音和粒子。A 已经本地处理过，进入这个 RPC 时用 `IsServer` 提前返回。

> **面试回答**　早期记录里，两端血量一致，但普通客户端缺死亡效果和碰撞处理。这个现象说明需要单独追客户端的表现逻辑。现有实现由服务器判定死亡，再明确通知其他端处理反馈，同时避免房主重复播放。

**追问 · 如何证明真的修好了？** 让 B 用真实键鼠射击。先打一次非致命伤害，检查跳字和闪白。再完成击杀，对照 A、B 同一只敌人的网络 ID、生命值、粒子播放次数、碰撞体状态、得分和移除时刻。交换射手和视角再测。早期直接调用伤害方法跳过了真实输入和射线，不能代替这次复测。

**对照阅读**　[两个反馈 RPC](../Assets/ShooterGame/Scripts/Enemy/MyEnemyHealth.cs#L208)

<a id="q62"></a>

### 62　现场手写一道 C# 题，如何让一次致死伤害只触发一次奖励？

**题目**　写一个纯 C# 函数。无效伤害或已死亡时保持原值，正常伤害更新血量，最低为 0。仅当本次调用使生命值从正数降到 0 时返回真。假设由服务器串行调用。先自己写，再看参考。

**动笔前先想最容易写错的一行。** 假设兔子本来已经是 0 血，下一发又来了。只在扣完血后检查 `hp == 0`，就可能把这次无效攻击也当成击杀。所以第一步要先判断「调用前是否还活着」。

```csharp
public static bool ApplyDamage(ref int hp, int damage)
{
    if (hp <= 0 || damage <= 0) return false;
    hp = System.Math.Max(0, hp - damage);
    return hp == 0;
}
```

| 代码 | 中文解释 | 代入 `hp = 20`、`damage = 40` |
| --- | --- | --- |
| `ref int hp` | 方法可以改到调用方那份血量 | 调用前外面存着 20 |
| `hp <= 0` 或 `damage <= 0` | 已死亡或无效伤害直接返回假 | 两项都为假，继续 |
| `Max(0, hp - damage)` | 取 0 和扣血结果中较大的值 | 20 − 40 = −20，实际写回 0 |
| `return hp == 0` | 这次调用前还活着，现在刚刚死亡才返回真 | 返回真，调用者可奖励一次 |

**再拿刚才同一只兔子调用一次。** 这时外部 `hp` 已经是 0，方法会在第一行直接返回假，后面的写入和奖励判断都不会再执行。

| 初始血量 | 输入伤害 | 调用后血量 | 是否触发奖励 |
| --- | --- | --- | --- |
| 60 | 20 | 40 | 否 |
| 20 | 20 | 0 | 是 |
| 20 | 40 | 0 | 是 |
| 0 | 20 | 0 | 否 |
| 60 | −5 | 60 | 否 |

> **面试回答**　我把扣血和发奖的职责分开。函数更新血量，并用返回值告诉调用方这次伤害有没有造成死亡。前面先挡住已死亡和无效伤害，再把血量最低限制到零。服务器按顺序处理请求时，同一次死亡只会返回一次真。

**追问 · 可以把 `networkHealth.Value` 直接传给 `ref` 吗？** 这里的 `Value` 是普通属性，不能当作可写的引用参数。可以先读到局部变量，把局部变量传给函数，再由服务器写回结果。实际项目还要额外处理权限、死亡标志、特效和击杀者。[对比现有实现](../Assets/ShooterGame/Scripts/Enemy/MyEnemyHealth.cs#L84)

<a id="q63"></a>

### 63　如果只有一次演示机会，怎样证明多人系统真的正确？

面试演示时，选一条你能清楚解释的路径。例如 A 建房、B 加入，由 B 用第一人称击杀一只兔子，A 保持俯视观察。用普通客户端开枪更容易看清哪些反馈是本机先播放的，哪些结果经过服务器计算。

**准备好三组观察点。**

1. 开枪前，确认两端在看同一只敌人，记录它的 `NetworkObjectId`、初始血量和两名玩家分数。
2. 普通命中后，若起始为 60，预期两边都变 40，分数不变。若这枪暴击，预期变 20。不要把实际出现暴击误判成伤害算错。
3. B 击杀后，A 和 B 都应看到敌人被移除。B 的个人分数增加 10，A 的个人分数不变。等到结算，两端成绩表里应该是同一组最终数据。

**完整验收还要换条件。** 下面是计划和预期，实际完成后才能写成测试结果。

| 操作 | 预期看到什么 | 能排除哪种误判 |
| --- | --- | --- |
| B 慢加载，A 先到 100% | 全员就绪前不能操作或刷怪，之后只控制各自角色 | 本机加载完成就算全员完成 |
| A、B 轮流用两种视角击杀同一类敌人 | 两端血量一致，单次死亡只给最后一击的射手加分 | 只测了房主的本地路径 |
| A 先死，B 存活，随后 B 也死亡 | 第一人死亡后还在游戏，最后一人死亡才判负 | 把房主死亡当作全队死亡 |
| 自然打完四波，错开点击查看结算 | 清场满足条件后仅发一份结果，两端编号和成绩一致 | 只检查了弹窗 |
| 中途离房、房主掉线、结算后房主退出分别测试 | 主动离开、断线提示和保留成绩各走预期分支 | 把所有断开都当作故障 |
| 返回菜单重开，再切单机 | 分数归零，玩家数量、鼠标、时间倍率和面板状态正常 | 首局正常就代表会话已清干净 |

> **面试回答**　我会用同一个网络对象的编号把两端观察对应起来，记录受伤和死亡前后的血量与分数。除了正常打完，还会交换房主和客户端，测慢加载、掉线、第二局。只演示了哪一段，就明确说验证到了哪一段。

**追问 · F8、F9 一按就能看到结算，为什么还要打四波？** 这两个按键在编辑器或开发构建中直接调用 `Finish`，适合检查结果下发和界面。它们跳过了「所有人是否死亡」「最后一波是否结束」「清场时间是否足够」这些判断，覆盖不到自然胜负流程。

**对照阅读**　[条件编译入口](../Assets/ShooterGame/Scripts/Managers/GameOverWatcher.cs#L79) · [详细待测清单](NGO多人联机开发进度.md#L78)

<a id="q64"></a>

### 64　如果再给你一周，你最想改什么？用什么标准验收？

这类题需要说清楚为什么先做这件事，以及什么结果能证明做完了。可以用[两种射击路径的差异](#q53)作答。角色拿的是同一把枪，玩家只换了观察角度，射速、伤害和游戏阶段的限制应该一致。

**如果选这项工作，可以按三步讲。以下是改进计划。**

1. **先记录改动前的行为。** 一人保持俯视，另一人用第一人称。让同一个射手分别在正常射击、贴墙射击、连续切换视角时开火，记录服务器接受时间、射击起点、命中点、扣血与计分。
2. **把共同规则集中起来。** 服务器统一检查对局是否允许射击、玩家是否存活、冷却是否结束。按两个视角分别计算瞄准方向和可信起点。服务器得到实际命中结果后，再通知远端播放。射手本地继续保留即时反馈。
3. **用同一组条件再测。** 检查切换视角不会额外获得开火机会，死亡、加载和结算期间不能造成有效伤害，贴墙时两端结果能对上，正常击杀仍只加一次分。

> **面试回答**　我会优先统一两种视角的服务器开火校验。当前两个入口做的检查不同，玩家换视角后可能遇到不一致的规则。我的做法是保留两套瞄准和表现方式，让它们共用同一套伤害与冷却判断，再用相同的输入条件对照修改前后的结果。

**追问 · 做完以后还能有什么问题？** 服务器计算起点需要角色位置，而当前位置主要由拥有者提交。统一开火逻辑不会顺带解决移动位置校验、网络延迟和历史位置回溯。面试时应把这次计划解决的范围讲清楚。

---

## 最后一轮模拟面试

[返回总目录](#contents)

只看左栏开口回答，卡住时再点右栏。每轮都给自己留一个具体的数字、一个函数名和一个能验证判断的观察点。

| 面试官连续追问 | 回看顺序 |
| --- | --- |
| 「你说会 C#。我把结构体改成类会怎样？按钮为什么都选了最后一项？为什么界面关了还收到事件？」 | [复制语义](#q05) → [闭包](#q10) → [订阅生命周期](#q09) |
| 「你说做了双视角。斜走为什么不加速？相机谁在写？贴墙开枪是否可靠？」 | [移动向量](#q22) → [相机交接](#q24) → [射线起点](#q27) |
| 「你说能多人合作。B 到了 100% 还不能动？开枪谁算伤害？两人抢同一只怪怎么办？」 | [就绪条件](#q44) → [射击调用链](#q52) → [击杀归属](#q54) |
| 「有测试记录吗？你怎么证明改好了？下个版本怎么防止重现？」 | [历史问题](#q61) → [验收方案](#q63) → [改进优先级](#q64) |

**简历表述参考**　按真实贡献挑选内容。可写「基于 Unity 与 NGO 实现双视角合作生存射击，接入局域网搜房和 UOS 房间码联机，使用服务器统一处理敌人、伤害与击杀计分」。对已测范围，可以具体说明「同机多实例验证过中继建房与加入」。跨网稳定性、并发容量和性能收益留给真实测量数据支撑。[中继实测范围](NGO多人联机开发进度.md#L7)
