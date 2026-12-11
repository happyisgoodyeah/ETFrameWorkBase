# ET9FrameWork 纯框架化分析

> 本文是原工程的历史参考资料。空模板的实际入口、配表和业务包状态见根目录 README。

## 1. 目标与分析范围

本文只分析当前仓库的结构、依赖和清理边界，不直接删除代码、资源或配置。

期望目标可归纳为：

1. 删除 ET StateSync 与 YIUI StateSync Demo 业务
2. 删除当前已注释停用的联网/服务端启动逻辑及其残留
3. 保留一个能启动、能 F6 编译、能加载热更代码、能初始化配置和 UI 的最小框架壳
4. 将 `gamebase` 与 `gameplay` 整理为边界清晰、依赖可声明、可独立迁移的 Package
5. 清理 StartConfig、StartZone、UnitConfig、AIConfig 等不再使用的表格及全部生成物

本分析基于当前 `main` 分支 `39449d2`，工作区无未提交改动。

## 2. 核心结论

### 2.1 StateSync 不能直接整目录删除

`cn.etetet.statesync` 同时承担了两种完全不同的职责：

- StateSync Demo：登录、Gate/Realm/Map、单位、AOI、移动、寻路、转场、机器人、协议和旧 UI
- 项目程序集宿主：唯一的 `ET.Model`、`ET.ModelView`、`ET.Hotfix`、`ET.HotfixView` 四个 asmdef

F6 编译器固定编译并复制上述四个 DLL。直接删除 StateSync 会让四层程序集和热更编译链路同时消失，并非只删除 Demo。

正确方式是先建立一个最小应用宿主包，例如 `cn.etetet.app` 或 `cn.etetet.bootstrap`，迁移四个 asmdef、基础 `SceneType/PackageType`、三阶段启动事件和配置加载入口，再删除 StateSync Demo。

### 2.2 gamebase/gameplay 已是 Embedded Package，但还不是自洽的独立包

两者已经具备：

- `package.json`
- `packagegit.json`
- `Runtime`、`Editor`、`Scripts` 目录
- 独立目录 `Packages/cn.etetet.gamebase` 与 `Packages/cn.etetet.gameplay`
- 在 `packages-lock.json` 中以 `source: embedded` 被 Unity 识别

因此它们不是普通文件夹，而是 Embedded Package。

当前问题在于包边界并不自洽：

- 两个 `package.json` 的 `dependencies` 都为空，与真实依赖不符
- 主要 ET 代码通过 `AssemblyReference.asmref` 编译进 StateSync 提供的四层程序集
- StateSync 的四个 asmdef 又显式引用 `GameBase` 和 `GamePlay`
- `GameBase`、`GamePlay` Runtime asmdef 主要承载普通 Unity Runtime/Authoring 代码，并不承载 `Scripts` 下的 ET 四层代码
- 当前 `manifest.json` 未显式声明两个包，只依赖 Embedded Package 的目录自动发现

所以当前形态符合 ET PackageManager 的“功能模块注入四层程序集”模式，但不符合普通 UPM 包“仅凭自身声明即可理解和复用”的要求。

### 2.3 StartConfig 是服务端部署拓扑，不是普通玩法配置

`cn.etetet.startconfig` 提供四类服务端起服数据的运行时扩展：

| 配置 | 作用 |
| --- | --- |
| `StartMachineConfig` | 机器内外网地址等机器信息 |
| `StartProcessConfig` | 进程、端口以及所属机器 |
| `StartSceneConfig` | 每个 Fiber/Scene 的进程、Zone、类型、端口及 ActorId |
| `StartZoneConfig` | Zone 分区定义，供 Gate、Realm、Location、Map 等服务按区查找 |

它们被 `login`、`router`、`netinner`、`actorlocation`、`watcher` 和 StateSync 服务端启动代码使用。如果目标确定为纯客户端/单机框架，并删除这些服务端模块，StartConfig 整套可以删除；仅删 `StartZone.xlsx` 会造成生成代码、加载列表及其他三张表之间不一致。

### 2.4 当前“注释联网代码”应最终删除，不应作为长期兼容路径

当前有两处明显的整块注释：

- `cn.etetet.statesync/Scripts/HotfixView/Client/EntryEvent3_InitClient.cs` 整个客户端初始化被块注释
- `cn.etetet.statesync/Scripts/Hotfix/Server/EntryEvent2_InitServer.cs` 中 NetInner/Router/Realm/Gate/Map Fiber 创建被块注释

实际客户端初始化已由 `cn.etetet.yiuistatesync` 中同名 `EntryEvent3_InitClient` 承担，并加入了 `SaveManagerComponent`、`YIUIMgrComponent`。这部分包含可保留的框架启动逻辑，但目前放在明确标注为 Demo 的包中。

纯化时应将需要的启动逻辑迁入新宿主包，再删除旧注释和 Demo 入口，避免多个同名入口和隐式接管关系继续存在。

### 2.5 yiuistatesync 的“聚合多功能”不构成保留理由

`cn.etetet.yiuistatesync` 依赖 GM、红点、Tips、3DDisplay、Effect、LoopScroll，容易让人认为它“包含多个功能所以不好删”。

这是聚合依赖，不是功能所有权。这些能力各自是独立的顶层 Package，删除 yiuistatesync 目录不会删除它们任何一行代码；其中 GM、Tips、3DDisplay、LoopScroll、Audio 已在 `manifest.json` 中被直接声明，红点和 Effect 则只需补两行声明即可保留。

真正阻碍删除的是另外三项**启动职责**：唯一有效的客户端 `EntryEvent3`、Loader 入口场景引用的 `YIUIRoot.prefab`、以及被放进该包的 gameplay 启动入口。详见 §4.1 与 §4.4。

## 3. 当前依赖结构

### 3.1 Package 层

`Packages/manifest.json` 当前直接声明：

```text
manifest
├─ cn.etetet.statesync 3.0.12
│  ├─ core / loader / sourcegenerator / memorypack / yooassets / hybridclr
│  ├─ login / router / netinner / actorlocation / startconfig / watcher
│  ├─ unit / move / aoi / recast / ai / numeric
│  ├─ demores / ui
│  └─ excel / proto / console / http / mathematics / referencecollector
└─ cn.etetet.yiuistatesync 3.0.2
   ├─ cn.etetet.statesync
   ├─ yiuiframework / yiuiyooassets
   └─ yiui Demo 扩展包
```

