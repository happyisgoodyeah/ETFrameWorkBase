# ET 框架设计整理

> 本文是原工程的历史参考资料。空模板的实际入口、配表和业务包状态见根目录 README。

本文基于当前工程 `Packages/cn.etetet.*` 内的 ET 相关包整理，目标是把 ET 的**结构、分层、核心对象、生命周期、调度模型、异步模型、消息模型、代码生成与约束**说清楚，让人能够按图索骥地读懂框架本体，而不是只会照抄业务写法。

阅读顺序建议：第 1~3 章建立整体印象，第 4~9 章是框架的真正核心（World / Fiber / Entity / System / Event / ETTask），第 10 章之后是各个能力模块和工程化设施。

---

## 1. ET 是什么

一句话：**ET 是一个「树状 Entity + 静态 System + 单线程纤程 + 事件驱动 + 双端同构」的 C# 游戏框架**。

它和常见的 Unity 框架有几个根本区别，先记住这几条，后面所有设计都能推出来：

| 维度 | ET 的选择 | 与常规做法的区别 |
| --- | --- | --- |
| 数据组织 | 树状 `Entity`，只有 `Parent→Child` 和 `Entity→Component` 两种关系 | 不是扁平 ECS 的 `World + Archetype`，没有 System 遍历全表 |
| 逻辑归属 | 逻辑放在静态类的扩展方法（`XxxSystem`）里，Entity 只放数据 | 不是把逻辑写在类内部方法里 |
| 并发模型 | 每个 `Fiber`（纤程）单线程执行，纤程之间只能发消息 | 不是共享内存 + 锁 |
| 异步模型 | 自己实现的 `ETTask`，无线程切换，可挂在 Fiber 上下文 | 不是 `System.Threading.Tasks.Task` |
| 双端 | 客户端与服务端**共用同一套代码与 Entity 定义**，靠 `SceneType` / 目录 / 宏区分 | 不是两套工程 |
| 表现层 | Unity 的 `GameObject` 只是表现，业务状态在 Entity 树上 | 不是 MonoBehaviour 承载业务 |
| 热更 | `Model / ModelView / Hotfix / HotfixView` 四个 DLL，通过 HybridCLR + 反射入口加载 | 不是全量 AOT |

> 关键心智模型：**ET 的 `Entity` 首先是「运行时数据树节点」**，既不是纯 POCO，也不是 Unity 表现对象。设计时先问「这份数据挂在哪棵树的哪个节点上」，再问「它是 Child 还是 Component」。

---

## 2. 包结构与目录约定

### 2.1 包划分

主代码区在 `Packages/cn.etetet.*`，不是 `Assets/Scripts`。

**框架基础设施**

| 包 | 职责 |
| --- | --- |
| `cn.etetet.core` | ET 框架本体：Entity、System、Fiber、World、EventSystem、ETTask、Timer、CoroutineLock、网络、序列化 |
| `cn.etetet.loader` | Unity 侧入口：`Init.cs`、`CodeLoader`、`GlobalConfig`、编译/构建/CodeMode 工具 |
| `cn.etetet.sourcegenerator` | 源码生成器 + Roslyn 分析器（ET0001~ET0032）+ 框架标记特性 |
| `cn.etetet.hybridclr` | HybridCLR 热更运行时 |
| `cn.etetet.memorypack` | MemoryPack 二进制序列化 |
| `cn.etetet.proto` | proto2cs，把 `.proto` 生成 C# 消息类 |
| `cn.etetet.excel` | Excel 导表工具链入口 |
| `cn.etetet.yooassets` | YooAsset 资源系统 |
| `cn.etetet.mathematics` | Unity.Mathematics 的双端封装（补 dotnet 侧） |
| `cn.etetet.referencecollector` | Prefab 引用收集 |
| `cn.etetet.packagemanager` | ET 自己的包管理器 |

**服务器/网络能力**

| 包 | 职责 |
| --- | --- |
| `cn.etetet.netinner` | 进程间内网消息（`ProcessOuterSender` / `MessageSender`） |
| `cn.etetet.router` | Router 转发节点，客户端通过它连 Gate（弱网/切网重连） |
| `cn.etetet.actorlocation` | Actor 位置服务：`LocationProxyComponent`、有序 Mailbox、Object Add/Get/Lock |
| `cn.etetet.http` | 内置 HTTP 服务（`HttpComponent` + `[HttpHandler]`） |
| `cn.etetet.console` | 服务端控制台命令（`[ConsoleHandler]`，如 ReloadDll / ReloadConfig） |
| `cn.etetet.watcher` | 进程守护 |
| `cn.etetet.startconfig` | `StartProcessConfig` / `StartSceneConfig` 启动配置 |
| `cn.etetet.startbase` | 启动流程基础（`EntryEvent1_InitStartBase` 等） |

**玩法能力（框架自带示例模块）**

| 包 | 职责 |
| --- | --- |
| `cn.etetet.unit` | `Unit` / `UnitComponent`，游戏内单位与容器 |
| `cn.etetet.numeric` | 数值系统 `NumericComponent` + `[NumericWatcher]` |
| `cn.etetet.move` | 移动组件 `MoveComponent` |
| `cn.etetet.ai` | AI 组件 `AIComponent` |
| `cn.etetet.aoi` | 服务端 AOI（`Cell` / `AOIEntity` / `AOIManagerComponent`） |
| `cn.etetet.recast` | Recast/Detour 寻路 |
| `cn.etetet.login` | 登录全链路：Realm / Gate / NetClient / Router / Ping |
| `cn.etetet.ui` | ET 自带的极简 UI 模块（与 YIUI 是两套，YIUI 工程一般不用它） |
| `cn.etetet.statesync` | 状态同步 Demo 业务（当前 `SceneName = StateSync`） |
| `cn.etetet.demores` | Demo 资源 |
| `cn.etetet.gamebase` / `cn.etetet.gameplay` | 项目自己的基础层与玩法层 |

### 2.2 目录 → 程序集映射

每个包内部按同一套目录约定组织，**物理目录不等于程序集，但目录名决定了它属于哪个程序集**：

```
Packages/cn.etetet.xxx/
├── Runtime/                 # 纯 Unity 运行时代码（非热更，AOT）
├── Editor/                  # Unity Editor 工具
├── Scripts/
│   ├── Core/                # → ET.Core       （框架底层，不热更）
│   ├── Loader/              # → ET.Loader     （Unity 入口，不热更）
│   ├── Model/               # → ET.Model      （数据/协议，热更）
│   ├── ModelView/           # → ET.ModelView  （客户端数据/轻量 Unity 桥接，热更）
│   ├── Hotfix/              # → ET.Hotfix     （业务逻辑，热更）
│   └── HotfixView/          # → ET.HotfixView （表现逻辑，热更）
└── DotNet~/                 # 纯 dotnet 工程（服务端/生成器），Unity 不编译
```

每层再按 `Share` / `Client` / `Server` 分子目录：

- `Share`：客户端服务端都要
- `Client`：只有客户端要
- `Server`：只有服务端要

> 注意：`Packages/cn.etetet.core/Scripts/Hotfix/...` 虽然在 core 包里，但它属于 `ET.Hotfix` 程序集，是热更层。**包边界 ≠ 程序集边界**。

### 2.3 四层分工与依赖方向

```
ET.Core  (底层设施，不能反向依赖任何上层)
   ↑
ET.Model (纯数据、配置、协议)
   ↑                     ↖
ET.ModelView             ET.Hotfix (业务逻辑，不能调 View)
(客户端表现数据/Unity桥接)    ↑
   ↖                      ↗
      ET.HotfixView (UI/表现/资源，可依赖以上全部)
```

| 层 | 放什么 | 不放什么 |
| --- | --- | --- |
| `Core` | Entity/System 基类、Fiber、ETTask、网络、序列化、工具 | 任何业务 |
| `Model` | `Entity` 类定义（只有字段）、枚举、协议、配置类 | 逻辑、Unity API |
| `ModelView` | 客户端 Entity 定义、Unity 轻量桥接（如 `GlobalComponent`） | 重业务逻辑 |
| `Hotfix` | `XxxSystem` 静态类、`MessageHandler`、服务端逻辑 | UI、`UnityEngine` 强依赖、**非 const 静态字段** |
| `HotfixView` | UI System、资源加载、动画、Unity 强相关 | 服务端逻辑 |

这个分层不是靠人自觉，而是靠 **Roslyn 分析器强制**（见第 20 章）。

### 2.4 CodeMode

`Packages/cn.etetet.loader/Resources/GlobalConfig.asset` 里的 `CodeMode` 决定当前编译哪一套代码：

```csharp
public enum CodeMode { Client = 1, Server = 2, ClientServer = 3 }
```

工程根目录能看到两类 csproj：

- `ET.Hotfix.csproj`、`ET.Model.csproj` …… → 当前 CodeMode 参与编译的
- `Ignore.ET.Xxx.csproj` → 当前 CodeMode 被排除的包

当前工程 `CodeMode = ClientServer`，即单进程同时跑客户端和服务端逻辑，方便本地开发。

---

## 3. 启动链路（从 Unity 到 ET）

完整启动链路分三段：**Unity 侧 → 代码加载 → ET 侧**。

```mermaid
flowchart TD
    A["Init.unity 场景 / Init.cs (MonoBehaviour)"] --> B["Options 解析 + GlobalConfig"]
    B --> C["Logger / TimeInfo / FiberManager 单例"]
    C --> D["ResourcesComponent.CreatePackageAsync(DefaultPackage)"]
    D --> E["CodeLoader.Start()"]
    E --> F["加载 Model/ModelView/Hotfix/HotfixView DLL"]
    F --> G["World.AddSingleton&lt;CodeTypes&gt;(所有程序集)"]
    G --> H["反射调用 ET.Entry.Start()"]
    H --> I["注册序列化 / SceneType / ObjectPool / IdGenerater / Opcode"]
    I --> J["CodeTypes.CodeProcess() 创建 [CodeProcess] 单例"]
    J --> K["ConfigLoader.LoadAsync() 加载所有配置"]
    K --> L["FiberManager.Create(Main) 创建主纤程"]
    L --> M["FiberInit_Main：root.SceneType = Options.SceneName"]
    M --> N["PublishAsync EntryEvent1 → EntryEvent2 → EntryEvent3"]
    N --> O["EntryEvent3_InitClient：挂 GlobalComponent / YIUIMgrComponent 等"]
```

