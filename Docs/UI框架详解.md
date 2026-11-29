# UI 框架逐行详解（初学者版）

> 这份文档假设你：会写 MonoBehaviour、知道 `Awake`/`Update`、能看懂 `if`/`for`。
> 这份文档**不假设**你懂：泛型、`out` 参数、`virtual`/`override`、`abstract`、自动属性、`=>`、`TryGetValue`、`Instantiate` 的重载。
> 遇到这些，文中都会单独解释。

---

## 目录

1. 这套框架要解决什么问题
2. 文件清单与各自职责
3. 场景里到底放了什么
4. 用一个"打开设置面板"的完整过程串起来
5. 逐个文件、逐行讲解
   - 5.1 UIType.cs
   - 5.2 BasePanel.cs
   - 5.3 UIManager.cs
   - 5.4 PanelManager.cs
   - 5.5 GameRoot.cs
   - 5.6 SettingsPanel.cs
   - 5.7 SettingsPanelView.cs
6. 运行时状态表（连按 ESC 会发生什么）
7. 关闭面板的完整过程
8. 返回主菜单的完整过程
9. 所有数据分别存在哪
10. 语法速查表
11. Unity API 速查表
12. 常见错误与排查
13. 练习题（附答案）

---

## 1. 这套框架要解决什么问题

**问题**：游戏里会弹出很多界面（设置、暂停、确认框、结算）。如果每个界面都自己写一套"打开/关闭"，会出现：

1. 有的面板打开时忘了暂停游戏，有的忘了恢复；
2. 关掉一个面板时，不知道下面还有没有别的面板该露出来；
3. 同一个面板被重复创建，屏幕上叠了好几个；
4. 想在每个面板打开时都加一行日志，得改十几个地方。

**解法**：把所有面板交给一个统一的地方管理。

- 谁负责"打开、关闭"？→ `PanelManager`
- 谁负责"创建、复用面板物体"？→ `UIManager`
- 谁负责"什么时候该暂停"？→ `PanelManager`
- 谁负责"面板自己的逻辑"？→ 每个面板的 `BasePanel` 子类
- 谁负责"按钮被点击"？→ 面板预制体上的 `View` 脚本

**这套框架不是 Unity 自带的**，是手写的普通 C# 代码。它不继承 `MonoBehaviour`，所以不会被 Unity 自动调用，必须由 `GameRoot` 这个唯一的 `MonoBehaviour` 来驱动。

---

## 2. 文件清单与各自职责

路径：`Assets/ShooterGame/Scripts/UI/UIFrameWork/`

| 文件 | 是什么 | 职责 | 谁创建它 |
|---|---|---|---|
| `GameRoot.cs` | MonoBehaviour | 常驻宿主；听 ESC；持有 PanelManager | Unity（挂在场景物体上） |
| `Base/BasePanel.cs` | 抽象类 | 定义面板的 4 个生命周期方法 | 不创建（抽象类不能 new） |
| `Managers/PanelManager.cs` | 普通类 | 用栈管理打开顺序；调用生命周期；算暂停 | `GameRoot.Awake` 里 `new` |
| `Managers/UIManager.cs` | 普通类 | 加载预制体、缓存物体、显示/隐藏 | `PanelManager` 构造函数里 `new` |
| `UIType.cs` | 普通类 | 保存面板的名字和资源路径 | 各面板的构造函数里 `new` |
| `Panels/SettingsPanel.cs` | BasePanel 子类 | 设置面板打开/关闭时做什么 | `GameRoot.Update` 里 `new` |
| `Panels/SettingsPanelView.cs` | MonoBehaviour | 接收按钮点击，转告 GameRoot | Unity（挂在预制体根上） |

另外两个不是脚本，但同样重要：

| 资源 | 路径 | 说明 |
|---|---|---|
| 设置面板预制体 | `Assets/Resources/Panel/SettingsPanel.prefab` | 面板长什么样 |
| 场景 | `Assets/Scenes/StartScene.unity` | 里面有 `GameRoot` 物体 |

---

## 3. 场景里到底放了什么

打开 `StartScene`，Hierarchy 里应该有：

```
GameRoot                     ← 空物体，挂 GameRoot.cs
└─ GlobalCanvas              ← Canvas，挂 Canvas + CanvasScaler + GraphicRaycaster
```

三者的关系：