`StateSync` 在这里实际上是一个聚合包。大量包本身的 `package.json` 没有完整 dependencies，依靠 StateSync 聚合声明和当前 Embedded 目录共同工作。

注意：从 `manifest.json` 删除 StateSync/YIUI StateSync，并不会自动删除已经存在于 `Packages` 下的 Embedded Package 目录。必须同步处理目录、`packages-lock.json` 的 Unity 重算结果和 ET PackageManager 元数据。

### 3.2 程序集层

当前四层宿主程序集位于：

```text
cn.etetet.statesync/Runtime/Model/ET.Model.asmdef
cn.etetet.statesync/Runtime/ModelView/ET.ModelView.asmdef
cn.etetet.statesync/Runtime/Hotfix/ET.Hotfix.asmdef
cn.etetet.statesync/Runtime/HotfixView/ET.HotfixView.asmdef
```

`gamebase/gameplay` 的 ET 代码通过各层 `AssemblyReference.asmref` 注入这些程序集。其关系是：

```text
gamebase Scripts ─┐
                  ├─ asmref ─> ET.Model / ModelView / Hotfix / HotfixView
gameplay Scripts ─┘

ET 四层 asmdef ──> GameBase / GamePlay Runtime asmdef
```

这不是 C# 程序集循环依赖，但形成了包所有权上的反向依赖：业务包需要 StateSync 提供宿主，StateSync 又需要业务包 Runtime 类型。

推荐将关系调整为：

```text
cn.etetet.app          提供固定四层宿主 asmdef 与最小启动壳
    ↑ asmref
gamebase               通用存档、资源定位等项目基础模块
    ↑
gameplay               当前 Puzzle 玩法、业务 UI、业务表格和资源
```

宿主包不应引用具体 `gameplay`；若 Runtime Authoring 类型确实需要被四层代码引用，应由 `gameplay` 自己通过明确依赖组织，避免宿主知道具体玩法。

### 3.3 启动与状态流

当前启动链如下：

```text
Init.unity
→ ET.Entry.Start
→ FiberInit_Main
→ 读取 GlobalConfig.SceneName = StateSync
→ 创建 SceneType.StateSync 根 Scene
→ EntryEvent1
   Timer / CoroutineLock / ObjectWait / MailBox / ProcessInnerSender
→ EntryEvent2
   服务端网络 Fiber 创建已被整块注释
→ EntryEvent3
   StateSync 入口已被整块注释
   YIUI StateSync 入口实际执行
   Global / ResourcesLoader / Player / CurrentScenes / Save / YIUI
→ AppStartInitFinish
→ YIUI StateSync 中经过项目修改的订阅加载 gameplay 存档、准备 Puzzle 场景并打开业务主界面
```

这说明项目虽然禁用了部分服务端启动，但并没有从依赖和事件层真正转为离线框架。原 YIUI Demo 入口已被直接改造成 gameplay 入口，而包内未删除的 Login/Lobby 面板仍保留 `LoginHelper.Login` 和 `EnterMapHelper` 联网调用。

## 4. yiuistatesync 专项分析

### 4.1 先澄清一个关键误解：聚合依赖 ≠ 功能所有权

有一个直觉上的疑虑需要先排除：**“yiuistatesync 聚合安装了 GM、红点、Tips、3DDisplay、Effect，所以它包含多个功能，不适合删除。”**

这个结论不成立。yiuistatesync **没有包含**这些功能，它只是在 `package.json` 里**声明**了这些功能。

#### 先分清两个不同的包

讨论中容易把两个名字相近的包混为一谈：

| 包 | 是什么 | 谁在聚合 |
| --- | --- | --- |
| `cn.etetet.statesync` | ET 官方联网 Demo（登录/Gate/Map/AOI/移动），同时是四层 asmdef 宿主 | 聚合 27 个 ET 基础与服务端包 |
| `cn.etetet.yiuistatesync` | YIUI 接入 StateSync 的 UI Demo | 聚合 9 个 YIUI 相关包 |

“聚合了 GM、红点、Tips”的是后者 `yiuistatesync`。前者 `statesync` 聚合的是 core/loader/login/router 这类 ET 基础设施——两者的删除影响完全不同，§2.1 已单独说明 statesync 不能整目录删除的原因（asmdef 宿主），与聚合无关。

#### 这些扩展功能实际住在哪里

GM、红点、Tips、3DDisplay、Effect、LoopScroll 各自都是**独立的顶层 Package**，与 yiuistatesync 平级，物理上互不包含：

```text
Packages/
├─ cn.etetet.yiuistatesync          ← 只有 package.json 里的一行依赖声明
├─ cn.etetet.yiuigm                 ← GM 功能的全部代码资源在这里
├─ cn.etetet.yiuireddot             ← 红点功能在这里
├─ cn.etetet.yiuitips               ← Tips 功能在这里
├─ cn.etetet.yiui3ddisplay          ← 3DDisplay 功能在这里
├─ cn.etetet.yiuieffect             ← Effect 功能在这里
└─ cn.etetet.yiuiloopscrollrectasync ← 循环列表在这里
```

删除 `Packages/cn.etetet.yiuistatesync` 目录，不会删除以上任何一个目录中的任何一行代码。

#### 而且 manifest 已经直接声明了其中大部分

`Packages/manifest.json` 当前**直接**声明（不经过 yiuistatesync 转手）：

| 扩展包 | manifest 直接声明 | 删掉 yiuistatesync 后 |
| --- | --- | --- |
| `cn.etetet.yiuigm` | 是（3.0.4） | 不受影响，仍安装 |
| `cn.etetet.yiuitips` | 是（3.0.3） | 不受影响，仍安装 |
| `cn.etetet.yiui3ddisplay` | 是（3.1.0） | 不受影响，仍安装 |
| `cn.etetet.yiuiloopscrollrectasync` | 是（3.0.3） | 不受影响，仍安装 |
| `cn.etetet.yiuiaudio` | 是（2.1.2） | 不受影响，仍安装 |
| `cn.etetet.yiuireddot` | 否，仅传递依赖 | 需要则在 manifest 补 1 行 |
| `cn.etetet.yiuieffect` | 否，仅传递依赖 | 需要则在 manifest 补 1 行 |

也就是说，删除 yiuistatesync 对扩展能力的全部实际影响，是 **manifest.json 里可能需要补两行**。这是配置动作，不是功能损失。