### 3.1 Unity 侧：`Init.cs`

`Packages/cn.etetet.loader/Scripts/Loader/Client/Init.cs`

```csharp
private async ETTask StartAsync()
{
    DontDestroyOnLoad(gameObject);
    AppDomain.CurrentDomain.UnhandledException += (s, e) => Log.Error(e.ExceptionObject.ToString());

    // 命令行参数 → Options 单例（客户端传空串走默认值）
    Parser.Default.ParseArguments<Options>("".Split(" "))
        .WithParsed(o => World.Instance.AddSingleton(o));

    GlobalConfig globalConfig = Resources.Load<GlobalConfig>("GlobalConfig");
    Options.Instance.SceneName = globalConfig.SceneName;   // ← 决定根 Scene 类型

    World.Instance.AddSingleton<Logger>().Log = new UnityLogger();
    ETTask.ExceptionHandler += Log.Error;

    World.Instance.AddSingleton<TimeInfo>();
    World.Instance.AddSingleton<FiberManager>();

    await World.Instance.AddSingleton<ResourcesComponent>()
                        .CreatePackageAsync("DefaultPackage", true);

    World.Instance.AddSingleton<CodeLoader>().Start().NoContext();
}

private void Update()      { TimeInfo.Instance.Update(); FiberManager.Instance.Update(); }
private void LateUpdate()  { FiberManager.Instance.LateUpdate(); }
private void OnApplicationQuit() { World.Instance.Dispose(); }
```

**整个 ET 的心跳只有这三行**：`FiberManager.Update()` / `LateUpdate()` 驱动所有纤程，`TimeInfo.Update()` 刷新帧时间。

### 3.2 代码加载：`CodeLoader`

```
Model / ModelView   →  只在启动时加载一次（含 Entity 定义，不能热重载）
Hotfix / HotfixView →  可以 Reload（F7），因为只有静态类和 System
```

- **Editor 下**：直接 `File.ReadAllBytes` 读 `Packages/cn.etetet.loader/Bundles/Code/*.dll.bytes`
- **打包后**：通过 YooAsset 加载 `TextAsset`；IL2CPP 还要 `RuntimeApi.LoadMetadataForAOTAssembly` 补 AOT 元数据
- 最后 `new StaticMethod(modelAssembly, "ET.Entry", "Start").Run()` 反射进入热更世界

`Reload()` 只重载 `Hotfix / HotfixView`，然后重建 `CodeTypes` 并 `CodeProcess()`，把所有 `[CodeProcess]` 单例重新构建一遍——这就是 F7 热重载的原理。

> 因为 `Hotfix` 程序集会被整体替换，所以分析器 **禁止 Hotfix 中出现非 `const` 静态字段**（ET0004）：重载后旧静态字段的值会丢，容易产生诡异 bug。

### 3.3 ET 侧：`Entry.Start()`

`Packages/cn.etetet.core/Scripts/Model/Share/Entry.cs`

```csharp
private static async ETTask StartAsync()
{
    WinPeriod.Init();                 // Windows 时间精度
    MongoRegister.Init();             // BSON 序列化注册
    MemoryPackRegister.Init();        // MemoryPack 注册
    EntitySerializeRegister.Init();   // Entity 自定义序列化器

    World.Instance.AddSingleton<SceneTypeSingleton, Type>(typeof(SceneType)); // int ↔ 名字
    World.Instance.AddSingleton<ObjectPool>();
    World.Instance.AddSingleton<IdGenerater>();
    World.Instance.AddSingleton<OpcodeType>();     // 消息号 ↔ 类型
    World.Instance.AddSingleton<MessageQueue>();   // 跨 Fiber 消息队列
    // World.Instance.AddSingleton<NetServices>(); // ← 本工程单机模式下已注释

    LogMsg logMsg = World.Instance.AddSingleton<LogMsg>();
    logMsg.AddIgnore(LoginOuter.C2G_Ping);
    logMsg.AddIgnore(LoginOuter.G2C_Ping);

    CodeTypes.Instance.CodeProcess();                              // 创建 [CodeProcess] 单例
    await World.Instance.AddSingleton<ConfigLoader>().LoadAsync();  // 加载配置
    await FiberManager.Instance.Create(SchedulerType.Main, SceneType.Main, 0, SceneType.Main, "");
}
```

> ⚠️ 工程改动点：`NetServices` 的注册在本仓库被注释掉了（注释写着"单机模式下从启动源头禁用网络服务集合初始化"）。如果要恢复联网，需要把这一行放回来。

### 3.4 `FiberInit_Main` 与 EntryEvent

```csharp
[Invoke(SceneType.Main)]
public class FiberInit_Main: AInvokeHandler<FiberInit, ETTask>
{
    public override async ETTask Handle(FiberInit fiberInit)
    {
        Scene root = fiberInit.Fiber.Root;
        root.SceneType = SceneTypeSingleton.Instance.GetSceneType(Options.Instance.SceneName);

        await EventSystem.Instance.PublishAsync(root, new EntryEvent1());
        await EventSystem.Instance.PublishAsync(root, new EntryEvent2());
        await EventSystem.Instance.PublishAsync(root, new EntryEvent3());
    }
}
```

- 主 Fiber 创建时 SceneType 是 `Main`，随后被改成 `Options.SceneName`（本工程是 `StateSync`）
- `EntryEvent1/2/3` 是三个**阶段化的启动扩展点**，各业务包各自订阅：
  - `EntryEvent1`：最底层基础（如 `EntryEvent1_InitStartBase`）
  - `EntryEvent2`：中间层
  - `EntryEvent3`：客户端具体初始化（`EntryEvent3_InitClient` 挂 `GlobalComponent`、`ResourcesLoaderComponent`、`PlayerComponent`、`CurrentScenesComponent`、`YIUIMgrComponent`）

**加新的启动逻辑，正确做法是订阅 EntryEvent，而不是改 `Entry.cs`。**

---

## 4. World 与 Singleton 体系

`World` 是全局单例容器（不是 ECS 的 World，注意别混）。

```csharp
public class World : IDisposable
{
    public static World Instance { get; }              // 懒加载
    private readonly Stack<Type> stack;                // 需要逆序 Dispose 的
    private readonly Dictionary<Type, ASingleton> singletons;

    public T AddSingleton<T>() where T : ASingleton, ISingletonAwake, new();
    public T AddSingleton<T, A>(A a) ...;              // 支持 0~3 个 Awake 参数
    public void AddSingleton(ASingleton singleton);
}
```

`Singleton<T>` 的关键设计：

```csharp
public abstract class Singleton<T> : ASingleton where T : Singleton<T>
{
    [StaticField] private static T instance;
    [StaticField] public static T Instance { get; private set; }

    internal override void Register() => Instance = (T)this;   // AddSingleton 时回填
    public override void Dispose() { ...; Instance = null; }
}
```

要点：

1. `Instance` 是 `[StaticField]` 标记的静态字段——分析器要求所有静态字段显式标记，方便审计热重载风险。
2. **`AddSingleton` 会覆盖旧的 `Instance`**，这正是 `Reload()` 能替换 `CodeTypes`、`EventSystem`、`MessageDispatcher` 等单例的原因。
3. `ISingletonReverseDispose`：标记后进 `stack`，`World.Dispose()` 时逆序释放（`FiberManager` 就是这个，必须先于其他单例释放）。
4. `[CodeProcess]` 特性标记的单例会在 `CodeTypes.CodeProcess()` 里被自动创建，**这是"热更后需要重建的单例"的标准做法**。

当前主要的 `[CodeProcess]` 单例：

| 单例 | 作用 |
| --- | --- |
| `EventSystem` | `[Event]` / `[Invoke]` 的注册与分发 |
| `EntitySystemSingleton` | `[EntitySystem]` 的注册与生命周期分发 |
| `MessageDispatcher` | `[MessageHandler]` 的注册与 Actor 消息分发 |
| `YIUIEventComponent` | YIUI 定向 UI 事件（见 YIUI 文档） |

非 `[CodeProcess]` 的全局单例（不随热更重建）：`Options`、`Logger`、`TimeInfo`、`FiberManager`、`ObjectPool`、`IdGenerater`、`OpcodeType`、`MessageQueue`、`SceneTypeSingleton`、`CodeTypes`（这个特殊，是显式 AddSingleton 重建的）。

---

## 5. CodeTypes：反射索引

```csharp
public class CodeTypes : Singleton<CodeTypes>, ISingletonAwake<Assembly[]>
{
    private readonly Dictionary<string, Type> allTypes;             // 全名 → Type
    private readonly UnOrderMultiMapSet<Type, Type> types;          // 特性类型 → 标记了它的所有类型

    public void Awake(Assembly[] assemblies)
    {
        foreach ((string fullName, Type type) in AssemblyHelper.GetAssemblyTypes(assemblies))
        {
            this.allTypes[fullName] = type;
            if (type.IsAbstract) continue;
            foreach (object o in type.GetCustomAttributes(typeof(BaseAttribute), true))
                this.types.Add(o.GetType(), type);   // ← 只索引 BaseAttribute 的派生特性
        }
    }

    public void CodeProcess()   // 创建所有 [CodeProcess] 单例
    {
        foreach (Type type in this.GetTypes(typeof(CodeProcessAttribute)))
        {
            object obj = Activator.CreateInstance(type);
            ((ISingletonAwake)obj).Awake();
            World.Instance.AddSingleton((ASingleton)obj);
        }
    }
}
```