- `GameRoot` 物体上的 `GameRoot.cs`，有一个 `[SerializeField] Transform canvasRoot` 字段；
- 在 Inspector 里，这个字段被拖入了 `GlobalCanvas`；
- 所以 `GameRoot` 知道面板要挂到哪个 Canvas 下面。

`GlobalCanvas` 的 Inspector 设置：

| 属性 | 值 | 为什么 |
|---|---|---|
| Render Mode | Screen Space - Overlay | 不需要相机，永远画在 3D 画面上方 |
| Sorting Order | 10 | 比场景里菜单 Canvas 的 0 大，面板永远盖在上面 |
| Canvas Scaler → UI Scale Mode | Scale With Screen Size | 按分辨率等比缩放 |
| Canvas Scaler → Reference Resolution | 1920 × 1080 | 设计稿尺寸 |
| Canvas Scaler → Match | 0.5 | 宽高折中适配 |

面板预制体的根上有：

```
SettingsPanel                ← RectTransform + SettingsPanelView
├─ Blocker                   ← 半透明黑底，挡住点击
└─ Panel                     ← 设置窗口本体
   ├─ music (文本)
   ├─ sound (文本)
   ├─ setting (标题)
   └─ button
      ├─ back   ← 按钮，OnClick 绑 SettingsPanelView.Menu
      └─ done   ← 按钮，OnClick 绑 SettingsPanelView.Close
```

**预制体自己不再带 Canvas**。它挂到 `GlobalCanvas` 下面，用的是 `GlobalCanvas` 的 Canvas 和缩放。

---

## 4. 用一个"打开设置面板"的完整过程串起来

> 场景：你在 `MainScene` 里打怪，按下了 ESC。

```
① Unity 调用 GameRoot.Update()                      [GameRoot.cs]
② Update 里检测到 ESC，栈是空的
③ 执行 Panels.Push(new SettingsPanel())              [GameRoot.cs → PanelManager.cs]
④ Push 里发现栈空，跳过"暂停旧面板"
⑤ 调 UIManager.GetSingleUI(...) 要面板物体           [PanelManager.cs → UIManager.cs]
⑥ UIManager 查字典：没有 → Resources.Load → Instantiate → 存字典 → 返回
⑦ Push 把物体交给面板对象：panel.Bind(go)             [PanelManager.cs → BasePanel.cs]
⑧ Push 把面板对象压进栈
⑨ Push 调 panel.OnEnter()（具体执行的是 SettingsPanel 的重写版本）  [SettingsPanel.cs]
⑩ OnEnter 里取 View、判断场景、显示 back 按钮
⑪ Push 最后调 ApplyPause()，栈里有面板 + 在 MainScene → timeScale = 0
```

每一步的详细代码见第 5 章的对应文件。

---

## 5. 逐个文件、逐行讲解

### 5.1 `UIType.cs` —— 面板的"身份"

```csharp
public class UIType
{
    public string Name { get; private set; }
    public string Path { get; private set; }

    public UIType(string path)
    {
        Path = path;
        Name = path.Substring(path.LastIndexOf('/') + 1);
    }
}
```

**逐行解释**

| 代码 | 含义 |
|---|---|
| `public class UIType` | 定义一个类，名字叫 `UIType`。`public` 表示其他文件都能用 |
| `public string Name { get; private set; }` | **自动属性**。`string` 是字符串类型；`get` 表示可以读；`private set` 表示只有本类内部能写。编译后等价于"一个私有字段 + 一个只读属性" |
| `public string Path { get; private set; }` | 同上，存资源路径 |
| `public UIType(string path)` | **构造函数**。名字必须和类名一样，没有返回值。`new UIType("...")` 时执行 |
| `string path` | 构造函数的**参数**：调用者传进来的字符串 |
| `Path = path;` | 把参数存进属性。左边大写 `Path` 是属性，右边小写 `path` 是参数，故意区分 |
| `path.Substring(...)` | 字符串方法：从指定下标开始截取到结尾 |
| `path.LastIndexOf('/')` | 字符串方法：从后往前找 `'/'` 的下标，找不到返回 `-1` |
| `+ 1` | 跳过那个斜杠本身 |

**举例**：传入 `"Panel/SettingsPanel"`

- `LastIndexOf('/')` → `5`（`P-a-n-e-l-/` 里斜杠在索引 5）
- `+1` → `6`
- `Substring(6)` → `"SettingsPanel"`
- 所以 `Path = "Panel/SettingsPanel"`，`Name = "SettingsPanel"`