#### 更进一步：这些扩展当前全都没被用到

对全仓 `.cs` / `.asmdef` 做引用扫描（排除各扩展包自身）：

| 扩展 | 仓库内引用点 |
| --- | --- |
| GM | 0 |
| 红点 | 0 |
| Tips | 0 |
| 3DDisplay | 0 |
| Effect | 0 |
| LoopScroll | 仅 GM 包和红点包内部使用，无外部业务引用 |
| Audio | 仅 `Assets/HybridCLR/AOTGenericReferences.cs` 中出现，属 HybridCLR 泛型补充生成物，非真实调用 |

连 yiuistatesync 自己的 22 个 C# 文件都没有引用它们。这些包目前是纯粹“被声明安装、但从未被调用”的状态。

#### 结论

“不适合删除”的担心，其实指向的是一个**真实但不同**的问题：yiuistatesync 承担了 **§4.4 将说明的三项当前启动职责**（唯一有效的 `EntryEvent3`、Loader 入口场景引用的 YIUIRoot、被塞进来的 gameplay 启动入口）。**这三项才是不能直接删的原因**，而聚合依赖不是。

因此处理方式是：把这三项迁走，把需要的扩展包在 manifest 中直接声明，然后删除 yiuistatesync。聚合关系本身应当解除——让 manifest 显式表达“这个框架用哪些 UI 扩展”，而不是继承一个 Demo 包的默认安装清单。

### 4.2 包的原始定位

`cn.etetet.yiuistatesync/package.json` 已经明确标记：

- `category`: `Demo/YIUI|UI/YIUI`
- `description`: `YIUI Demo`
- 直接依赖 `cn.etetet.statesync`
- 聚合依赖 GM、RedDot、Tips、3DDisplay、Effect、LoopScroll 等 YIUI 扩展示例

因此它的设计目标是展示 YIUI 如何接入 StateSync Demo，不是 YIUI 核心，也不是一个纯框架必须安装的基础包。真正的 YIUI 运行时在 `cn.etetet.yiuiframework`，资源桥接在 `cn.etetet.yiuiyooassets`。

### 4.3 当前内容组成

该包当前有 36 个非 `.meta` 文件，其中 22 个 C# 文件、4 个 UI Prefab、1 个 Demo 场景以及编辑器设置和工具文件。

| 区域 | 内容 | 性质 |
| --- | --- | --- |
| `Assets/.../Login` | LoginPanel Prefab | StateSync 联网 Demo |
| `Assets/.../Lobby` | LobbyPanel Prefab | StateSync 联网 Demo |
| `Assets/.../Main` | 空 MainPanel 示例 | YIUI Demo |
| `Assets/.../Common/YIUIRoot.prefab` | Canvas、Camera、UI 分层根节点 | UI 基础资源，但当前所有权错误 |
| `Scripts/.../YIUIGen` | Login/Lobby/Main 生成代码 | Demo 生成物 |
| `Scripts/.../YIUIComponent` | 三个面板手写 partial | Demo 业务壳 |
| `Scripts/.../YIUISystem` | Login、EnterMap 等交互 | StateSync Demo 业务 |
| `EntryEvent3_InitClient.cs` | 客户端组件、存档和 YIUI 初始化 | 当前项目启动基础，需迁移 |
| `AppStartInitFinish_CreateLoginUI.cs` | 当前已改成加载 gameplay 并打开 Puzzle 主界面 | 当前业务入口，需迁入 gameplay |
| `YIUIDemoWindow.cs` | 在 ET/YIUI 两套 Demo 间复制文件、改注释、切场景 | 纯 Demo 编辑器工具 |
| `ScriptsReferencesHelper.cs` | 扫描 packagegit 并重写四层 asmdef 引用 | 与现有 PackageManager 工具职责重叠 |
| `YIUIYooAssetSetting.*` | Demo 用 YooAsset 收集配置和同步工具 | Demo 聚合配置，不是运行时必需 |

### 4.4 当前项目为什么暂时依赖它

虽然该包本质是 Demo，但当前不能立即删除，原因有三项。

#### 客户端唯一有效的 EntryEvent3 在这里

StateSync 自己的 `EntryEvent3_InitClient` 已整块注释。目前有效入口来自 yiuistatesync，它负责：

1. 添加 `GlobalComponent`
2. 添加 `ResourcesLoaderComponent`
3. 添加 `PlayerComponent`
4. 添加 `CurrentScenesComponent`
5. 初始化 `SaveManagerComponent`
6. 创建并初始化 `YIUIMgrComponent`
7. 发布 `AppStartInitFinish`

直接删除后，客户端第三阶段没有有效 handler。结果不仅是 UI 不显示，Global、资源加载器、存档和当前场景引用也都不会初始化。

其中 `PlayerComponent` 带有 StateSync/登录语义，离线基础框架不应机械迁移；`CurrentScenesComponent` 是否保留应由新的本地场景流转方案决定。Global、ResourcesLoader、Save 和 YIUI 初始化则是当前框架明确需要的能力。

#### Loader 的入口场景直接引用该包的 YIUIRoot

当前实际 Build Settings 入口是 `Packages/cn.etetet.loader/Scenes/Init.unity`。该场景通过 GUID `4200f826ed726d4478d4d19000af33c4` 实例化 yiuistatesync 中的 `YIUIRoot.prefab`。

直接删除包后，入口场景会产生 Missing Prefab。YIUI 初始化虽然支持找不到场景对象时按 `Common/YIUIRoot` 地址异步加载，但被删除的正是当前提供该地址的资源，因而仍会失败。

`cn.etetet.yiuiframework/Editor/UIRootPrefab/YIUIRoot.prefab` 是创建项目时使用的模板。YIUI 自动工具在未安装 yiuistatesync 时会把它复制到项目的 `Assets/GameRes/YIUI/Common/Prefabs`。因此应先将模板生成或迁入新的 UI 基础资源包，再更新 Loader 场景引用。

#### 当前 gameplay 启动入口错误地放在该 Demo 包中

名为 `AppStartInitFinish_CreateLoginUI` 的文件已经不再创建 Login UI，而是直接：

1. 调用 `GameplaySaveHelper.LoadGameplaySaveAsync`
2. 调用 `PuzzleLevelRuntimeHelper.PreparePuzzleSceneAsync`
3. 打开 `GameMainPanelPanelComponent`