**`BaseAttribute` 是整个框架的"可发现性"基石**。任何想被框架自动扫描到的特性，都必须继承 `BaseAttribute`：

`EventAttribute`、`InvokeAttribute`、`EntitySystemAttribute`、`MessageHandlerAttribute`、`CodeProcessAttribute`、`MessageAttribute`、`NumericWatcherAttribute`、`HttpHandlerAttribute`、`ConsoleHandlerAttribute`、`YIUIAttribute`、`YIUIEventAttribute`、`YIUIInvokeAttribute`、`YIUISingletonAttribute` ……

反射扫描只在 `CodeTypes.Awake` 里做一次，之后全是字典查询，运行期没有反射开销。

---

## 6. Fiber：ET 的并发模型

### 6.1 概念

**Fiber（纤程）= 一个逻辑线程 = 一棵 Entity 树 = 一个 Scene 根**。

```csharp
public class Fiber : IDisposable
{
    [StaticField][ThreadStatic] public static Fiber Instance;  // 当前线程正在跑的 Fiber

    public int Id;                       // 纤程 id
    public int Zone;                     // 区服
    public int Process => Options.Instance.Process;
    public Address Address => new(Process, Id);

    public Scene Root { get; }                                  // 这个纤程的根 Scene
    public EntitySystem EntitySystem { get; }                   // 帧事件队列（Update/LateUpdate）
    public Mailboxes Mailboxes { get; }                         // Actor 邮箱表
    public ThreadSynchronizationContext ThreadSynchronizationContext { get; }
    public ILog Log { get; }                                    // 带 fiber/process/scene 前缀的日志

    internal void Update()     => EntitySystem.Publish(new UpdateEvent());
    internal void LateUpdate()
    {
        EntitySystem.Publish(new LateUpdateEvent());
        FrameFinishUpdate();                          // 唤醒 WaitFrameFinish
        ThreadSynchronizationContext.Update();        // 执行 Post 进来的回调
    }

    public async ETTask WaitFrameFinish();   // 等到本帧结束
}
```

要点：

- **每个 Fiber 内部是严格单线程的**，所以 Fiber 内不需要任何锁。
- `Fiber.Instance` 是 `[ThreadStatic]`，调度器在切换 Fiber 前会设置它，所以任意代码都能拿到"我在哪个纤程"。
- **不允许直接持有别的 Fiber 的引用**（`FiberManager.Get` 是 `internal`），跨 Fiber 只能发消息。

### 6.2 FiberManager 与调度器

```csharp
public enum SchedulerType { Main, Thread, ThreadPool }
```

| 调度器 | 说明 |
| --- | --- |
| `MainThreadScheduler` | 在 Unity 主线程 `Update`/`LateUpdate` 里轮询所有注册的 fiber |
| `ThreadScheduler` | 一个 fiber 独占一个线程（服务端重负载场景） |
| `ThreadPoolScheduler` | 多个 fiber 共享线程池 |

```csharp
#if (ENABLE_VIEW && UNITY_EDITOR) || UNITY_WEBGL
    // 开了 Entity 可视化调试 或 WebGL 时，全部退化为主线程调度
    schedulers[Thread] = schedulers[ThreadPool] = mainThreadScheduler;
#endif
```

`MainThreadScheduler.Update()` 的核心：

```csharp
foreach (fiberId in idQueue)
{
    Fiber.Instance = fiber;
    SynchronizationContext.SetSynchronizationContext(fiber.ThreadSynchronizationContext);
    fiber.Update();
}
// 调度完毕必须还原上下文，否则 Unity 的 async 回调会跑错上下文
SynchronizationContext.SetSynchronizationContext(this.threadSynchronizationContext);
```

**这段代码解释了为什么 ET 的 `await` 之后仍然在同一个 Fiber、同一个线程上继续执行**：`SynchronizationContext` 被切成了 Fiber 私有的。

### 6.3 创建 Fiber

```csharp
public async ETTask<int> Create(SchedulerType schedulerType, int fiberId, int zone, int sceneType, string name)
{
    Fiber fiber = new(fiberId, zone, sceneType, name);
    this.fibers.TryAdd(fiberId, fiber);
    this.schedulers[(int)schedulerType].Add(fiberId);

    fiber.ThreadSynchronizationContext.Post(() => Action().NoContext());

    async ETTask Action()
    {
        // 按 SceneType 分发 FiberInit，必须在该 Fiber 自己的线程里执行
        await EventSystem.Instance.Invoke<FiberInit, ETTask>(sceneType, new FiberInit { Fiber = fiber });
        tcs.SetResult(true);
    }
    await tcs.Task;
    return fiberId;
}
```

初始化通过 `Invoke(sceneType)` 分发，所以每种 Scene 类型都写一个 `FiberInit_Xxx`：

`FiberInit_Main`、`FiberInit_Realm`、`FiberInit_Gate`、`FiberInit_NetInner`、`FiberInit_NetClient`、`FiberInit_Router`、`FiberInit_RouterManager`、`FiberInit_Location` ……

`idGenerator` 从 `10000000` 开始，**10000000 以下保留给 `StartSceneConfig` 配置的 fiber**（1 个区 1000 个纤程，可配 10000 个区）。

---

## 7. Scene 与 SceneType

### 7.1 `IScene` / `Scene`

```csharp
public interface IScene
{
    Fiber Fiber { get; set; }
    int SceneType { get; set; }
}

[EnableMethod]
[ChildOf]
public class Scene : Entity, IScene
{
    public Fiber Fiber { get; set; }
    public string Name { get; }
    public int SceneType { get; set; }
}
```

- **ET 的 `Scene` 是数据树中的逻辑场景节点，不是 `UnityEngine.SceneManagement.Scene`**。代码里同时涉及两者时务必命名区分（`etScene` / `unityScene`）。
- 任何 `Entity` 都可以实现 `IScene` 变成一个"子场景"，`CoroutineLockComponent` 就是这么做的（它是 `Entity, IAwake, IScene, IUpdate`）。
- `Entity.IScene` 一旦被赋值就会：分配 `InstanceId` → `IsRegister = true` → 注册到 `Fiber.EntitySystem` → 递归给 children/components 设置 → 触发 `Deserialize`。

常用扩展（`EntityHelper`）：

```csharp
entity.Scene()      // IScene as Scene
entity.Root()       // entity.IScene.Fiber.Root  ← 当前纤程的根 Scene
entity.Fiber()      // entity.IScene.Fiber
entity.Zone()       // Fiber.Zone
```

### 7.2 SceneType 与 PackageType

```csharp
[UniqueId]
public static partial class PackageType { public const int Core = 1; }

[UniqueId]
public static partial class SceneType
{
    public const int All      = 0;                        // 0 = 通配
    public const int Main     = PackageType.Core * 1000 + 1;
    public const int NetInner = PackageType.Core * 1000 + 2;
    public const int NetClient= PackageType.Core * 1000 + 3;
}
```

设计要点：

- `SceneType` 是 `static partial class` + `const int`，各个包用 `partial` 各自扩展（`cn.etetet.login` 加 `Realm`/`Gate`，`cn.etetet.statesync` 加 `StateSync` …）
- 用 `PackageType * 1000 + n` 编号，避免不同包之间冲突
- `[UniqueId]` 让分析器检查 **const 值全局唯一**（ET0011 区间 / ET0012 重复）
- `SceneTypeSingleton` 用反射把这些字段做成 `int ↔ string` 双向映射，`Options.SceneName` 就是靠它转成 int

**`SceneTypeSingleton.IsSame(a, b)` 是整个事件/消息过滤的核心规则**：

```csharp
public static bool IsSame(int a, int b) => a == b || a == 0 || b == 0;
```

即：`SceneType.All (0)` 是通配符，标了 0 的 handler 在所有场景都生效。

---

## 8. Entity：树状数据模型（核心）

`Packages/cn.etetet.core/Scripts/Core/Share/Entity/Entity.cs`（约 990 行，值得完整读一遍）

### 8.1 身份与状态

```csharp
[Flags]
public enum EntityStatus : byte
{
    None = 0,
    IsFromPool           = 1,       // 来自对象池
    IsRegister           = 1 << 1,  // 已挂到数据树上（会注册 System 队列 / 创建调试 ViewGO）
    IsComponent          = 1 << 2,  // 是 Component 而非 Child
    IsNew                = 1 << 3,  // 新建的（区别于反序列化出来的）
    IsSerilizeWithParent = 1 << 4,  // 随父一起序列化
}
```

两个 Id，含义完全不同：

| 字段 | 生成 | 语义 |
| --- | --- | --- |
| `Id` | `IdGenerater.GenerateId()`（`AddChild`）或**继承父的 Id**（`AddComponent`） | 业务身份，会存库，会跨进程传 |
| `InstanceId` | `IdGenerater.GenerateInstanceId()`，挂树时分配，`Dispose` 时清 0 | 运行时唯一实例标识，用于校验对象是否已释放 |

```csharp
public bool IsDisposed => this.InstanceId == 0;
```

> `AddComponent<T>()` 内部是 `AddComponentWithId<T>(this.Id)`——**组件默认和宿主同 Id**。这就是为什么 `Unit` 和它的 `MoveComponent` Id 相同。

### 8.2 两种关系

```csharp
protected ChildrenCollection   children;    // key = child.Id
protected ComponentsCollection components;  // key = GetComponentLongHashCode(type) = type.TypeHandle
```

| | Child | Component |
| --- | --- | --- |
| 索引 | 按 `Id`（long） | 按**类型**（type handle 的 long） |
| 数量 | 同类型可有多个 | 同类型只能有一个（重复 Add 抛异常） |
| 取用 | `GetChild<T>(id)` | `GetComponent<T>()` |
| 语义 | 结构上的下级对象 | 挂在实体上的能力/表现 |
| 例子 | `Grid → Slot`、`Scene → Unit` | `Unit → MoveComponent`、`Puzzle → PuzzleView` |
| 标记 | `[ChildOf(typeof(Parent))]` | `[ComponentOf(typeof(Parent))]` |