**为什么需要两个值**

- `Path` 给 `Resources.Load` 用，必须带文件夹；
- `Name` 给 `GameObject.name` 用，不能带文件夹。

---

### 5.2 `BasePanel.cs` —— 面板的模板

```csharp
public abstract class BasePanel
{
    public UIType MYUI { get; private set; }
    public GameObject Root { get; private set; }

    protected BasePanel(UIType type)
    {
        MYUI = type;
    }

    public void Bind(GameObject root)
    {
        Root = root;
    }

    public virtual void OnEnter() { }
    public virtual void OnPause() { }
    public virtual void OnResume() { }
    public virtual void OnExit() { }
}
```

**逐行解释**

| 代码 | 含义 |
|---|---|
| `public abstract class BasePanel` | **抽象类**。`abstract` 的意思是"不能直接 `new`"，只能被子类继承。写 `new BasePanel(...)` 会编译报错 |
| `public UIType MYUI { get; private set; }` | 面板的身份（名字 + 路径） |
| `public GameObject Root { get; private set; }` | 面板对应的**场景物体**。这一行是"逻辑对象"和"屏幕物体"之间的唯一连接点 |
| `protected BasePanel(UIType type)` | 构造函数用 `protected`：只有**子类**能调用，外部不能 `new`。这是配合 `abstract` 的常见写法 |
| `MYUI = type;` | 存下身份 |
| `public void Bind(GameObject root)` | 公开方法，由 `PanelManager` 调用，把物体存进 `Root` |
| `public virtual void OnEnter() { }` | **虚方法**：有默认空实现，子类可以重写。`virtual` 是"允许子类改"的关键字 |
| 另外三个 `virtual` | 同上，分别是"被盖住 / 重新露出 / 关闭" |

**为什么它不是 MonoBehaviour**

- MonoBehaviour 不能 `new`，必须挂在 GameObject 上；
- 面板的"逻辑"不需要每帧执行，也不需要挂在物体上；
- 做成普通类后，`new SettingsPanel()` 只是一个几十字节的对象，非常轻。

**代价**：它不会自动收到 `Awake`/`Update`，所有方法必须由 `PanelManager` 手动调用。

---

### 5.3 `UIManager.cs` —— 创建与缓存

```csharp
public class UIManager
{
    private readonly Dictionary<string, GameObject> dicUI =
        new Dictionary<string, GameObject>();

    private readonly Transform parent;

    public UIManager(Transform parent)
    {
        this.parent = parent;
    }

    public GameObject GetSingleUI(UIType type)
    {
        if (parent == null)
        {
            Debug.LogError("UIManager 的父节点为空，请检查 GameRoot 的 canvasRoot");
            return null;
        }

        if (dicUI.TryGetValue(type.Path, out GameObject cached) && cached != null)
        {
            cached.SetActive(true);
            return cached;
        }

        GameObject prefab = Resources.Load<GameObject>(type.Path);
        if (prefab == null)
        {
            Debug.LogError("找不到 UI 预制体：" + type.Path);
            return null;
        }

        GameObject go = Object.Instantiate(prefab, parent);
        go.name = type.Name;

        dicUI[type.Path] = go;
        return go;
    }

    public void Hide(GameObject go)
    {
        if (go != null) go.SetActive(false);
    }
}
```

**字段部分**

| 代码 | 含义 |
|---|---|
| `Dictionary<string, GameObject>` | **泛型字典**。尖括号里两个类型：左边是"键"的类型，右边是"值"的类型。这里键是字符串（面板路径），值是面板物体 |
| `readonly` | 只能在这里或构造函数里赋值，之后不能再 `= new ...` |
| `= new Dictionary<...>()` | **字段初始化器**：对象创建时自动执行，创建一个空字典 |
| `private readonly Transform parent;` | 面板的父节点（`GlobalCanvas` 的 `Transform`） |

**构造函数**

```csharp
public UIManager(Transform parent)
{
    this.parent = parent;
}
```

- `this.parent` 指"本对象的字段"；
- 右边 `parent` 指"参数"；
- 因为两者同名，必须用 `this.` 区分。**不写 `this.` 就变成自己赋值给自己，字段永远是 null**。

**`GetSingleUI` 的流程**