这段代码完全属于 gameplay，却由 yiuistatesync 的 `ET.HotfixView` asmref 编译。它甚至没有在 `package.json` 中声明对 `gameplay` 或 `gamebase` 的依赖，只是依赖宿主 asmdef 当前恰好引用 `GamePlay/GameBase` 才能编译。

删除 yiuistatesync 而不迁移它，项目会失去 Puzzle 业务启动入口；但正确处理是将该 handler 移到 gameplay，而不是为此长期保留 Demo 包。

### 4.5 为什么不建议作为基础框架保留

#### 它强制绑定 StateSync

包 metadata 直接依赖 `cn.etetet.statesync`。只要保留 yiuistatesync，Package 依赖图上就无法宣告 StateSync Demo 已移除。

#### 它把大量可选扩展提升为默认依赖

GM、RedDot、Tips、3DDisplay、Effect、LoopScroll 等能力被 Demo 聚合包统一安装，而实测这些扩展在当前仓库内 0 引用。基础框架会因此持续携带未使用代码、资源收集路径和维护成本，无法形成最小依赖集合。

需要区分的是：这一条是**保留它的坏处**，不是**删除它的难处**。删除聚合包不会损失这些能力（§4.1），只是要求 manifest 显式表达框架实际需要哪些扩展。

#### 它仍包含可执行的联网 Demo

`LoginPanelComponentSystem` 调用 `LoginHelper.Login`，`LobbyPanelComponentSystem` 调用 `EnterMapHelper.EnterMapAsync`。即使当前启动路径不打开这些面板，代码仍编译进 `ET.HotfixView`，并持续要求 login/StateSync 类型存在。

#### 它混入当前 gameplay 业务

基础框架启动应发布通用的“框架就绪”事件，由安装的业务包自行响应。当前 yiuistatesync 直接知道存档规则、Puzzle 场景和业务主面板，导致卸载 gameplay 或复用框架时无法独立编译。

#### 它包含会改写工程状态的 Demo 编辑器工具

`YIUIDemoWindow` 会复制 ET 文件、切换场景、修改源码注释并重写程序集引用。这类工具用于演示工程切换，不适合作为稳定基础框架的默认编辑器能力。

#### 它的 YooAsset 配置是 Demo 聚合配置

`YIUIYooAssetSetting.asset` 收集 yiuistatesync、GM、RedDot、Tips、3DDisplay、LoopScroll 和 `Assets/GameRes/YIUI` 等多处资源。该配置由 Demo 同步窗口使用，不是 YIUI 运行时加载的必要单例。基础框架应维护自己的最小 YooAsset Collector 配置。

### 4.6 保留整个包的唯一合理场景

只有以下目标下才建议保留：

- 仓库仍定位为 ET StateSync + YIUI 的学习或演示工程
- 需要随时在原生 ET UI Demo 与 YIUI Demo 间切换
- 需要保留 Login → Lobby → EnterMap 示例链路
- 接受所有 YIUI 扩展包作为演示环境默认依赖

这与当前“纯粹框架、去除 Demo 与业务逻辑”的目标相冲突。

### 4.7 对基础框架的最终结论

**不保留 `cn.etetet.yiuistatesync` 整包。**

这并不等于删除 YIUI。应保留的是 `cn.etetet.yiuiframework`、`cn.etetet.yiuiyooassets` 及项目实际选择的扩展包；从 yiuistatesync 迁出的只有框架确实需要的启动拼装和 UI 根资源。

建议按以下所有权迁移：

| 当前内容 | 目标位置 | 处理 |
| --- | --- | --- |
| Global/ResourcesLoader/Save/YIUI 初始化 | 新 `cn.etetet.app` 的 HotfixView 启动入口 | 重写为最小客户端初始化 |
| `PlayerComponent` 初始化 | 不迁移或放入可选联网 Profile | 离线框架删除 |
| `CurrentScenesComponent` 初始化 | app 或独立本地场景模块 | 按本地场景流转需求决定 |
| `AppStartInitFinish` 的 gameplay handler | `cn.etetet.gameplay/HotfixView` | 改名为真实职责并迁移 |
| `YIUIRoot.prefab` | app UI 资源包或独立 UI 基础资源包 | 从 yiuiframework 模板生成，更新 Loader 场景 GUID |
| Login/Lobby/Main 面板及生成代码 | 无 | 删除 |
| `YIUIDemoWindow` 及辅助类 | 无 | 删除 |
| `YIUIYooAssetSetting` | 项目自己的 YooAsset Collector 配置 | 仅迁移实际使用的收集路径 |
| `Scenes/Init.unity` | 无 | 删除，继续使用 Loader 的 Init 场景 |

### 4.8 安全卸载前置条件

满足以下条件后才应从 manifest 和目录中移除 yiuistatesync：

1. 新 app 包已有唯一有效的 `EntryEvent3`，且不再使用 `SceneType.StateSync`
2. gameplay 已拥有自己的启动完成事件 handler
3. Loader `Init.unity` 不再引用 yiuistatesync 的 YIUIRoot GUID
4. 新 YIUIRoot 已进入 YooAsset 收集配置，运行时地址仍满足 `Common/YIUIRoot`
5. 全仓不存在对 LoginPanel、LobbyPanel、MainPanel Demo 类型的引用
6. 全仓不存在对 `YIUIDemoWindow` 和 yiuistatesync `YIUIYooAssetSetting` 的工具依赖
7. `manifest.json` 中显式保留实际需要的 YIUI 核心/扩展包，不再依靠 yiuistatesync 聚合依赖
8. Unity 编译、F6、启动、存档初始化、YIUI 初始化和 gameplay 可选安装均验证通过

## 5. 相关包作用与去留建议

### 5.1 必须先迁移再删除

| 包 | 当前作用 | 建议 |
| --- | --- | --- |
| `cn.etetet.statesync` | Demo + 四层程序集宿主 + SceneType + 启动事件 + 配置加载 | 先提取最小宿主，后删除整个 Demo 包 |
| `cn.etetet.yiuistatesync` | YIUI 登录/大厅/Main Demo，同时实际承担客户端初始化 | 将 YIUI 初始化和必要根资源迁入宿主或 UI 基础包，之后删除 |
| `cn.etetet.yiuilubangen` | 同时保存框架表、StateSync 表、当前 Puzzle 业务表及所有生成物 | 拆分配置所有权，重新生成后再清理旧产物 |