**设计选择的判断标准（按优先级）**：

1. 它是不是父对象**组成结构**的一部分？→ Child
2. 它是不是一种**可插拔能力/表现**？→ Component
3. 需要同类型多实例吗？→ 必须 Child

分析器会检查：`AddChild<T>` 的 T 必须标了 `[ChildOf]` 且父类型匹配（ET0001）；`AddComponent<T>` 同理（ET0007）；同时标 Component 和 Child 报错（ET0028）。

### 8.3 Parent 设置的隐含规则

```csharp
public Entity Parent
{
    protected set
    {
        if (value == null)     throw ...;   // 不能置 null
        if (value == this)     throw ...;   // 不能自己当自己的父
        if (value.IScene == null) throw ...; // 父必须已经在数据树上

        if (this.parent != null) this.parent.RemoveChildNoDispose(this);  // 换父
        this.parent = value;
        this.IsComponent = false;
        this.parent.AddToChildren(this);

        if (this is IScene scene) { scene.Fiber = parent.iScene.Fiber; this.IScene = scene; }
        else                       { this.IScene = this.parent.iScene; }
    }
}
```

三条硬规则：

1. **Parent 可以改，但不能设为 null**——想脱离树只能 `Dispose`
2. **父必须已在树上**（`IScene != null`），所以创建顺序必须自顶向下
3. 自己实现 `IScene` 的实体会成为新的场景根，其子树的 `IScene` 指向自己

### 8.4 创建 API 全览

```csharp
// Component：Id 继承宿主
AddComponent<K>(bool isFromPool = false)                        // 0~5 个 Awake 参数
AddComponent<K, P1>(P1 p1, ...)
AddComponentWithId<K>(long id, ...)                             // 指定 Id
AddComponent(Type type, bool isFromPool = false)                // 运行时类型（YIUI 用这个）
AddComponent(Entity component)                                  // 挂一个已有实体

// Child：Id 自动生成
AddChild<T>(bool isFromPool = false)                            // 0~5 个 Awake 参数
AddChild<T, A>(A a, ...)
AddChildWithId<T>(long id, ...)                                 // 指定 Id
AddChild(Entity entity)                                         // 挂一个已有实体

// 查询 / 移除
GetComponent<K>() / GetComponent(Type) / RemoveComponent<K>() / RemoveComponent(Type)
GetChild<K>(long id) / RemoveChild(long id)
GetParent<T>()
ComponentsCount() / ChildrenCount()
```

**创建顺序（关键）**：

```csharp
Entity component = Create(type, isFromPool);   // 从池取 / new，标 IsNew
component.Id = ...;
component.ComponentParent = this;              // ← 这一步挂树，分配 InstanceId，注册 System 队列
EntitySystemSingleton.Instance.Awake(component, p1, ...);   // ← 最后才 Awake
```

所以 **`Awake` 里已经能拿到 `Parent` / `IScene` / `Fiber`**，这是 ET 和 Unity `Awake` 语义的重要差别。

### 8.5 Dispose

```csharp
public override void Dispose()
{
    if (this.IsDisposed) return;

    this.IsRegister = false;
    this.InstanceId = 0;                      // ← 立刻标记为已释放

    foreach (var child in children.Values) child.Dispose();      // 递归
    foreach (var kv in components)          kv.Value.Dispose();

    if (this is IDestroy) EntitySystemSingleton.Instance.Destroy(this);   // 触发 Destroy

    this.iScene = null;
    parent?.RemoveComponentNoDispose(this) / RemoveChildNoDispose(this);
    this.parent = null;

    base.Dispose();
    this.status = EntityStatus.None;          // 状态清空（保留 IsFromPool）
    ObjectPool.Recycle(this);                 // ← 回池，对象会被复用！
}
```

**这带来 ET 最大的一个坑：对象跨 `await` 后可能已被释放、复用或迁移。**

```csharp
// ❌ 危险
await someTask;
self.DoSomething();      // self 可能已经 Dispose 甚至被复用成了别的实体

// ✅ 正确：用 EntityRef 兜住
EntityRef<Unit> unitRef = unit;
await someTask;
unit = unitRef;          // 隐式转换，实体已释放时返回 null
if (unit == null) return;
```

### 8.6 EntityRef / EntityWeakRef

```csharp
public struct EntityRef<T> where T : Entity
{
    private readonly long instanceId;
    private T entity;

    public T Entity
    {
        get
        {
            if (this.entity == null) return null;
            if (this.entity.InstanceId != this.instanceId)
            {
                this.entity = null;      // instanceId 变了 = 原实体已释放/被复用 → 解引用便于 GC
            }
            return this.entity;
        }
    }

    public static implicit operator EntityRef<T>(T t);   // 双向隐式转换
    public static implicit operator T(EntityRef<T> v);
}
```

- **分析器强制：Entity 类内部禁止声明 Entity 类型字段，必须用 `EntityRef<T>`**（ET0020）
- `EntityWeakRef<T>` 用 `WeakReference<T>`，避免"实体 Dispose 了但被别人强引用导致无法 GC"
- `GameObjectEntityRef`（loader 包）是 Unity 侧的桥：挂在 GameObject 上，内部就是 `EntityRef<Entity>`，用于 `GameObject → Entity` 反查（如点击命中）

---

## 9. EntitySystem：逻辑派发

### 9.1 三层结构，别混淆

| 名字 | 位置 | 是什么 |
| --- | --- | --- |
| `EntitySystemSingleton` | `Core/Share/Entity/` | **全局单例**，持有所有 System 实例的索引（`TypeSystems`），负责 Awake/Destroy/Serialize/Deserialize 派发 |
| `EntitySystem` | `Core/Share/Fiber/` | **每个 Fiber 一个**，持有 `Dictionary<Type, Queue<EntityRef<Entity>>>`，负责 Update/LateUpdate 这类**帧事件**的队列派发 |
| `XxxComponentSystem` | 业务代码 | 你写的 `static partial class`，里面是扩展方法 |

### 9.2 System 的注册

```csharp
[CodeProcess]
public class EntitySystemSingleton : Singleton<EntitySystemSingleton>, ISingletonAwake
{
    public TypeSystems TypeSystems { get; private set; }

    public void Awake()
    {
        foreach (Type type in CodeTypes.Instance.GetTypes(typeof(EntitySystemAttribute)))
        {
            SystemObject obj = (SystemObject)Activator.CreateInstance(type);
            if (obj is ISystemType iSystemType)
            {
                var oneTypeSystems = TypeSystems.GetOrCreateOneTypeSystems(iSystemType.Type());
                oneTypeSystems.Map.Add(iSystemType.SystemType(), obj);
                if (iSystemType is IClassEventSystem)
                    oneTypeSystems.ClassType.Add(iSystemType.SystemType());  // 需要入队的帧事件
            }
        }
    }
}
```

`ISystemType` 两个方法定位一条 System：

- `Type()`：作用于哪个 Entity 类型
- `SystemType()`：属于哪种生命周期（`IAwakeSystem` / `IDestroySystem` / `AClassEventSystem<UpdateEvent>` / …）

### 9.3 生命周期接口全表

| 标记接口（打在 Entity 上） | System 基类 | 触发时机 |
| --- | --- | --- |
| `IAwake` / `IAwake<A>` … `IAwake<A,B,C,D,E>` | `AwakeSystem<T,…>` | `AddComponent`/`AddChild` 挂树之后 |
| `IDestroy` | `DestroySystem<T>` | `Dispose()` 中，children/components 释放之后 |
| `IUpdate` | `UpdateSystem<T>` | 每帧 `Fiber.Update()` |
| `ILateUpdate` | `LateUpdateSystem<T>` | 每帧 `Fiber.LateUpdate()` |
| `ISerialize` | `SerializeSystem<T>` | `BeginInit()`，序列化前把运行时数据落回可序列化字段 |
| `IDeserialize` | `DeserializeSystem<T>` | `IScene` 赋值时（非 IsNew），反序列化后恢复派生数据 |
| `IGetComponentSys` | `GetComponentSysSystem<T>` | 每次 `GetComponent` 时，用于延迟创建组件 |
| `IClassEvent<T>` | `ClassEventSystem<E,T>` | 自定义帧级广播事件的底座 |
| `IDynamicEvent<A>`（YIUI 扩展） | `DynamicEventSystem<T,A>` | 异步动态事件，见 9.6 |

`IUpdate` 其实就是 `IClassEvent<UpdateEvent>` 的别名：

```csharp
public struct UpdateEvent { }
public interface IUpdate : IClassEvent<UpdateEvent> { }

[EntitySystem]
public abstract class UpdateSystem<T> : ClassEventSystem<T, UpdateEvent> where T : Entity, IUpdate
{
    protected override void Handle(Entity e, UpdateEvent t) => this.Update((T)e);
    protected abstract void Update(T self);
}
```

### 9.4 帧事件的队列派发

```csharp
// Fiber 级 EntitySystem
public virtual void RegisterSystem(Entity component)
{
    var oneTypeSystems = EntitySystemSingleton.Instance.TypeSystems.GetOneTypeSystems(component.GetType());
    foreach (Type queueType in oneTypeSystems.ClassType)
        this.GetQueue(queueType).Enqueue(component);     // 只有 IClassEvent 类才入队
}

public void Publish<T>(T t) where T : struct
{
    Queue<EntityRef<Entity>> queue = this.GetQueue(typeof(AClassEventSystem<T>));
    int count = queue.Count;
    while (count-- > 0)
    {
        Entity component = queue.Dequeue();
        if (component == null || component.IsDisposed) continue;   // 顺带清理死对象
        queue.Enqueue(component);                                   // 活的重新入队
        foreach (AClassEventSystem<T> sys in systems) sys.Run(component, t);
    }
}
```

这是一个**自清理的环形队列**：

- 用 `EntityRef` 存，实体 Dispose 后自动变 null，出队时被丢弃
- `count` 先取快照，所以本帧新入队的对象下一帧才执行
- **实体一旦挂树（`IsRegister = true`）就自动进队列，不需要手动注册/注销**