| 行 | 代码 | 说明 |
|---|---|---|
| 1 | `if (parent == null)` | 父节点为空就没法挂，直接报错 |
| 2 | `Debug.LogError(...)` | 在 Console 打红色错误 |
| 3 | `return null;` | 返回"没有"，调用方要处理 |
| 4 | `dicUI.TryGetValue(type.Path, out GameObject cached)` | **`out` 参数**：方法内部会给这个变量赋值，把结果带出来。`cached` 是"如果找到，就存这里" |
| 5 | `&& cached != null` | 找到了还不够，还要确认物体没被销毁（Unity 中被销毁的对象会"假 null"） |
| 6 | `cached.SetActive(true)` | 重新显示上次隐藏的面板 |
| 7 | `return cached;` | 直接返回，后面的代码不执行 |
| 8 | `Resources.Load<GameObject>(type.Path)` | 从 `Assets/Resources/` 下按路径加载预制体。`<GameObject>` 是泛型，表示要什么类型 |
| 9 | `Object.Instantiate(prefab, parent)` | **克隆**一份预制体，并指定父节点。第二个参数是 `Transform` 重载 |
| 10 | `go.name = type.Name;` | 改名字，让 Hierarchy 里看得清（否则叫 `SettingsPanel(Clone)`） |
| 11 | `dicUI[type.Path] = go;` | **索引器赋值**：字典的 `[键] = 值` 就是"添加或覆盖" |
| 12 | `return go;` | 返回给调用者 |

**`Hide`**

```csharp
if (go != null) go.SetActive(false);
```

只隐藏、不销毁。这样下次打开能复用，而且面板里的状态（比如滑块位置）还保留着。

---

### 5.4 `PanelManager.cs` —— 栈与生命周期

```csharp
public class PanelManager
{
    private readonly Stack<BasePanel> stackPanel = new Stack<BasePanel>();
    private readonly UIManager ui;

    public PanelManager(Transform canvasRoot)
    {
        ui = new UIManager(canvasRoot);
    }

    public bool IsEmpty => stackPanel.Count == 0;
    public int Count => stackPanel.Count;
```

| 代码                                              | 含义                                                     |
| ----------------------------------------------- | ------------------------------------------------------ |
| `Stack<BasePanel>`                              | **栈**：只能从顶部放、从顶部取的数据结构。`<BasePanel>` 表示只装面板对象          |
| `readonly` + 初始化器                               | 同上，创建后不能再换                                             |
| `ui = new UIManager(canvasRoot);`               | 把 Canvas 交给 UIManager，由它负责挂载                           |
| `public bool IsEmpty => stackPanel.Count == 0;` | **表达式体属性**：`=>` 后面直接写表达式，等价于 `{ get { return ...; } }` |
| `Count`                                         | 面板数量                                                   |

**Push：打开面板**

```csharp
public void Push(BasePanel panel)
{
    if (panel == null) return;

    if (stackPanel.Count > 0)
        stackPanel.Peek().OnPause();

    GameObject go = ui.GetSingleUI(panel.MYUI);
    if (go == null) return;

    panel.Bind(go);
    stackPanel.Push(panel);
    panel.OnEnter();
    ApplyPause();
}
```

| 行 | 代码 | 说明 |
|---|---|---|
| 1 | `if (panel == null) return;` | 保护：传空就什么都不做 |
| 2 | `if (stackPanel.Count > 0)` | 栈里已经有面板吗 |
| 3 | `stackPanel.Peek()` | **Peek**：只看栈顶，不弹出 |
| 4 | `.OnPause()` | 让旧面板暂停（虚方法，执行子类版本） |
| 5 | `ui.GetSingleUI(panel.MYUI)` | 要面板物体；`panel.MYUI` 是 `UIType` |
| 6 | `if (go == null) return;` | 拿不到物体就取消本次打开（不入栈、不暂停） |
| 7 | `panel.Bind(go)` | 物体交给面板对象 |
| 8 | `stackPanel.Push(panel)` | 面板对象入栈 |
| 9 | `panel.OnEnter()` | 执行"打开时"逻辑 |
| 10 | `ApplyPause()` | 最后才决定暂停，保证看到最新栈状态 |

**Pop：关闭面板**

```csharp
public void Pop()
{
    if (stackPanel.Count == 0) return;

    BasePanel top = stackPanel.Peek();
    top.OnExit();
    ui.Hide(top.Root);
    stackPanel.Pop();

    if (stackPanel.Count > 0)
        stackPanel.Peek().OnResume();

    ApplyPause();
}
```