### 5.2 离线纯框架下可删除

以下结论以“不保留 ET 服务端和联网示例”为前提：

| 包 | 作用 | 删除前置条件 |
| --- | --- | --- |
| `cn.etetet.startconfig` | 服务端机器/进程/Scene/Zone 起服拓扑 | 删除服务端启动、login/router/netinner/actorlocation/watcher |
| `cn.etetet.login` | 客户端登录 Fiber、Realm/Gate 登录流程 | 删除登录 UI、`LoginHelper`、`PlayerComponent` 的联网语义 |
| `cn.etetet.router` | 对外软路由与 Router Fiber | 删除联网入口 |
| `cn.etetet.netinner` | 服务端进程间通信 | 不再启动多进程服务端 |
| `cn.etetet.actorlocation` | 可迁移 Actor 的 Location 定位 | 不保留跨 Fiber/进程定位业务 |
| `cn.etetet.watcher` | 服务端进程拉起与守护 | 不发布服务端 |
| `cn.etetet.demores` | ET Demo 资源 | StateSync 资源引用清零 |
| `cn.etetet.ui` | ET 自带简单 UI | 已统一使用 YIUI 且无残余引用 |
| `cn.etetet.proto` | StateSync 协议生成工具及生成协议 | 没有任何自定义网络协议生成需求 |
| `cn.etetet.http` | HTTP 服务模块 | 无服务端 HTTP/管理接口需求 |
| `cn.etetet.console` | 服务端控制台命令 | 无服务端进程需求 |

StateSync 的两份 proto 及 `cn.etetet.proto/CodeMode` 下生成的 `StateSyncOuter_*`、`StateSyncInner_*` 也属于 Demo 残留，需通过协议生成流程清理，不能只删除源 proto。

### 5.3 按框架能力决定，不应被 StateSync 连带保留

| 包 | 作用 | 建议 |
| --- | --- | --- |
| `cn.etetet.unit` | 带位置/旋转的通用 Entity | 当前仅 StateSync/UnitConfig 使用时删除；未来有通用场景实体需求可选装 |
| `cn.etetet.move` | MMO 风格移动 | Puzzle 玩法不使用，建议删除 |
| `cn.etetet.aoi` | 九宫格 AOI | 离线 Puzzle 不使用，建议删除 |
| `cn.etetet.recast` | 3D Recast 寻路 | StateSync 地图使用，当前 Puzzle 不使用则删除 |
| `cn.etetet.ai` | ET 行为机 | 当前 `AIConfig` 仅 Demo 使用时删除，可作为可选能力包 |
| `cn.etetet.numeric` | KV 数值属性系统 | 当前玩法未使用时可删除，需要 RPG 数值体系时再安装 |
| `cn.etetet.yiuiaudio` | YIUI 音频扩展 | 仅 `AOTGenericReferences.cs` 出现，无真实调用；`AudioConfig` 表同样无引用点，可删 |
| `cn.etetet.yiuigm` | GM UI | 全仓 0 引用，纯框架默认不必安装 |
| `cn.etetet.yiuitips` | 提示弹窗 | 全仓 0 引用，可作为 UI 可选能力保留声明 |
| `cn.etetet.yiui3ddisplay` | UI 中 3D 展示 | 全仓 0 引用，建议删除 |
| `cn.etetet.yiuiloopscrollrectasync` | 异步循环列表 | 仅被 GM 包和红点包内部使用，业务侧 0 引用；随两者一同处理 |
| `cn.etetet.yiuireddot` | 红点系统 | 全仓 0 引用，建议删除 |
| `cn.etetet.yiuieffect` | UI 特效 | 全仓 0 引用，建议删除 |

上表 YIUI 扩展的“引用数”为对全仓 `.cs` 与 `.asmdef` 排除各包自身后的扫描结果。它们当前都处于“被 yiuistatesync 声明安装、但从未被调用”的状态，因此去留完全是配置决策，不涉及功能迁移成本。

### 5.4 建议保留的框架基础

| 包 | 原因 |
| --- | --- |
| `cn.etetet.core` | Entity、Fiber、事件、序列化基础、网络抽象等 ET 核心 |
| `cn.etetet.loader` | Unity 入口、CodeMode、F6/F7、构建和热更 DLL 加载 |
| `com.etetet.init` | 初始化桥接 |
| `cn.etetet.sourcegenerator` | ET 分析器和代码生成器 |
| `cn.etetet.memorypack` | 当前 ET 消息/序列化基础之一，按编译引用保留 |
| `cn.etetet.hybridclr` | HybridCLR 热更新链路 |
| `cn.etetet.yooassets` | 资源管理 |
| `cn.etetet.referencecollector` | Unity 资源引用桥接，当前 UI/表现层使用 |
| `cn.etetet.yiuiframework` | 当前 UI 主框架 |
| `cn.etetet.yiuiinvoke` | YIUI 事件调用基础依赖 |
| `cn.etetet.yiuiyooassets` | YIUI 与 YooAssets 桥接 |
| `cn.etetet.yiuiluban` | Luban 配置运行时加载与编辑器工具 |
| `cn.etetet.excel` | 仍使用 Excel/Luban 导出时保留为编辑器工具 |
| `cn.etetet.packagemanager` | 继续采用 ET PackageManager 管理模块时保留 |

`mathematics` 是否保留需看最小启动壳是否继续注册 `float2/float3/float4/quaternion`，以及 Puzzle 代码是否使用。当前 `EntryEvent1_InitShare` 明确依赖它。

## 6. 表格与生成物清理

### 6.1 当前表格所有权混杂

当前 `cn.etetet.yiuilubangen` 同时包含：

| 表格 | 实际用途 | 建议所有权 |
| --- | --- | --- |
| `Grid.xlsx` | 当前 Puzzle 关卡/棋盘 | `gameplay` |
| `Puzzle.xlsx` | 当前 Puzzle 定义 | `gameplay` |
| `Slot.xlsx` | 当前格子定义 | `gameplay` |
| `AI.xlsx` | StateSync AI Demo | 无引用后删除 |
| `Unit.xlsx` | StateSync Unit Demo | 无引用后删除 |
| `AudioConfig` | YIUI 音频配置 | UI 基础包或独立 audio 包 |
| `StartMachine/Process/Scene/Zone.xlsx` | 服务端部署拓扑 | 删除或独立 server profile 包 |