### 9.5 写法：`[EntitySystemOf]` + `[EntitySystem]`

标准写法（源生成器会自动补出 `AwakeSystem<T>` 之类的样板类）：

```csharp
[EntitySystemOf(typeof(TimerComponent))]
[FriendOf(typeof(TimerComponent))]          // 需要访问 TimerComponent 的字段时必须加
public static partial class TimerComponentSystem
{
    [EntitySystem]
    private static void Awake(this TimerComponent self) { }

    [EntitySystem]
    private static void Update(this TimerComponent self) { ... }

    // 普通扩展方法（不需要 [EntitySystem]）
    public static async ETTask WaitAsync(this TimerComponent self, long time) { ... }
}
```

约束（分析器强制）：

- `[EntitySystem]` 方法必须在标了 `[EntitySystemOf]` 的 **static partial class** 里（ET0025 / ET1001）
- Entity 类里不能写方法（除非标 `[EnableMethod]`）（ET0006）
- 跨类访问 Entity 的字段需要 `[FriendOf]`（ET0002）
- Entity 里少了生命周期函数会提示（ET0024，带 CodeFix 一键生成）

### 9.6 DynamicEvent（YIUI 扩展的异步实体事件）

`cn.etetet.yiuiframework/Scripts/Core/Share/Event/`：

```csharp
public interface IDynamicEvent<A> : IClassEvent<A> where A : struct { }

public abstract class DynamicEventSystem<T, A> : ClassEventSystem<T, A>, IDynamicEventSystem<A>
{
    protected abstract ETTask DynamicEvent(T self, A message);
}

// 用法
await entity.DynamicEvent(new SomeEventStruct());          // 发到任意场景
await entity.DynamicEvent(scene, new SomeEventStruct());   // 发到指定场景
```

它填补了原生 `IClassEvent` 的空白：**同步 + 只在本 Fiber 内 + 可按 SceneType 过滤 + 支持 await**。和 `EventSystem.Publish` 的区别是：`Publish` 是「注册的 handler 类」在响应，`DynamicEvent` 是「实体自己」在响应。

---

## 10. EventSystem：Publish 与 Invoke

```csharp
[CodeProcess]
public partial class EventSystem : Singleton<EventSystem>, ISingletonAwake
{
    private readonly Dictionary<Type, List<EventInfo>> allEvents;              // [Event]
    private readonly Dictionary<Type, Dictionary<long, object>> allInvokers;   // [Invoke]
}
```

### 10.1 Publish：广播（一对多，可以没人订阅）

```csharp
public void      Publish     <S, T>(S scene, T a) where S : class, IScene where T : struct;
public async ETTask PublishAsync<S, T>(S scene, T a) where S : class, IScene where T : struct;
```

- 事件体必须是 **`struct`**（避免 GC，也强制它是纯数据）
- 按 `SceneTypeSingleton.IsSame(scene.SceneType, eventInfo.SceneType)` 过滤
- `PublishAsync` 用 `ETTaskHelper.WaitAll` 等所有订阅者，`Publish` 直接 `.NoContext()` 丢出去

订阅写法：

```csharp
[Event(SceneType.StateSync)]              // SceneType.All 表示所有场景
public class EntryEvent3_InitClient : AEvent<Scene, EntryEvent3>
{
    protected override async ETTask Run(Scene root, EntryEvent3 args) { ... }
}
```

### 10.2 Invoke：强约束调用（一对一，没人响应就抛异常）

```csharp
public void Invoke<A>(long type, A args) where A : struct;
public T    Invoke<A, T>(long type, A args) where A : struct;
```

框架注释里写得很清楚：

> Invoke 类似函数，**必须有被调用方，否则异常**，调用者跟被调用者属于同一模块。
> 既然 Invoke 跟函数一样，为什么不直接用函数？因为有时候不方便直接调用——比如 Config 加载在客户端和服务端方式不一样，比如 TimerComponent 需要根据 Id 分发。
> **能用函数不要用 Invoke。**

`long type` 这个 key 是 Invoke 的精髓：**同一个参数结构体可以按 id 分发到不同实现**。典型用法：

| 场景 | key |
| --- | --- |
| `FiberInit` 分发 | `SceneType` |
| `TimerCallback` 分发 | `TimerInvokeType` |
| `MailBoxInvoker` 分发 | `MailBoxType` |
| `LogInvoker` 创建日志器 | 无 key（0） |

```csharp
[Invoke(TimerCoreInvokeType.CoroutineTimeout)]
public class WaitCoroutineLockTimer : ATimer<WaitCoroutineLock>
{
    protected override void Run(WaitCoroutineLock waitCoroutineLock) { ... }
}
```

### 10.3 三种"事件"的取舍

| 机制 | 语义 | 订阅方 | 是否可无人响应 | 典型场景 |
| --- | --- | --- | --- | --- |
| `EventSystem.Publish` | 广播 | `[Event]` 标记的 `AEvent` 类 | ✅ 可以 | 跨模块解耦（任务系统听道具使用） |
| `EventSystem.Invoke` | 强约束调用 | `[Invoke(key)]` 标记的 `AInvokeHandler` | ❌ 抛异常 | 同模块内的策略分发 |
| `EntitySystem.Publish` / `DynamicEvent` | 实体帧事件 | 实体自身实现接口 | ✅ 可以 | Update、实体级广播 |

**过度拆事件是 ET 项目最常见的坏味道**。同一个生命周期、同一业务阶段、同一初始化流程里的顺序逻辑，应该收敛到一个 handler 里按顺序写；只有订阅方属于不同模块边界、可独立开关、需要广播语义时，才拆成多个事件注册。

---

## 11. ETTask：异步模型

`Core/Share/ETTask/`：`ETTask`、`ETTask<T>`、`ETVoid`、`ETAsyncTaskMethodBuilder`、`ETCancellationToken`、`ETTaskHelper`、`StateMachineWrap`

### 11.1 为什么不用 `Task`

- `Task` 会走线程池 / `SynchronizationContext`，ET 要的是"同 Fiber 同线程继续执行"
- `Task` 有分配、有状态机开销、异常处理语义不合适
- ET 需要一个**能挂载上下文（`ETCancellationToken`）沿着 await 链向下传播**的东西

```csharp
[AsyncMethodBuilder(typeof(ETAsyncTaskMethodBuilder))]
public class ETTask : ICriticalNotifyCompletion, IETTask
{
    public static ETTask CompletedTask { get; }
    public static ETTask Create(bool fromPool = false);
    public static Action<Exception> ExceptionHandler;     // 全局异常处理，Init.cs 里挂到 Log.Error
}
```

### 11.2 关键写法约束

```csharp
// 在同步方法里调异步：必须显式 .NoContext() 或 .Coroutine()
someAsyncMethod().NoContext();

// 在异步方法里：必须 await 或 .NoContext()
await someAsyncMethod();
```

分析器 ET0008 / ET0009 会强制这一点——**目的是消除"忘记 await 导致异常被吞"**。

另外 ET0021 禁止 `async void`（必须是 `ETTask` / `ETTask<T>`），ET0016~ET0019 一整组规则约束 `ETCancellationToken` 的传递：

- 带 `ETCancellationToken` 参数的异步方法，每个 `await` 之后必须判断 `cancelToken.IsCancel()`
- `await` 时必须把同一个 token 传下去
- 参数不许有默认值、不许传 null

### 11.3 对象池的警告

```csharp
/// 请不要随便使用 ETTask 的对象池，除非你完全搞懂了 ETTask!!!
/// 假如开启了池，await 之后不能再操作 ETTask，否则可能操作到再次从池中分配出来的 ETTask
/// SetResult 的时候请先将 tcs 置空，避免多次对同一个 ETTask SetResult
public static ETTask Create(bool fromPool = false)
```

框架内部（Timer、CoroutineLock、ObjectWait、RpcInfo）都用 `Create(true)`，但业务代码一般不需要自己 `Create`。

### 11.4 上下文传递

```csharp
public enum TaskType : byte { Common, WithContext, ContextTask }

// 沿 await 链向上找当前的 ETCancellationToken
ETCancellationToken token = await ETTaskHelper.GetContextAsync<ETCancellationToken>();
```

`TimerComponentSystem.WaitAsync` 和 `ObjectWaitSystem.Wait<T>` 都用它来注册取消回调，这样父协程取消时能连带唤醒所有子等待。

### 11.5 组合工具

```csharp
await ETTaskHelper.WaitAll(List<ETTask> / ETTask[]);   // 全部完成
await ETTaskHelper.WaitAny(List<ETTask> / ETTask[]);   // 任一完成
await fiber.WaitFrameFinish();                          // 等到本帧 LateUpdate 结束
```

---

## 12. TimerComponent：计时器

`[ComponentOf(typeof(Scene))] TimerComponent : Entity, IAwake, IUpdate`

### 12.1 数据结构

```csharp
public readonly MultiMap<long, long> timeId;                   // 到期时间 → timerId 列表（有序）
public readonly Dictionary<long, TimerAction> timerActions;    // timerId → 具体动作
public long minTime = long.MaxValue;                           // 缓存最小到期时间，避免每帧遍历
```

```csharp
public enum TimerClass { None, OnceTimer, OnceWaitTimer, RepeatedTimer }

public struct TimerAction
{
    public TimerClass TimerClass;
    public int        Type;        // Invoke 的 key（TimerInvokeType）
    public object     Object;      // 回调参数 或 ETTask
    public long       StartTime;
    public long       Time;
}
```

### 12.2 Update 逻辑

```csharp
long timeNow = TimeInfo.Instance.ServerFrameTime();
if (timeNow < self.minTime) return;               // 快速跳过

// 1. 收集所有到期的时间点
foreach (var kv in self.timeId) { if (kv.Key > timeNow) { minTime = kv.Key; break; } timeOutTime.Enqueue(kv.Key); }
// 2. 展开成 timerId
// 3. 逐个 Run
```