| 行 | 代码 | 说明 |
|---|---|---|
| 1 | 空栈保护 | 没面板就不做 |
| 2 | `top = Peek()` | 取栈顶，先不弹出 |
| 3 | `top.OnExit()` | 面板自己的关闭逻辑 |
| 4 | `ui.Hide(top.Root)` | 隐藏物体（不销毁） |
| 5 | `stackPanel.Pop()` | 真正弹出（移除并返回） |
| 6 | `if (Count > 0) Peek().OnResume()` | 下面还有面板 → 让它重新露出 |
| 7 | `ApplyPause()` | 重算暂停 |

**PopAll 与 ApplyPause**

```csharp
public void PopAll()
{
    while (stackPanel.Count > 0) Pop();
}

private void ApplyPause()
{
    bool inGame = SceneManager.GetActiveScene().name == "MainScene";
    Time.timeScale = (inGame && stackPanel.Count > 0) ? 0f : 1f;
}
```

| 代码 | 含义 |
|---|---|
| `while (...) Pop();` | 循环关闭，直到栈空 |
| `SceneManager.GetActiveScene()` | 取当前激活的场景 |
| `.name == "MainScene"` | 判断场景名 |
| `条件 ? A : B` | **三元运算符**："条件成立取 A，否则取 B" |
| `0f` / `1f` | `f` 表示 float 字面量 |
| 两个条件 `&&` | 同时满足才暂停 |

---

### 5.5 `GameRoot.cs` —— 唯一的驱动者

```csharp
public class GameRoot : MonoBehaviour
{
    public static GameRoot Instance { get; private set; }
    public static PanelManager Panels { get; private set; }

    public static bool IsAnyPanelOpen =>
        Instance != null && Panels != null && !Panels.IsEmpty;

    [SerializeField] private Transform canvasRoot;

    void Awake()
    {
        if (Instance != null)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        Panels = new PanelManager(canvasRoot);
    }

    void Update()
    {
        if (!Input.GetKeyDown(KeyCode.Escape)) return;

        if (!Panels.IsEmpty)
        {
            Panels.Pop();
            return;
        }

        Panels.Push(new SettingsPanel());
    }

    public static void BackToMenu()
    {
        if (Panels != null) Panels.PopAll();
        Time.timeScale = 1f;
        SceneManager.LoadScene("StartScene");
    }
}
```

| 代码 | 含义 |
|---|---|
| `: MonoBehaviour` | 继承 MonoBehaviour，才能挂在物体上、才能收到 `Awake`/`Update` |
| `public static GameRoot Instance { get; private set; }` | **静态属性**：属于类而不是实例。全项目只有一份，谁都能读，只有本类能写 |
| `public static PanelManager Panels` | 同上，存面板管理器 |
| `=>` 表达式体属性 | `IsAnyPanelOpen` 是只读属性，三个条件同时成立才返回 true |
| `Instance != null && Panels != null && !Panels.IsEmpty` | `&&` 是"且"，`!` 是"取反"。任一为 null 就短路，不会报空引用 |
| `[SerializeField] private Transform canvasRoot;` | **特性**：让私有字段显示在 Inspector 里，可以拖引用 |
| `void Awake()` | Unity 生命周期：物体创建时调用一次 |
| `if (Instance != null)` | 已经有宿主了（说明是从别的场景切回来，场景里又生成了一个） |
| `Destroy(gameObject)` | 把重复的自己销毁 |
| `return;` | 提前结束 `Awake` |
| `Instance = this;` | `this` 指当前这个组件实例 |
| `DontDestroyOnLoad(gameObject)` | 切场景时不销毁这个物体（连同子物体 `GlobalCanvas`） |
| `new PanelManager(canvasRoot)` | 创建管理器，把 Canvas 传进去 |
| `void Update()` | 每帧调用一次 |
| `Input.GetKeyDown(KeyCode.Escape)` | 返回 bool：这一帧是否按下了 ESC |
| `if (!... ) return;` | 没按就提前结束 |
| `Panels.IsEmpty` | 栈是否为空 |
| `Panels.Pop()` / `Push(...)` | 关闭 / 打开 |
| `public static void BackToMenu()` | 静态方法，供按钮脚本直接调用 |
| `SceneManager.LoadScene("StartScene")` | 按名字加载场景 |