其中 `Grid/Puzzle/Slot` 被 `gameplay` 直接使用，不能作为“Demo 多余表”删除。它们应迁移到 `gameplay` 所属的配置源和生成边界中。

### 6.2 StartConfig 清理必须覆盖四层产物

删除 StartConfig 时需同时处理：

1. StateSync 源表：`cn.etetet.statesync/Excel/StartConfig/{Localhost,Release}`
2. Luban 输入表：`cn.etetet.yiuilubangen/Luban/{Localhost,Release}/Datas/Start*.xlsx`
3. 生成 C#：`CodeMode/Model/{Server,ClientServer}/LubanGen/StartConfig`
4. 二进制与 JSON：`Assets/LubanGen/StartConfig/{Localhost,Release}`
5. 固定加载名单：`LubanHelper.StartConfigs`
6. 客户端/服务端 `ConfigLoaderInvoker` 中对四个 Category 的排除或加载逻辑
7. `cn.etetet.startconfig` 中手写 partial 扩展
8. ServerCommandLineEditor 的 `--StartConfig` 参数和服务端启动工具

应修改源表定义后重新运行导出器，由生成流程删除产物。不要手改 `LubanGen` 或只删 `.bytes`。

### 6.3 普通配置表清理建议

- `UnitConfig`：当前非生成代码的直接使用点在 `cn.etetet.unit/UnitSystem.cs`，删除 `unit` 后可清理
- `AIConfig`：当前 StateSync 客户端巡逻逻辑使用，删除 StateSync AI 后可清理
- `Grid/Puzzle/Slot`：当前 gameplay 强依赖，保留并迁移所有权
- `AudioConfig`：先检查 YIUI 音频包和实际 Prefab/代码引用，再决定

所有表格都应按“源定义 → 生成代码 → JSON/Binary → Loader 注册”作为一个原子清理单元。

## 7. gamebase/gameplay 的目标 Package 结构

### 7.1 推荐定位

`gamebase`：可复用且不带具体玩法语义，目前的存档系统、资源定位、通用字符串扩展基本符合该定位。

`gameplay`：当前 Puzzle 玩法专属代码、YIUI 页面、关卡表、Prefab、场景和图片资源。它是业务包，不应被纯框架仓库默认安装；若目标仓库完全不带业务，应移至 Sample、独立仓库或业务分支。

### 7.2 “实际 Package”的验收标准

建议以以下标准定义完成，而不是只看是否位于 `Packages`：

1. `package.json` 声明所有直接依赖，不能保持空 `dependencies`
2. 包可由 Git URL、本地 file 引用或 Registry 安装，不依赖手工复制隐藏文件
3. 包移除后，宿主框架仍可编译和启动
4. `gameplay` 依赖 `gamebase`，`gamebase` 不反向依赖 `gameplay`
5. 最小宿主包不显式引用 `GamePlay`
6. Editor 程序集只引用必要 Runtime/ET 程序集并限定 Editor 平台
7. 业务资源、表格源、生成产物有明确所有者
8. 包内不保留空的 `precompiledReferences: [""]`
9. `repository`、版本号、说明、许可证/发布策略有效，不使用 `0.0.0` 作为长期版本
10. 在一个干净 Unity 工程中安装后能完成解析和编译，卸载后无残留 asmref/生成代码

### 7.3 ET 四层程序集的特殊约束

ET 当前工具链固定寻找 `ET.Model`、`ET.ModelView`、`ET.Hotfix`、`ET.HotfixView`，因此不建议简单地给 gamebase/gameplay 各创建四套同名 asmdef。

更符合现有框架的方案是：

- 新宿主包只拥有四个固定 asmdef
- 功能包继续用 asmref 注入对应层
- `packagegit.json` 继续描述 `ScriptsReferences`
- 每个功能包在 package metadata 中声明它依赖的宿主、ET 基础包和其他功能包
- 宿主 asmdef 只引用通用 Runtime 桥接程序集，不引用具体业务包

如果要求完全符合原生 UPM 且不使用 asmref 注入，则需要同步改造 ET 的 F6 DLL 名单、CodeLoader、分析器扫描和四层调用边界，改造面明显更大，不建议与本次 Demo 清理同时进行。

## 8. 建议执行顺序

### 阶段 A：建立可替代 StateSync 的最小宿主

1. 新建 `cn.etetet.app`/`bootstrap` Package
2. 迁移四个 ET asmdef，先保持 DLL 名不变
3. 定义新的 `PackageType`、根 `SceneType`，修改 `GlobalConfig.SceneName`
4. 迁移 `EntryEvent1` 的基础组件初始化
5. 迁移客户端 `EntryEvent3` 中 Global、ResourcesLoader、Save、YIUI 初始化
6. 仅保留框架需要的 `AppStartInitFinish` 或改为语义更明确的启动完成事件
7. 建立最小配置加载入口

检查点：Unity 无编译错误，F6 能生成四个 DLL，Init 场景能进入空白框架主界面或空场景。

### 阶段 B：解除 Demo 启动和 UI

1. 删除/卸载 `cn.etetet.yiuistatesync`
2. 清除 Login/Lobby/Main Demo Prefab、生成 UI 代码和事件订阅
3. 确认 `AppStartInitFinish` 不再调用 `LoginHelper.Login`
4. 将 YIUIRoot 等确属框架的资源迁入 UI 基础包

检查点：无登录、大厅、地图 UI，YIUI 根仍能初始化，gameplay UI 是否加载由业务包决定。

### 阶段 C：删除 StateSync 业务

1. 删除 StateSync 客户端登录、转场、单位、移动、Opera 和旧 UI
2. 删除 Gate/Map/AOI/Transfer/Robot 服务端逻辑
3. 删除 StateSync proto、生成消息、Recast Map、Unit/AI Demo 表和 Demo 资源
4. 从 manifest 与 PackageManager 元数据中移除 StateSync 聚合包

检查点：四层宿主仍存在且不包含任何 StateSync 符号；全仓搜索 `StateSyncOuter`、`StateSyncInner`、`SceneType.StateSync`、`LoginHelper` 无非工具性残留。

### 阶段 D：删除联网和服务端部署包

1. 按实际引用逆序删除 login/router/netinner/actorlocation/watcher
2. 删除 StartConfig 四表及全部生成链路
3. 清理服务端命令行、发布脚本和无用 Server 代码模式
4. 决定 core 中通用网络能力是保留为框架能力还是进一步裁剪