注意用的是 **`ServerFrameTime`**（= `FrameTime + ServerMinusClientTime`），所以计时器是"服务器时间"语义，Ping 校时会影响它。

### 12.3 两类 API

**回调式（可热更，逻辑不连贯）**：

```csharp
// 定义 Invoke key
public static partial class TimerInvokeType { public const int MoveTimer = ...; }

[Invoke(TimerInvokeType.MoveTimer)]
public class MoveTimer : ATimer<MoveComponent>
{
    protected override void Run(MoveComponent self) { ... }
}

long timerId = timer.NewOnceTimer(tillTime, TimerInvokeType.MoveTimer, moveComponent);
long timerId = timer.NewRepeatedTimer(1000, TimerInvokeType.XXX, args);   // 必须 ≥ 100ms
long timerId = timer.NewFrameTimer(TimerInvokeType.XXX, args);            // 每帧（服务端退化成 100ms）
timer.Remove(ref timerId);                                                // 会把 id 置 0
```

**await 式（逻辑连贯，不能热更这段代码）**：

```csharp
await timer.WaitAsync(1000);          // 等 1 秒
await timer.WaitTillAsync(tillTime);  // 等到某个绝对时间
await timer.WaitFrameAsync();         // 等一帧
```

框架注释里的取舍建议：

> 用 `NewOnceTimer` 的优点是可以热更，缺点是回调式写法逻辑不连贯。`WaitTillAsync` 不能热更，优点是逻辑连贯。
> **等待时间短且逻辑需要连贯的建议 `WaitTillAsync`；等待时间长、不需要逻辑连贯的建议 `NewOnceTimer`。**

`WaitAsync` 内部会向 `ETCancellationToken` 注册 `CancelAction`，父协程取消时立即唤醒。

---

## 13. CoroutineLock：协程锁

解决的问题：**单线程也需要"逻辑互斥"**——因为 `await` 会让出执行权，两段异步逻辑可能交错访问同一份数据。

### 13.1 四层结构

```
CoroutineLockComponent      [ComponentOf(Scene)]  IScene + IUpdate
  └─ CoroutineLockQueueType [ChildOf]  按 lockType 分组（Id = coroutineLockType）
       └─ CoroutineLockQueue[ChildOf]  按 key 分组（Id = key）
            └─ CoroutineLock[ChildOf]  一个具体的锁实例
```

### 13.2 用法

```csharp
public static partial class CoroutineLockType
{
    public const int Mailbox = PackageType.Core * 1000 + 1;
    // 各包 partial 扩展：YIUIPanel、YIUILoad、Location、DB ...
}

using (await root.GetComponent<CoroutineLockComponent>().Wait(CoroutineLockType.XXX, key))
{
    // 这段区间内，同一个 (type, key) 的其他协程会排队等待
}
// using 结束 → CoroutineLock.Dispose() → 通知队列里下一个
```

要点：

- 默认超时 **60000ms**，超时会 `SetException`（`WaitCoroutineLockTimer` 通过 `[Invoke(TimerCoreInvokeType.CoroutineTimeout)]` 触发）
- 释放不是立刻执行下一个，而是 `RunNextCoroutine` 丢进 `nextFrameRun` 队列，在 `Update` 里处理——避免递归调用栈爆炸
- 同一队列一帧处理超过 100 个会打 Warning
- `CoroutineLockComponent` 自己实现了 `IScene`，是一个独立子场景

---

## 14. ObjectWait：等待某个事件

```csharp
[ComponentOf] public class ObjectWait : Entity, IAwake, IDestroy
{
    public Dictionary<Type, object> tcss;
}

public static class WaitTypeError { public const int Success=0, Destroy=1, Cancel=2, Timeout=3; }

public interface IWaitType { int Error { get; set; } }
```

用法：

```csharp
// 定义等待类型
public struct Wait_UnitLoginFinish : IWaitType { public int Error { get; set; } }

// 等待方
var result = await unit.GetComponent<ObjectWait>().Wait<Wait_UnitLoginFinish>();
if (result.Error != WaitTypeError.Success) return;

// 通知方
unit.GetComponent<ObjectWait>().Notify(new Wait_UnitLoginFinish());
```

三条自动退出路径：

1. `Notify` → `Error = Success`
2. 组件 `Destroy` → 所有等待者 `Error = Destroy`
3. `ETCancellationToken` 取消 → `Error = Cancel`

**这是 ET 处理"等一个不确定何时发生的业务事件"的标准方式**，比自己存回调安全得多。YIUI 的 `HashWait` 是同一个思路的按 key 版本。

---

## 15. ObjectPool 与内存策略

```csharp
public class ObjectPool : Singleton<ObjectPool>, ISingletonAwake
{
    private ConcurrentDictionary<Type, Pool> objPool;

    public static T      Fetch<T>(bool isFromPool = true) where T : class, IPool;
    public static object Fetch(Type type, bool isFromPool = true);
    public static void   Recycle(object obj);
}
```

内部 `Pool` 是**无锁线程安全池**：

- 一个 `FastItem` 字段做快速路径（`Interlocked.CompareExchange`）
- 溢出走 `ConcurrentQueue<object>`
- 每种类型上限 1000

配合的容器（都实现 `IPool`，用完 `Dispose` 回池）：

```csharp
using ListComponent<T>     list = ListComponent<T>.Create();
using HashSetComponent<T>  set  = HashSetComponent<T>.Create();
using DictionaryComponent<K,V> dic = DictionaryComponent<K,V>.Create();   // YIUI 扩展
```

自定义集合：`MultiMap`、`MultiMapSet`、`UnOrderMultiMap`、`UnOrderMultiMapSet`、`MultiDictionary`、`DoubleMap`、`SortedDictionary`、`SortedSet`、`ChildrenCollection`、`ComponentsCollection`。

`Entity.Dispose()` 末尾一定会 `ObjectPool.Recycle(this)`，所以**所有 Entity 都是复用的**。这也是为什么 `Awake` 里必须把字段全部重置（比如 `ObjectWaitSystem.Awake` 里的 `self.tcss.Clear()`）。

---

## 16. Id 生成与时间

### 16.1 IdGenerater

```csharp
// Id：业务身份，会落库、会跨进程
public struct IdStruct        // 14bit Process | 30bit Time(秒，2022纪元) | 20bit Value
// InstanceId：运行时实例标识
public struct InstanceIdStruct// 32bit Time | 32bit Value
```

- `GenerateId()` 加锁自增（20bit ≈ 100 万/秒）
- `GenerateInstanceId()` 用 `Interlocked.Add`，无锁
- 纪元设为 2022-01-01，30bit 秒够用约 34 年
- `MaxZone = 1024`

### 16.2 TimeInfo

```csharp
public long FrameTime { get; private set; }           // 每帧刷新一次（Init.Update 调用）
public long ServerMinusClientTime { private get; set; } // Ping 消息设置，long 赋值原子

public long ClientNow()       => (DateTime.UtcNow.Ticks - dt1970.Ticks) / 10000;  // 线程安全
public long ServerNow()       => ClientNow() + ServerMinusClientTime;
public long ClientFrameTime() => FrameTime;
public long ServerFrameTime() => FrameTime + ServerMinusClientTime;
```

**规则**：逻辑里一律用 `FrameTime` 系列（同一帧内时间一致，可重现）；只有确实需要真实时间才用 `ClientNow/ServerNow`。

---

## 17. 序列化

ET 的序列化目标是：**一套结构同时适配配置、日志、数据库、网络消息**。

### 17.1 两套后端

| 后端 | 用途 | 入口 |
| --- | --- | --- |
| **MongoDB BSON** | 数据库、配置、Entity 树、调试输出 | `MongoHelper`、`MongoRegister` |
| **MemoryPack** | 网络消息（高性能二进制） | `MemoryPackHelper`、`MemoryPackRegister` |

`Entity` 类同时打了两套标记：

```csharp
[MemoryPackable(GenerateType.NoGenerate)]
public abstract partial class Entity : DisposeObject, IPool
{
    [MemoryPackIgnore][BsonIgnore] public long InstanceId { get; protected set; }
    [BsonIgnoreIfDefault][BsonDefaultValue(0L)][BsonElement][BsonId] public long Id { get; protected set; }
    [MemoryPackInclude][BsonElement][BsonIgnoreIfNull] protected ChildrenCollection   children;
    [MemoryPackInclude][BsonElement][BsonIgnoreIfNull] protected ComponentsCollection components;
}
```

配套自定义序列化器：`BsonChildrenCollectionSerializer`、`BsonComponentsCollectionSerializer`、`MemoryPackChildrenCollectionFormatter`、`MemoryPackComponentsCollectionFormatter`、`StructBsonSerialize`。

### 17.2 常用标记

```csharp
[BsonIgnore]               // 不序列化
[BsonElement]              // 显式序列化（private 字段需要）
[BsonIgnoreExtraElements]  // 反序列化时忽略多出来的字段（版本兼容）
[BsonIgnoreIfNull] / [BsonIgnoreIfDefault]
```

### 17.3 BeginInit / EndInit（`ISupportInitialize`）

```csharp
public override void BeginInit()   // 序列化前
{
    if (this.iScene == null) return;
    if (this is not ISerializeToEntity && !this.IsSerilizeWithParent) return;

    EntitySystemSingleton.Instance.Serialize(this);   // 触发 ISerialize
    foreach (component/child) entity.BeginInit();     // 递归
}
```

- `BeginInit`（序列化前）→ 触发 `ISerialize`：把运行时数据落回可序列化字段
- `EndInit`（反序列化后）→ 触发 `IDeserialize`：恢复派生数据、重建索引
- `ISerializeToEntity` 标记"这个实体要随树序列化"
- `MongoHelper` / `MemoryPackHelper` 已经处理了 `ISupportInitialize` 的调用

---

## 18. 网络与消息

### 18.1 传输层