**为什么 `Update` 放在 GameRoot 而不是面板里**

因为面板会在关闭时被隐藏/出栈，而 ESC 必须随时能响应。`GameRoot` 常驻，所以它的 `Update` 一直有效。

**注意**：现在 `Update` 没有判断场景，所以 `StartScene` 里按 ESC 也会打开设置面板。这是刻意保留的行为（和旧版一致）。

---

### 5.6 `SettingsPanel.cs` —— 设置面板的逻辑

```csharp
public class SettingsPanel : BasePanel
{
    public SettingsPanel() : base(new UIType("Panel/SettingsPanel")) { }

    public override void OnEnter()
    {
        if (Root == null) return;

        SettingsPanelView view = Root.GetComponent<SettingsPanelView>();
        if (view == null) return;

        bool inGame = SceneManager.GetActiveScene().name == "MainScene";
        view.SetBackVisible(inGame);
    }

    public override void OnExit()
    {
    }
}
```

| 代码 | 含义 |
|---|---|
| `: BasePanel` | 继承基类，获得 `MYUI`、`Root`、四个虚方法 |
| `public SettingsPanel() : base(...)` | **构造函数初始化器**：先调用父类构造函数，再执行自己的函数体 |
| `base(new UIType("Panel/SettingsPanel"))` | 把新建的 `UIType` 传给父类，父类存进 `MYUI` |
| `public override void OnEnter()` | **重写**父类的虚方法。`override` 必须写，否则只是"隐藏"，父类版本仍会被调用 |
| `if (Root == null) return;` | 防御性判空 |
| `Root.GetComponent<SettingsPanelView>()` | 从物体上取指定类型的组件。`<T>` 是泛型写法 |
| `SceneManager.GetActiveScene().name` | 当前场景名 |
| `view.SetBackVisible(inGame)` | 调用视图方法，传一个 bool |

---

### 5.7 `SettingsPanelView.cs` —— 接收按钮点击

```csharp
public class SettingsPanelView : MonoBehaviour
{
    public GameObject backButton;

    public void SetBackVisible(bool visible)
    {
        if (backButton != null) backButton.SetActive(visible);
    }

    public void Close()
    {
        GameRoot.Panels.Pop();
    }

    public void Menu()
    {
        GameRoot.BackToMenu();
    }
}
```

| 代码 | 含义 |
|---|---|
| `: MonoBehaviour` | 挂在预制体根上 |
| `public GameObject backButton;` | 公开字段，Inspector 里能拖；存"返回主菜单"按钮 |
| `SetBackVisible(bool visible)` | 接收一个布尔参数，控制按钮显隐 |
| `GameRoot.Panels.Pop()` | 静态成员调用：不需要实例，直接 `类名.成员` |
| `GameRoot.BackToMenu()` | 同上 |

**按钮是怎么连到这两个方法的**

1. 选中预制体里的 `done` 按钮；
2. Inspector 的 `Button → OnClick ()`；
3. 把预制体根拖进去（它上面有 `SettingsPanelView`）；
4. 下拉选 `SettingsPanelView → Close`。

Unity 会把"点击时调用哪个对象的哪个方法"存进预制体。运行时点一下就会执行。

---

## 6. 运行时状态表

**场景：MainScene，连续按 ESC**

| 时刻 | 触发 | 栈内容 | 面板物体 | timeScale | 说明 |
|---|---|---|---|---|---|
| 开始 | — | 空 | 不存在 | 1 | — |
| ESC 第 1 次 | `Push` | `[SettingsPanel]` | 新建并显示 | **0** | 走了 `Resources.Load` + `Instantiate` |
| ESC 第 2 次 | `Pop` | 空 | 隐藏 | 1 | 走了 `OnExit` + `Hide` |
| ESC 第 3 次 | `Push` | `[SettingsPanel]` | 复用并显示 | **0** | 走了字典命中分支 |

**第三次时**：

- 面板**对象**是新的（`new SettingsPanel()`）；
- 面板**物体**是旧的（字典里那个），所以滑块位置等状态还在。

---

## 7. 关闭面板的完整过程（逐调用）