检查点：全仓无 `Start*ConfigCategory` 使用，无 StartConfig 生成物，客户端启动不读取 Address。

### 阶段 E：Package 边界收口

1. 补齐 gamebase/gameplay 的 dependencies 和版本元数据
2. 让 `gameplay -> gamebase -> app/core` 单向依赖
3. 将 Grid/Puzzle/Slot 表格及产物归入 gameplay 配置边界
4. 将 gameplay 从纯框架默认依赖移除，改为独立安装或 Sample
5. 在干净工程验证安装、编译、卸载

## 9. 风险与待确认决策

### 9.1 “纯框架”是否包含当前 Puzzle 业务

当前 `gameplay` 包有 88 个 C# 文件以及 UI、场景、Prefab、图片和 Grid/Puzzle/Slot 表。这显然是完整业务，而不是框架基础。

存在两种合理目标：

- 纯模板仓库：默认只安装 app + gamebase，gameplay 移出主仓库或改成 Sample
- 当前游戏基础工程：删除官方 StateSync Demo，但保留 gameplay 作为真实业务包

后续实施前需要确定这一点。本文建议采用第一种作为“纯粹框架”的严格定义，同时允许通过独立 Package 安装 gameplay。

### 9.2 是否彻底删除服务端能力

如果未来仍需要 ET 客户端/服务端项目模板，则不能删除 StartConfig、netinner、actorlocation 等，只应把它们从默认安装改为可选 Server Profile。

如果项目明确为单机 Puzzle，则建议彻底删除默认服务端链路，避免继续用注释保留不可验证的旧代码。需要联网时从上游版本重新安装对应包，比长期维护注释代码更可靠。

### 9.3 YIUI 扩展包的最小集合

当前 YIUI StateSync 聚合依赖了 GM、Tips、RedDot、3DDisplay、Effect、LoopScroll 等扩展。已完成引用扫描，结论是这些扩展在当前仓库内**全部为 0 业务引用**（详见 §4.1 与 §5.3）。

因此最小集合的选择不受既有代码约束，应按未来是否需要主动决定，而不是因为 Demo 聚合包曾经依赖就默认全部保留。需要保留的，在 `manifest.json` 中直接声明；不需要的，从 manifest 移除并删除对应 Package 目录。

## 10. 建议的最终状态

```text
Packages
├─ cn.etetet.app                 最小四层程序集与启动壳
├─ cn.etetet.gamebase            通用存档和项目基础能力
├─ cn.etetet.core / loader ...   ET 基础设施
├─ cn.etetet.yiuiframework ...   最小 UI 基础设施
├─ cn.etetet.yiuiluban ...       配置工具与运行时
└─ 可选安装
   ├─ cn.etetet.gameplay         当前 Puzzle 业务
   ├─ server profile             login/router/netinner/startconfig 等
   └─ YIUI 扩展                 tips/audio/reddot/effect 等
```

最终验收应满足：默认工程没有 Login/Lobby/Map/Unit/Robot/StateSync 协议与 StartZone 表；F6/F7、YooAssets、HybridCLR、Luban、YIUI、存档等选定框架能力仍正常；gameplay 安装与卸载不会改变宿主程序集定义。

## 11. 上游可更新性与分层设计

本节回答一个独立于 Demo 清理的问题：**如何设计结构，使 ET 框架更新、YIUI 框架更新可以拉取进来，同时自己仍能修改。**

### 11.1 当前状态诊断

先摆事实，因为设计选择取决于这些约束。

#### 所有上游包都是 vendored 快照

`packages-lock.json` 中 47 个包为 `embedded`、14 个为 `registry`、34 个为 `builtin`。全部 `cn.etetet.*`（含 ET 核心与 YIUI 全家桶）都是 `embedded`——物理位于 `Packages/`，且 **7934 个文件全部被 git 跟踪**，无 submodule、无 `.gitmodules`。

这意味着当前**不存在任何上游更新通道**。要合入 ET 或 YIUI 的更新，只能人工比对 47 个包的目录差异。

#### 没有干净的上游基线

仓库只有两个提交：`822fb34 Initial project import` 与 `39449d2 设置修改`。自己对上游包的修改**全部混在首次导入提交里**——例如 `cn.etetet.statesync/.../EntryEvent3_InitClient.cs` 在 `822fb34` 时就已是整块注释状态。

后果是：无法区分“上游原样”与“我改过的”，也就无法做三方合并。**这是当前阻碍上游更新的首要问题，比目录结构更关键。**

#### 业务代码已侵入上游包

扫描确认两处泄漏：

| 位置 | 内容 | 性质 |
| --- | --- | --- |
| `cn.etetet.yiuistatesync/.../AppStartInitFinish_CreateLoginUI.cs` | Puzzle 存档加载、场景准备、主面板打开 | 业务写进 Demo 包 |
| `cn.etetet.yiuilubangen/CodeMode/Model/{Client,ClientServer,Server}/LubanGen/Config/{Grid,Puzzle}Config*.cs` | 自己的关卡配置生成码 | 业务产物写进上游命名的包 |

另外 `cn.etetet.yiuilubangen` 既不在 `manifest.json` 中，也没有任何包依赖它，`version` 为 `0.0.0`——它实际是**项目自己的 Luban 生成产物包**，只是套用了 `cn.etetet.*` 的上游命名。

#### ET 官方的更新机制是 registry

`cn.etetet.packagemanager` 通过 Unity 的 `Client.Add(name)` / `Client.List()` 操作，配合 `manifest.json` 中已配置的 scoped registry `https://npm.pkg.github.com/@ET-Packages`。即 ET 设计的更新路径是 **npm registry 拉取**，而非当前的 vendored 快照。

### 11.2 关键结论：结构分层是必要条件，但不是充分条件

“把自己改的内容作为一个 package，gamebase/gameplay 作为业务”——这个方向是对的，也符合 ET 的设计意图。但它只在一个前提下成立：

> **对上游的所有定制必须是“新增”，而不是“编辑上游文件”。**

一旦编辑了上游包里的文件（如注释掉 statesync 的 `EntryEvent3`），那个包就永久变成了 fork，更新时必须手工合并。分几个包放代码并不能解决这件事。

所以真正要设计的不是目录划分，而是**定制的表达方式**。

### 11.3 ET 已经内置了“纯新增定制”的机制