```
AService (抽象)
 ├── KService  → KChannel  (KCP over UDP，含 Kcp.cs / ikcpc.cs 完整实现)
 └── TService  → TChannel  (TCP)
```

辅助：`Circularbuffer`（环形缓冲）、`PacketParser`（分包）、`MemoryBuffer`、`IPEndPointNonAlloc`（免 GC 的端点）、`NetServices`（服务集合，本工程当前禁用）。

### 18.2 消息定义与 Opcode

```csharp
public interface IMessage { }
public interface IRequest  : IMessage { int RpcId { get; set; } }
public interface IResponse : IMessage { int Error { get; set; } string Message { get; set; } int RpcId { get; set; } }
```

```csharp
[Message(LoginOuter.C2G_Ping)]      // MessageAttribute : BaseAttribute
[ResponseType(nameof(G2C_Ping))]
public partial class C2G_Ping : MessageObject, IRequest { ... }
```

`OpcodeType` 单例扫描 `[Message]`，建立：

- `DoubleMap<Type, ushort>`：类型 ↔ 消息号
- `Dictionary<Type, Type>`：Request 类型 → Response 类型

消息号分段由 `OpcodeRangeDefine` 定义，`proto2cs`（`cn.etetet.proto`）从 `.proto` 生成这些类。

### 18.3 Session：单条连接

```csharp
[ChildOf] public sealed class Session : Entity, IAwake<AService>, IDestroy
{
    public AService AService { get; set; }
    public int RpcId { get; set; }
    public readonly Dictionary<int, RpcInfo> requestCallbacks;   // RpcId → 等待中的请求
    public long LastRecvTime / LastSendTime;
}
```

配套组件：

- `NetComponent`：`[ComponentOf(Scene)]`，持有 `AService`，负责建连/收发
- `SessionIdleCheckerComponent`：空闲超时断线
- `SessionAcceptTimeoutComponent`：握手超时

消息处理：

```csharp
[MessageSessionHandler(SceneType.Gate)]
public class C2G_LoginGateHandler : MessageSessionHandler<C2G_LoginGate, G2C_LoginGate>
{
    protected override async ETTask Run(Session session, C2G_LoginGate request, G2C_LoginGate response) { ... }
}
```

### 18.4 Actor 模型（跨 Fiber / 跨进程）

**`ActorId` = 定位一个实体的全局地址**：

```csharp
public struct Address { public int Process; public int Fiber; }
public struct ActorId { public Address Address; public long InstanceId; }
// 字符串形式：process:fiber:instanceId
```

```csharp
public static ActorId GetActorId(this Entity self)
    => new(self.Fiber().Process, self.Fiber().Id, self.InstanceId);
```

**`MailBoxComponent` = 声明"我是一个 Actor"**：

```csharp
[ComponentOf] public class MailBoxComponent : Entity, IAwake<int>, IDestroy
{
    public long ParentInstanceId { get; set; }
    public int  MailBoxType { get; set; }
}

[EntitySystem] private static void Awake(this MailBoxComponent self, int mailBoxType)
{
    self.MailBoxType = mailBoxType;
    self.ParentInstanceId = self.Parent.InstanceId;
    self.Fiber().Mailboxes.Add(self);          // 注册到 Fiber 邮箱表
}

public static void Add(this MailBoxComponent self, Address fromAddress, MessageObject messageObject)
    => EventSystem.Instance.Invoke(self.MailBoxType, new MailBoxInvoker { ... });   // 按类型分发
```

MailBox 类型决定消息的处理策略：

| MailBoxType | Handler | 语义 |
| --- | --- | --- |
| `UnOrderedMessage` | `MailBoxType_UnOrderedMessageHandler` | 无序并发处理 |
| `OrderedMessage` | `MailBoxType_OrderedMessageHandler`（actorlocation 包） | 加协程锁串行处理 |
| `GateSession` | `MailBoxType_GateSessionHandler`（login 包） | 转发给客户端 Session |

**`MessageQueue` = 同进程跨 Fiber 的消息通道**：

```csharp
public class MessageQueue : Singleton<MessageQueue>, ISingletonAwake
{
    private readonly ConcurrentDictionary<int, ConcurrentQueue<MessageInfo>> messages;  // fiberId → 队列
    public bool Send(ActorId actorId, MessageObject messageObject);
    public void Fetch(int fiberId, int count, List<MessageInfo> list);
}
```

`ProcessInnerSender`（`[ComponentOf(Scene)] IUpdate`）每帧从 `MessageQueue` 拉自己的消息并派发；跨进程则由 `cn.etetet.netinner` 的 `ProcessOuterSender` 走网络。

**`MessageDispatcher` = Actor 消息的 handler 索引**：

```csharp
[CodeProcess] public class MessageDispatcher : Singleton<MessageDispatcher>, ISingletonAwake
{
    private readonly Dictionary<Type, List<MessageDispatcherInfo>> messageHandlers;  // 消息类型 → handler
    public async ETTask Handle(Entity entity, Address fromAddress, MessageObject message);
}
```

```csharp
[MessageHandler(SceneType.Map)]
public class Move_C2MHandler : MessageHandler<Unit, C2M_PathfindingResult>
{
    protected override async ETTask Run(Unit unit, C2M_PathfindingResult message) { ... }
}
```

### 18.5 Location：Actor 位置服务

`cn.etetet.actorlocation` 解决的问题：**Actor 会在不同 Fiber/进程之间迁移，发消息的人不知道它现在在哪**。

| 组件 | 作用 |
| --- | --- |
| `LocationComponent` | Location Fiber 上的注册表：`key → ActorId` |
| `LocationProxyComponent` | 其他 Fiber 上的客户端，负责 Add/Remove/Get/Lock/UnLock |
| `MessageLocationSender` | 缓存目标 ActorId，失效时重新查询 |
| `MessageLocationSenderOneType` | 按类型（Unit / GateSession / …）分组的 sender 池 |

Object Lock 机制保证实体迁移期间发过去的消息不丢：迁移时 `Lock`，消息进队列等待，迁移完 `UnLock` 后按序投递。

### 18.6 完整登录链路（`cn.etetet.login`）

```
Client
  └─ Main Fiber
       └─ ClientSenderComponent  →  创建 NetClient Fiber
            └─ NetClient Fiber
                 ├─ RouterAddressComponent  （HTTP 拉 router 列表）
                 ├─ RouterCheckComponent    （router 心跳/切换）
                 ├─ PingComponent           （校时 ServerMinusClientTime）
                 └─ NetComponent → Session  → Router → Gate
Server
  ├─ Realm Fiber : C2R_Login → 分配 Gate 地址 + LoginKey
  ├─ Gate  Fiber : C2G_LoginGate → 校验 key → 创建 Player
  └─ Router Fiber: 转发 + 换 IP 重连
```

Router 的存在意义：客户端切网（WiFi↔4G）时 IP 变了，但 Router 能保持到 Gate 的连接，客户端只需要重连 Router，不用重登。

---

## 19. 配置系统

### 19.1 原生 ET 配置

`ConfigLoader`（`Entry.StartAsync` 里 `await ...LoadAsync()`），把 Excel 导出的二进制反序列化成 `XxxConfigCategory` 单例。

`StartConfig` 包定义了服务端拓扑：

- `StartProcessConfig`：进程（machine + port）
- `StartSceneConfig`：场景/纤程（fiberId < 10000000 的那部分）

### 19.2 Luban（本工程使用）

| 包 | 内容 |
| --- | --- |
| `cn.etetet.yiuiluban` | Luban 运行时 + 加载入口 `LubanConfigLoader.cs` + `ILubanConfig` / `[LubanConfig]` |
| `cn.etetet.yiuilubangen` | **生成产物**：`CodeMode/Model/*/LubanGen` 是代码，`Assets/LubanGen/Config/Binary` 是二进制 |

流程：`Excel → ET/Excel/ExcelExporter → LubanGen 代码 + .bytes → LubanConfigLoader 运行时加载`

约定：

- Luban 配置类实现 `ILubanConfig`
- **不要手改 `LubanGen` 生成代码或导出的 `.bytes`**
- 配表不生效时：重跑 `ET/Excel/ExcelExporter` → 检查 `LubanGen` 和 `Binary` 产物 → 检查当前 `CodeMode`

---

## 20. 源生成器与分析器

`cn.etetet.sourcegenerator/DotNet~/ET.SourceGenerator/`

### 20.1 标记特性（`Runtime/*.cs`）

| 特性 | 作用 |
| --- | --- |
| `[ChildOf(typeof(Parent))]` | 声明这个 Entity 可以作为谁的 Child（不传参 = 任意父） |
| `[ComponentOf(typeof(Parent))]` | 声明这个 Entity 可以作为谁的 Component |
| `[FriendOf(typeof(Target))]` | 允许这个类访问 Target 的字段（可多次标注） |
| `[EntitySystemOf(typeof(Entity))]` | 标记 System 静态类，源生成器据此生成 `AwakeSystem<T>` 等样板 |
| `[EnableMethod]` | 例外：允许这个 Entity 类内部声明方法（`Scene` 用了） |
| `[EnableClass]` | 例外：允许在 Model/ModelView 程序集声明非 Entity 的普通类（`PanelInfo`、MonoBehaviour 桥接类用） |
| `[EnableAccessEntiyChild]` | 例外：允许该方法直接访问别人的 Children/Components（`YIUIFactory` 用） |
| `[StaticField]` | 声明这是有意为之的静态字段 |
| `[UniqueId(min, max)]` | 检查类内 `const int` 全局唯一 + 区间约束 |
| `[DisableNew]` | 禁止 `new` 这个类型（强制走工厂/池） |

### 20.2 源生成器

| 生成器 | 作用 |
| --- | --- |
| `ETSystemGenerator` | 根据 `[EntitySystemOf]` + `[EntitySystem]` 方法生成 `AwakeSystem<T>` / `UpdateSystem<T>` 等包装类 |
| `ETGetComponentGenerator` | 生成 `GetComponent` 的类型化快捷方法 |
| `ETEntitySerializeFormatterGenerator` | 为 Entity 生成 MemoryPack formatter |