```
① GameRoot.Update()                              [GameRoot.cs L40-44]
   检测到栈不空 → Panels.Pop()
② PanelManager.Pop()                             [PanelManager.cs L48-62]
   ├ 空栈保护
   ├ top = Peek()                                → 拿到设置面板对象
   ├ top.OnExit()                                → SettingsPanel 里是空实现
   ├ ui.Hide(top.Root)                           → UIManager.SetActive(false)
   ├ stackPanel.Pop()                            → 栈变空，对象等待 GC
   ├ 栈空 → 跳过 OnResume
   └ ApplyPause()                                → 栈空 → timeScale = 1
③ 回到 Update，结束
```

---

## 8. 返回主菜单的完整过程

```
① 点击 back 按钮
② SettingsPanelView.Menu()                       [SettingsPanelView.cs]
③ GameRoot.BackToMenu()                          [GameRoot.cs L50-55]
   ├ Panels.PopAll()                             → 循环 Pop 直到栈空
   ├ Time.timeScale = 1f
   └ SceneManager.LoadScene("StartScene")
④ Unity 卸载 MainScene，加载 StartScene
⑤ StartScene 里的 GameRoot 物体被创建 → Awake 执行
⑥ 发现 Instance 已经存在 → Destroy(gameObject)，重复的宿主消失
⑦ 原来那个 GameRoot（连同 GlobalCanvas）继续存在
```

**为什么面板切场景后还能用**

因为 `GlobalCanvas` 是 `GameRoot` 的子物体，而 `GameRoot` 调了 `DontDestroyOnLoad`——父物体不销毁，子物体也不会销毁。

---

## 9. 所有数据分别存在哪

| 数据 | 存在哪个脚本 | 字段 | 生命周期 |
|---|---|---|---|
| 面板管理器 | GameRoot | `Panels`（静态） | 整个游戏 |
| 全局宿主 | GameRoot | `Instance`（静态） | 整个游戏 |
| 面板父节点 | GameRoot | `canvasRoot` | 整个游戏 |
| 打开顺序 | PanelManager | `stackPanel` | 整个游戏 |
| 已创建的面板物体 | UIManager | `dicUI` | 整个游戏 |
| 当前面板身份 | BasePanel | `MYUI` | 一次打开期间 |
| 当前面板物体 | BasePanel | `Root` | 一次打开期间 |
| 返回按钮引用 | SettingsPanelView | `backButton` | 跟着预制体 |

**关键区别**：`MYUI` 和 `Root` 是"每次打开都新建的面板对象"上的字段；`dicUI` 里存的是"一直留着"的物体。

---

## 10. 语法速查表

| 语法 | 含义 | 本文出现在 |
|---|---|---|
| `public` / `private` / `protected` | 访问级别：谁能用 | 每个字段和方法 |
| `static` | 属于类，不属于实例 | `GameRoot.Instance`、`BackToMenu` |
| `readonly` | 只能在声明或构造函数里赋值 | `PanelManager.stackPanel` |
| `abstract` | 不能 `new`，只能继承 | `BasePanel` |
| `virtual` | 有默认实现，子类可重写 | `OnEnter` 等 |
| `override` | 重写父类的虚方法（必须写） | `SettingsPanel.OnEnter` |
| `{ get; private set; }` | 自动属性，外部只读 | `UIType.Path` |
| `=>`（表达式体） | 单表达式方法/属性的简写 | `IsEmpty`、`IsAnyPanelOpen` |
| `T` / `<T>`（泛型） | 容器或方法"装什么类型" | `Stack<BasePanel>`、`GetComponent<T>` |
| `out` | 输出参数，方法内部赋值带出来 | `TryGetValue` |
| `?:`（三元） | 条件成立取前，否则取后 | `ApplyPause` |
| `&&` / `!` | 逻辑与 / 取反 | 多处 |
| `null` | 空引用 | 多处 |
| `this.` | 当前实例的成员 | `UIManager` 构造函数 |
| `base(...)` | 调用父类构造函数 | `SettingsPanel` |
| `[]`（索引器） | 按键取值/赋值 | `dicUI[path] = go` |
| `while` | 循环 | `PopAll` |
| `f` 后缀 | float 字面量 | `0f`、`1f` |

---

## 11. Unity API 速查表