好消息是 ET 的架构就是为此设计的，当前 `gamebase`/`gameplay` 已经在正确使用它：

| 机制 | 形式 | 作用 |
| --- | --- | --- |
| 四层 asmref 注入 | `Scripts/<Layer>/<Client\|Share\|Server>/AssemblyReference.asmref`，内容为 `{ "reference": "ET.Model" }` | 让自己包的代码编进共享的四层程序集，与上游代码同程序集，可用 partial、扩展方法、internal |
| `Ignore.<Name>.asmdef` | 包根放置，`defineConstraints: ["IGNORE"]` 使其永不编译 | 圈定目录，避免散落文件落入 `Assembly-CSharp` |
| `packagegit.json` 的 `ScriptsReferences` | 声明各层引用的程序集 | F6 编译链据此组织引用 |
| **SceneType 事件隔离** | `[Event(SceneType.XXX)]` | **最重要**：上游 handler 绑在上游 SceneType 上，自己定义新 SceneType 后，上游 handler 因类型不匹配自然不执行 |

最后一条是核心。想改启动流程，**正确做法不是注释掉上游的 `EntryEvent3`，而是定义自己的 `SceneType` 并订阅自己的 handler**——上游那份代码原样保留、只是不再激活。

这也说明：§8 中“新建自己的宿主包、不再使用 `SceneType.StateSync`”不只是为了纯化，**它同时是上游可更新的前提条件**。只要还依赖 `SceneType.StateSync` 并需要注释上游 handler，statesync 就是一个永久 fork。

### 11.4 推荐的三层结构

```text
第 1 层  上游只读区        ET 官方包 + YIUI 官方包
         规则：一行都不改。需要改时，改的是第 2 层
              ↑ 依赖
第 2 层  自己的框架层      cn.<自有前缀>.app
         四层 asmdef 宿主 / 自己的 SceneType、PackageType
         启动三阶段 / 配置加载入口 / YIUIRoot 等 UI 基础资源
         所有对上游行为的调整，在这里以“新增”表达
              ↑ 依赖
第 3 层  业务区            gamebase（通用能力）→ gameplay（具体玩法）
```

依赖必须单向：`gameplay → gamebase → app → 上游`。第 2 层不得引用第 3 层——这正是当前 `ET.Model` 等四层 asmdef 显式引用 `GamePlay`/`GameBase` 需要解除的原因（§3.2）。

三点补充：

1. **自有包应使用独立命名前缀**，不要继续用 `cn.etetet.*`。`manifest.json` 的 scoped registry 把 `cn.etetet` scope 指向 ET-Packages，自有包沿用该前缀在语义上与上游混淆（embedded 优先解析所以当前不报错，但不应长期依赖这一点）。`gamebase`/`gameplay` 建议一并改名。
2. **`yiuilubangen` 应改归项目所有**，重命名为自有前缀的配置产物包，并把 YIUI 框架表与自己的 Grid/Puzzle/Slot 表分离（§6.1）。
3. **`app` 层是唯一允许"知道上游细节"的地方**。业务层只应看到 app 暴露的抽象。

### 11.5 更新机制：两个可选方案

结构分层之后，还需要选一种上游同步方式。

#### 方案 A：上游走 registry（推荐）

`Packages/` 下只保留自己的 3 个包，上游包由 `manifest.json` 声明版本号，Unity 拉取到只读的 `Library/PackageCache`。

- 更新 = 改 manifest 版本号，或用 ET PackageManager 的更新检查窗口
- 上游代码物理只读，**从机制上杜绝误改**——这是最大价值
- git 跟踪文件从 7934 降到数百量级
- 代价：完全不能改上游；GitHub Packages registry 需要认证 token；CI/离线环境需处理包缓存

#### 方案 B：vendored + 上游基线分支

保持全 embedded，但建立 `upstream` 分支保存纯净导入。升级流程：在 `upstream` 分支导入新版上游 → 合并到 `main` → 解决冲突。

- 可以改上游，且改动在 diff 中可追溯
- 无网络与认证依赖
- 代价：仓库体积大；依赖人工纪律；每次升级要处理合并冲突

#### 选择建议

**推荐方案 A**，理由是：本次纯化完成后，对上游的修改量应当归零——目前已识别的两处上游改动（注释 statesync 的 `EntryEvent3`、把业务塞进 yiuistatesync）在纯化后都会消失。改动量为零时，registry 的只读特性从限制变成保障。

若实践中发现某些上游包确实必须 fork，则对**该包单独**采用 embedded，并在包内放置 `FORK.md` 记录：基于的上游版本、改了什么、为什么、能否上游化。混用是允许的，前提是每个 fork 都有明确记录。

**方案 B 更适合的情况**：需要频繁改上游、或无法使用 GitHub Packages 认证。

### 11.6 无论选哪个方案，都必须先做的一件事

**建立上游基线。** 当前无法回答“我到底改了上游什么”，这个问题不解决，两个方案都无法开始。

建议顺序：

1. 确定当前各上游包对应的上游版本号（`package.json` 的 `version` 字段为线索，但需与上游 registry 核对）
2. 拉取对应版本的纯净上游包，与当前 `Packages/` 逐包比对
3. 把差异分类：属于 Demo 清理会删除的、属于业务泄漏要迁走的、属于必须保留的定制
4. 第三类逐条改写为第 2 层的“新增”表达；确实改写不了的，记录为 fork
5. 完成后，上游包应可被纯净版本整包替换而不影响编译与启动——**这一条是可更新性的验收标准**

### 11.7 与 Demo 清理的关系

两件事高度重合，建议合并执行而非分两轮：

| §8 阶段 | 同时达成的可更新性收益 |
| --- | --- |
| 阶段 A 建立自有宿主包 | 第 2 层就位；不再需要注释上游 `EntryEvent3` |
| 阶段 B 解除 Demo 启动和 UI | 业务代码撤出 yiuistatesync，消除上游包内的业务泄漏 |
| 阶段 C 删除 StateSync 业务 | statesync 不再是 fork，可整包移除或还原为纯净上游 |
| 阶段 D 删除联网与服务端包 | 缩小上游只读区，减少需跟踪更新的包数量 |
| 阶段 E Package 边界收口 | 三层依赖单向化；配置产物归属明确 |

因此 §8 的执行顺序无需改动，只需在每个阶段的检查点追加一条：**该阶段结束后，涉及的上游包是否已能被纯净上游版本整包替换。**