**这就是为什么你只写 `[EntitySystem] private static void Awake(this XxxComponent self)` 就能工作**——那个继承 `AwakeSystem<XxxComponent>` 的类是编译期生成的。

### 20.3 分析器规则速查

| Id | 规则 |
| --- | --- |
| ET0001 | `AddChild<T>` 的 T 必须标 `[ChildOf]` 且父类型匹配 |
| ET0002 | 跨类访问 Entity 字段需要 `[FriendOf]` |
| ET0003 | Entity 类限制多层继承（必须直接继承 `Entity`） |
| ET0004 | **Hotfix 程序集禁止声明非 const 静态字段** |
| ET0005 | Hotfix 中的类声明约束 |
| ET0006 | Entity 类内禁止声明方法（除非 `[EnableMethod]`） |
| ET0007 | `AddComponent<T>` 的 T 必须标 `[ComponentOf]` 且父类型匹配 |
| ET0008 | 同步方法里调 ETTask 方法必须加 `.Coroutine()` |
| ET0009 | 异步方法里调 ETTask 方法必须 `await` 或 `.Coroutine()` |
| ET0010 | Entity 类禁止声明委托字段/属性 |
| ET0011/0012 | `[UniqueId]` 区间约束 / 值重复 |
| ET0013 | **静态类之间禁止循环依赖**（System/Helper 必须单向） |
| ET0014 | 禁止在 Entity 类中直接调用 Child/Component |
| ET0015 | 静态字段必须标 `[StaticField]` |
| ET0016~0019 | `ETCancellationToken` 的一整套传递与检查规则 |
| ET0020 | **Entity 类禁止声明 Entity 字段，必须用 `EntityRef<T>`** |
| ET0021 | 禁止 `async void` |
| ET0022 | Server 程序集禁止引用 `ET.Client` 命名空间 |
| ET0023 | `LSEntity`（帧同步）禁止浮点字段 |
| ET0024 | Entity 存在未生成的生命周期函数（带 CodeFix） |
| ET0025 | `[EntitySystem]` 只能在有 `[EntitySystemOf]` 的静态类中 |
| ET0026 | 实体相关函数内必须用 `Fiber` 日志（多纤程可追溯） |
| ET0027 | **Entity 类名 HashCode 禁止重复**（因为 Component 用 type handle 索引） |
| ET0028 | 禁止同时标记 Component 和 Child |
| ET0029 | Entity 禁止声明为泛型类 |
| ET0030 | 消息类禁止声明 Entity 字段 |
| ET0031 | `[DisableNew]` 类型禁止 `new` |
| ET0032 | **Model/ModelView 中声明非 Entity 的普通类必须加 `[EnableClass]`** |
| ET1001 | `[EntitySystem]` 方法必须在静态分部类中 |

**这套分析器是 ET 的"活文档"**。绝大多数"ET 该怎么写"的问题，答案就写在这些规则里。

---

## 21. 调试设施

| 设施 | 说明 |
| --- | --- |
| `ENABLE_VIEW` 宏 | 开启后每个 Entity 会在 Unity 场景里生成一个对应的 `GameObject`（`ViewGO` + `ComponentView`），可以在 Hierarchy 里直接看整棵 Entity 树 |
| `ComponentViewEditor` | Inspector 里展示 Entity 字段（`Editor/ComponentViewEditor/TypeDrawer`） |
| `Fiber.Log` | 每个 Fiber 有独立日志器，自动带 `process / fiber / sceneName` 前缀 |
| `LogRedirection` | 双击 Unity Console 日志跳到正确的源码行 |
| `ConsoleComponent` | 服务端控制台命令（`ReloadDll` / `ReloadConfig`） |
| `F6 / F7` | `ET/Loader/Compile` 编译热更 DLL / `ET/Loader/Reload` 热重载 |

> 注意 `ENABLE_VIEW` 打开时 `FiberManager` 会把所有调度器降级为主线程调度（因为 Unity API 不能跨线程调用）。

---

## 22. 典型模块示例（拿来对照学习）

### 22.1 Unit（`cn.etetet.unit`）

```
Unit          : Entity, IAwake<int>   ← 游戏内单位，Child of Scene
UnitComponent : Entity, IAwake        ← Unit 的容器，Component of Scene
UnitType      : 类型常量
UnitEventType : 单位相关事件
```

`Unit` 上再挂 `NumericComponent` / `MoveComponent` / `AIComponent` / `AOIEntity` / `MailBoxComponent`——这是 ET 组件化的标准范例。

### 22.2 Numeric（`cn.etetet.numeric`）

```csharp
[ComponentOf(typeof(Unit))]
public class NumericComponent : Entity, IAwake, ITransfer { ... }

[NumericWatcher(SceneType.All, NumericType.Hp)]
public class NumericWatcher_Hp_ShowUI : INumericWatcher { public void Run(Unit unit, ...) { ... } }
```

数值变化 → `NumericChangeEvent` → `NumericWatcherComponent` 分发给所有 `[NumericWatcher]`。**这是"数据变化驱动表现"的框架级范例**。

### 22.3 AOI（`cn.etetet.aoi`，服务端）

```
AOIManagerComponent  → Cell（九宫格）
AOIEntity            → 挂在 Unit 上，维护 See / BeSee 集合
AOISeeCheckHelper    → 进出视野判定
```

---

## 23. 开发约定与常见陷阱

### 23.1 数据与结构

- 先决定数据挂在哪棵树上，再决定拆不拆组件
- 通用稳定字段放实体本体；可插拔能力拆组件
- 三层理解：**配置定义**（Luban，不一定是 Entity）→ **运行时模型**（Entity）→ **运行时表现**（View 组件）
- 表现层组件命名保持简洁：`GridView` / `PuzzleView` / `SlotView`，不追加 `Component` 后缀（本质仍是 ET Component）

### 23.2 代码组织

- 实体类**只放数据**，逻辑放静态 `System` / `Handler` / `Helper`
- Helper 不要为"单一职责"过度拆分；同一业务域的配置访问、路径转换、运行时映射优先收敛
- Helper 命名不要过窄：`XxxConfigHelper` 里又干路径转换的事，就该改名 `XxxCoreHelper`
- 扩展方法放在被扩展对象所属语义附近
- 遇到 ET0013 循环依赖：静态类之间必须单向依赖，不要互相调扩展方法——优先直接读字段/父子关系/类型信息

### 23.3 异步与生命周期

- `await` **不等于**多线程
- **对象跨 `await` 后可能已释放、复用或迁移**——长链异步必须用 `EntityRef` 兜住并判空
- 不要把默认业务写成多线程共享状态模型
- 优先使用 `ETTask` / `TimerComponent` / `EventSystem` / Mailbox 队列

### 23.4 事件

- 改数据 → 抛事件 → 订阅方各自处理
- `Publish` / `PublishAsync` 是广播，`Invoke` 是强约束调用
- **不要为了"解耦"过度拆事件**：同一生命周期、同一业务阶段、同一初始化流程的顺序逻辑，收敛到一个 handler 里
- 只有跨模块边界、可独立开关、需要广播语义时才拆

### 23.5 Scene 概念

- ET `Scene` ≠ Unity `Scene`。代码里同时涉及时用 `etScene` / `unityScene` 区分
- 取 `Transform` / `GameObject` / 场景根节点必须显式走 Unity API 或场景桥接组件
- `GameObjectEntityRef` 是现成的 `GameObject → Entity` 反查桥

### 23.6 高频排查清单

| 现象 | 优先检查 |
| --- | --- |
| 组件 `Awake` 没触发 | 是否实现了对应的 `IAwake<...>` 泛型；`[EntitySystem]` 方法签名参数数量是否匹配 |
| `Update` 不跑 | 是否实现 `IUpdate`；实体是否真的挂到了树上（`IsRegister`） |
| `await` 之后对象是别人的 | 没用 `EntityRef` |
| 事件没收到 | `[Event(SceneType.X)]` 的 SceneType 与 `Publish` 传的 scene 是否 `IsSame` |
| `Invoke error` 异常 | `[Invoke(key)]` 的 key 和调用处不一致，或 handler 所在程序集没被 `CodeTypes` 收录 |
| 热更后行为诡异 | Hotfix 里写了静态字段（ET0004）；或 Model 层改了却没重启 |
| 编译报 ET00xx | 查第 20.3 节的规则表，那就是答案 |

---

## 24. 设计取舍总结

ET 的每个设计都能追溯到几条一以贯之的取舍：

1. **树状结构 > 扁平 ECS**：牺牲了批量遍历的 cache 友好性，换来清晰的归属关系和自动的级联释放。ET 是"MMO 服务端框架"出身，不是"高性能渲染框架"。
2. **静态 System > 实例方法**：所有逻辑在静态类里，Hotfix DLL 可以整体替换 → 热更粒度做到函数级。代价是必须用 `[FriendOf]` 这类机制补回封装性。
3. **单线程 Fiber > 共享内存并发**：Fiber 内零锁、逻辑可推理；跨 Fiber 强制消息传递。代价是必须接受"对象不能跨 Fiber 直接引用"。
4. **自研 ETTask > Task**：为了不切上下文、可传 CancellationToken、可池化。代价是需要一整套分析器来防止误用。
5. **Publish / Invoke 分离**：把"广播解耦"和"策略分发"两种语义显式区分，避免所有东西都变成事件。
6. **反射只在启动做一次**：`CodeTypes` 一次扫描建索引，之后全字典查询。
7. **约束用编译器表达**：30+ 条 Roslyn 规则把"框架该怎么用"变成编译错误，而不是文档里的口头约定。
8. **双端同构**：同一套 Entity 定义、同一套消息、同一套序列化，用 `SceneType` + 目录 + `CodeMode` 区分，极大减少了协议对接成本。

理解这 8 条，再回头看任何一处 ET 代码，都能推出它为什么这么写。