| API | 作用 | 出现在 |
|---|---|---|
| `MonoBehaviour` | 能挂在 GameObject 上的组件基类 | GameRoot、View |
| `Awake()` | 物体创建时调用一次 | GameRoot |
| `Update()` | 每帧调用一次 | GameRoot |
| `DontDestroyOnLoad(obj)` | 切场景不销毁该物体（含子物体） | GameRoot.Awake |
| `Destroy(obj)` | 销毁物体 | GameRoot.Awake |
| `Input.GetKeyDown(KeyCode)` | 这一帧是否按下某键 | GameRoot.Update |
| `Time.timeScale` | 全局时间倍速，0 = 暂停 | PanelManager.ApplyPause |
| `SceneManager.GetActiveScene()` | 当前场景 | PanelManager、SettingsPanel |
| `SceneManager.LoadScene(name)` | 加载场景 | GameRoot.BackToMenu |
| `Resources.Load<T>(path)` | 从 Resources 目录加载资源 | UIManager |
| `Object.Instantiate(prefab, parent)` | 克隆预制体并指定父节点 | UIManager |
| `GameObject.SetActive(bool)` | 显示/隐藏物体 | UIManager |
| `GameObject.GetComponent<T>()` | 取物体上的组件 | SettingsPanel |
| `[SerializeField]` | 让私有字段在 Inspector 显示 | GameRoot.canvasRoot |
| `Canvas` + `CanvasScaler` | UI 渲染与分辨率适配 | GlobalCanvas |

---

## 12. 常见错误与排查

| 现象 | 可能原因 | 排查方式 |
|---|---|---|
| 按 ESC 没反应 | 场景里没有 `GameRoot`，或它被禁用了 | Hierarchy 里找 `GameRoot`，看 Inspector 的勾选 |
| 打开面板时报"找不到 UI 预制体" | 预制体不在 `Resources` 下，或路径拼错 | 检查 `Assets/Resources/Panel/SettingsPanel.prefab` 是否存在 |
| 报"父节点为空" | `GameRoot` 的 `canvasRoot` 没拖 | 选中 GameRoot，看 Inspector 的 Canvas Root 字段 |
| 面板出现但点不了按钮 | 场景里没有 `EventSystem`，或有两个 | Hierarchy 搜 EventSystem，只能有一个 |
| 面板打开后游戏没暂停 | 当前不是 `MainScene`，或栈里没有面板 | 看 `ApplyPause` 的两个条件 |
| 关闭后游戏还是停的 | `timeScale` 被别处改成 0 了 | 全局搜 `timeScale`，只能有一处写 |
| 返回主菜单后多出一个 GameRoot | 单例保护被删了 | 看 `Awake` 里的 `if (Instance != null)` |
| 面板叠了两层 | 重复 `Push` 同一个面板 | 检查调用方，或在 `Push` 里加去重 |

---

## 13. 练习题

### 练习 1
`Push` 里为什么先 `panel.Bind(go)` 再 `panel.OnEnter()`？反过来会怎样？

<details>
<summary>答案</summary>

`OnEnter` 里会通过 `Root.GetComponent<...>()` 取视图。如果先调 `OnEnter`，此时 `Root` 还是 null，`OnEnter` 里的判空会直接 return，面板就不会初始化（back 按钮不会按场景显隐）。
</details>

### 练习 2
如果 `UIManager` 里不写 `dicUI[type.Path] = go;`，会发生什么？

<details>
<summary>答案</summary>

字典永远是空的。每次打开都会重新 `Resources.Load` + `Instantiate`，屏幕上会叠出多个面板物体，缓存失效。
</details>

### 练习 3
为什么 `ApplyPause` 用 `stackPanel.Count > 0` 而不是"只要有一个面板打开就恢复"？

<details>
<summary>答案</summary>

因为可能有多个面板叠在一起（暂停 → 设置 → 确认框）。关掉最上面的确认框，下面还有面板，游戏仍然应该暂停。用 `Count > 0` 才能正确处理多层。
</details>

### 练习 4
`SettingsPanel` 为什么可以 `new`，而 `BasePanel` 不行？

<details>
<summary>答案</summary>

`BasePanel` 声明为 `abstract`（抽象类），C# 禁止直接实例化；`SettingsPanel` 是具体子类，实现了抽象类要求的所有内容（这里四个虚方法都有默认实现，所以子类不必强制重写），因此可以 `new`。
</details>

### 练习 5
场景从 `MainScene` 切回 `StartScene` 后，为什么 `GlobalCanvas` 还在？

<details>
<summary>答案</summary>

`GlobalCanvas` 是 `GameRoot` 的子物体。`GameRoot.Awake` 调了 `DontDestroyOnLoad(gameObject)`，父物体不销毁，子物体一并保留。
</details>
