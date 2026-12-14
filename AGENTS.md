# AGENTS.md

## 项目定位

- Unity: `2022.3.62f3c1`
- 语言: `C#`，编码按 `UTF-8`
- 框架: `ET` + `YIUI` + `YooAssets` + `HybridCLR` + `Luban`
- 这是 ET/YIUI 模板工程，主代码区在 `Packages/cn.etetet.*`，不是 `Assets/Scripts`

## 核心工作流

- 入口场景: `Packages/cn.etetet.loader/Scenes/Init.unity`
- 常用操作:
  - `F6` -> `ET/Loader/Compile`
  - `F7` -> `ET/Loader/Reload`
  - `ET/Loader/Build Tool`
  - `ET/Excel/ExcelExporter`
  - `ET/YIUI 自动化工具`
  - `ET/YIUI Luban 配置工具`
- 当前 `GlobalConfig.asset`:
  - `CodeMode = Client`
  - `SceneName = Game`
  - `Address = 127.0.0.1:10101`
- F6 后热更 DLL 会刷新到 `Packages/cn.etetet.loader/Bundles/Code`
- 中间输出目录: `Temp/Bin/Debug`
- AOT metadata 目录: `Packages/cn.etetet.loader/Bundles/AotDlls`

### 配表与 Unity 自动化

- 改 Luban 配表时，默认用文件工具直接编辑 `.xlsx` 源表并回读核对，保留原有格式和公式。文本配置直接编辑对应源文件
- Unity 编辑器操作默认从工程根目录调用 `Packages/cn.etetet.yiuimcp/Config/` 下的 PowerShell 脚本，避免占用桌面点击 Excel 或 Unity 窗口
- 导表通过 `invoke-uto-tool.ps1` 调用 `ExecuteMenu` 执行 `ET/Excel/ExcelExporter`；ET 热更编译走 `ET/Loader/Compile`（F6），播放中热重载走 `ET/Loader/Reload`（F7）。按操作检查日志和对应产物
- Unity 自身的脚本编译使用 `compile-unity-flow.ps1`，读取控制台使用 `get_console_log.ps1`。连接失败时先检查目标工程的编辑器和 MCP 端口

## 主要目录

- `Packages/cn.etetet.core`: ET 核心实体、事件、Fiber、网络、序列化
- `Packages/cn.etetet.loader`: Unity 入口、CodeLoader、编译/构建、CodeMode
- `Packages/cn.etetet.startbase`: 四层宿主程序集、单机启动装配与客户端子场景机制
- `Packages/cn.etetet.yiuiframework`: YIUI 运行时与工具
- `Packages/cn.etetet.yiuiyooassets`: YIUI 与 YooAssets 桥接
- `Packages/cn.etetet.yiuiluban`: Luban 工具链
- `Packages/cn.etetet.yiuilubangen`: Luban 生成产物与加载实现
- `Packages/cn.etetet.gamebase`: 项目基础层，放可复用、可迁移到其他项目的基础代码
- `Packages/cn.etetet.gameplay` 承载旅馆经营实体、卡牌、行动结算和剧本源表，分表位于 `Luban/Config/Datas/`，由 `Luban/Config/Base/__tables__.xlsx` 注册

## ET 设计规则

### 数据与结构

- ET 是树状 Entity 结构，不是扁平 ECS
- 关系只有两类:
  - `Parent -> Child`
  - `Entity -> Component`
- 先决定数据挂在哪棵树上，再决定是否拆组件
- 通用稳定字段放实体本体；可插拔能力拆组件

### Entity 理解

- `Entity` 在 ET 里首先是“运行时数据树节点”，不是只代表纯数据类，也不是只代表 Unity 表现对象
- `Child` 适合“结构上的下级对象”:
  - 有独立 `Id`
  - 可以有多个同类型子节点
  - 生命周期跟随父节点
- `Component` 适合“挂在实体上的能力或表现”:
  - 通过 `GetComponent<T>()` 按类型获取
  - 同一实体下通常同类型只挂一个
  - 适合 `AudioComponent` 这类功能或表现扩展
- 是否设计成 `Child` 还是 `Component`，优先看语义:
  - 它是不是父对象组成结构的一部分
  - 它是不是一种可插拔能力/表现
  - 它是否需要同类型多实例
- 推荐分三层理解:
  - 配置定义: Luban/配置表数据，不一定是 `Entity`
  - 运行时模型: `Entity`
  - 运行时表现: 由运行时模型驱动的 `Component Entity` 或 View 相关实体
- 数据驱动表现的常见方式不是“只有数据和表现两层”，而是:
  - 配置生成运行时实体
  - 运行时实体驱动 View / 表现组件
- View 命名保持简洁:
  - 表现层组件优先采用实体名加 `View`
  - 不额外追加 `Component` 后缀；其本质仍然是 ET `Component`
- 数据层驱动表现层:
  - 业务实体创建完成后，可通过对应生命周期事件创建表现层
  - 不要把同一个事件拆成多个只服务顺序初始化的小注册；但不同实体生命周期事件本身是合理边界
  - 表现层事件 handler 需要显式处理 Unity 场景未加载完成的情况，例如等待场景 ready 后再创建 View

### 代码组织

- 实体类优先只放数据
- 逻辑优先放静态 `System` / `Handler` / `Helper`
- 如果一个组件设计为通用复用能力，命名也应保持通用，避免带入当前项目或当前玩法的专属语义
- Helper 不要为了“单一职责”拆成过多小类；同一业务域内的配置访问、路径转换、运行时映射等小工具优先收敛到语义较宽的 helper
- Helper 命名不要过窄，避免 `XxxConfigHelper` 内又承载路径转换、运行时映射等非纯配置职责；需要时改成 `XxxCoreHelper` 这类更宽命名
- 资源路径、加载定位、跨玩法通用规则不要塞进玩法 View helper；优先放到 `gamebase` 的通用 helper，例如 `ResourceLocationHelper`
- 扩展方法优先放在被扩展对象所属语义附近:
  - 依赖 `TimerComponentSystem.WaitFrameAsync()` 的 `WaitUntil` 放在 `Scripts/Hotfix` 层，不要放进 `Scripts/Core`
- 新功能优先组织为:
  - `Entity/Component`
  - `static partial *System`
  - 事件 / handler
- 常见属性:
  - `[ComponentOf]`
  - `[ChildOf]`
  - `[FriendOf]`
  - `[EntitySystemOf]`
  - `[EntitySystem]`
- ET 分析器规范:
  - 静态字段需要声明 `StaticField`
  - `Hotfix` 程序集中不允许声明非 `const` 静态字段
  - `Hotfix` 中需要静态只读数据时，优先改为局部变量、配置数据，或迁移到非 `Hotfix` 程序集
  - 遇到 `ET0013` 静态类函数引用环依赖时，静态 `System/Helper` 之间必须改成单向依赖；不要在两个静态类里互相调用扩展函数，优先直接读取实体字段、父子关系或类型信息来完成判断
  - 遇到 `ET0032` 时，`Model/ModelView` 程序集里声明的非 ET Object/Entity 类需要显式加 `[EnableClass]`，例如 `MonoBehaviour`、普通辅助类或桥接类，否则分析器会禁止声明

### 四层分工

- `Model`: 纯数据、配置、协议相关
- `ModelView`: 客户端桥接、轻量 Unity 相关、部分生成代码
- `Hotfix`: 业务逻辑、消息、服务端逻辑
- `HotfixView`: UI、表现、资源加载、Unity 强相关逻辑
- 调用方向:
  - `Core` 是底层基础设施，不能反向依赖 `Model` / `Hotfix` / `View`
  - `Model` 只放数据定义，可依赖 `Core`，不依赖业务逻辑和表现层
  - `ModelView` 放客户端表现数据和轻量 Unity 桥接，可依赖 `Core` / `Model`
  - `Hotfix` 放业务逻辑，可依赖 `Core` / `Model`，不要调用 `HotfixView`
  - `HotfixView` 是表现逻辑上层，可依赖 `Core` / `Model` / `ModelView` / `Hotfix`
  - 物理包目录不等于程序集层级，例如 `Packages/cn.etetet.core/Scripts/Hotfix` 仍属于 `ET.Hotfix`

## 事件与异步

- ET 逻辑默认是事件驱动 + 单线程异步
- 模块联动顺序:
  - 改数据
  - 抛事件 / Publish
  - 订阅方各自处理
- `Publish/PublishAsync` 是广播
- `Invoke` 是强约束调用
- 事件注册不要为了“解耦”而过度拆分:
  - 同一个生命周期事件、同一业务阶段、同一场景初始化流程中的顺序逻辑，优先收敛到一个清晰的 handler 内按顺序组织
  - 只有当订阅方属于不同模块边界、可独立开关、可复用扩展点，或确实需要广播语义时，才拆成多个事件注册
  - 遇到 `AfterCreateXxx`、`EntryEventXxx`、场景初始化等入口事件时，先判断是否只是初始化步骤拆散；非必要不要新增多个注册类
- `await` 不等于多线程
- 优先使用:
  - `ETTask`
  - `TimerComponent`
  - `EventSystem`
  - Mailbox 队列
- 不要把默认业务写成多线程共享状态模型
- 对象跨 `await` 后可能已释放、复用或迁移；长链异步要注意生命周期

## Scene / 启动

- `ET.Entry.Start()` -> 创建主 Fiber
- `FiberInit_Main` -> 发布 `EntryEvent1/2/3`
- 当前根场景由 `Options.Instance.SceneName` 决定
- 当前默认是 `Game`
- `EntryEvent3_InitStartBaseClient` 会挂:
  - `GlobalComponent`
  - `ResourcesLoaderComponent`
  - `CurrentScenesComponent`
  - `SaveManagerComponent`
  - `YIUIMgrComponent`
- 基础装配完成后发布 `AppStartInitFinish`，`gameplay` 打开旅馆自动存档并发布 `InnGameReady`，经营界面可从该事件取得本局进度
- ET 的 `Scene` 是 ET 数据树中的逻辑场景实体，不是 Unity 场景对象
- Unity 的 `Scene` 属于 `UnityEngine.SceneManagement`
- 需要获取 `Transform`、`GameObject`、场景根节点时，必须显式通过 Unity 场景 API 或场景桥接组件处理
- 不要把 ET `Scene` 当作 Unity `Scene` 使用；代码中涉及两者时应明确区分命名，例如 `etScene` / `unityScene`
- `GameObjectEntityRef` 是现成的 Unity 到 ET 桥接组件：挂在 `GameObject` 上后，可通过其 `Entity` 属性取回关联的 ET `Entity`；内部基于 `EntityRef<Entity>`，当实体已释放或 `InstanceId` 失效时会自动返回空，适合用于输入命中后的 `GameObject -> Entity` 反查

## 序列化

- ET 核心依赖 MongoBson 思路，一套结构尽量同时适配配置、日志、数据库、消息
- 设计可序列化对象时优先使用:
  - `[BsonIgnore]`
  - `[BsonElement]`
  - `[BsonIgnoreExtraElements]`
- 反序列化后的派生数据恢复优先放:
  - `BeginInit`
  - `EndInit`
- 当前仓库里 `MongoHelper`、`MemoryPackHelper` 已处理 `ISupportInitialize`

## Luban

- 旅馆配置按职责维护，跨表引用使用配置 ID，保留存档中已有的编号
  - `InnScenario.xlsx` 的 Scenario 和 Checkpoint 管理剧本起点、初始电量、发牌方案编号与胜负检查
  - `InnDeal.xlsx` 的 Deal 管理初始牌、固定牌和有序卡池列表，DrawPool 管理抽取次数与候选条目，Draw 管理卡牌和权重
  - `InnCard.xlsx` 的 Card 管理卡牌类型、标签、基础属性、人物编号和卡面
  - `InnWorld.xlsx` 的 District 和 Site 管理地区、建筑、一次性事件与常驻家具格
  - `InnAction.xlsx` 的 Action 和 Slot 管理时长、投入条件、卡牌去向、结算顺序和对话入口
  - `InnEffect.xlsx` 的 Effect、Modifier 和 CardTrigger 管理结算效果、数值修正与卡牌触发，后两者通过 CardId 指向卡牌
  - `InnStory.xlsx` 的 Character、Dialogue 和 Reply 管理具名人物的来访概率、台词与答复，Character.Id 对应 Card.CharacterId
- 表中类型、属性和卡牌去向填写 `Base/Defines/InnTypes.xml` 中的中文别名，保留枚举编号。槽位与规则的 `Role`、卡牌与槽位的标签按中文原文匹配，常驻家具使用“家具”，检查点统计“口粮”
- 项目已接入 Luban
- 关键位置:
  - `Packages/cn.etetet.yiuiluban`
  - `Packages/cn.etetet.yiuilubangen`
  - `Packages/cn.etetet.yiuilubangen/Assets/LubanGen`
- 运行时加载入口:
  - `Packages/cn.etetet.yiuiluban/Scripts/Model/Share/Config/LubanConfigLoader.cs`
- 生成代码位置:
  - `Packages/cn.etetet.yiuilubangen/CodeMode/Model/*/LubanGen`
- 二进制配置位置:
  - `Packages/cn.etetet.yiuilubangen/Assets/LubanGen/Config/Binary/...`
  - `Packages/cn.etetet.yiuilubangen/Assets/LubanGen/StartConfig/...`
- Luban 配置类型一般实现 `ILubanConfig`
- 不要手改 `LubanGen` 生成代码或导出的 `.bytes`
- 配表不生效时优先:
  - 重新执行 `ET/Excel/ExcelExporter`
  - 检查 `LubanGen` 和 `Binary` 产物
  - 检查当前 `CodeMode`

## Actor / Actor Location

- Actor 是“挂了 `MailboxComponent` 的 Entity”
- 普通 Actor:
  - 已知 `InstanceId`
  - 直接发到目标 Entity
- Actor Location:
  - 已知稳定 `Entity.Id`
  - 通过 Location 服务查当前 `InstanceId`
  - 适合会迁移、换线、换场景、换进程的对象
- Mailbox 是串行队列，注意 `A -> B -> C -> A` 这类死锁链
- 不要绕过现有 sender 组件自己实现定位/重试

## Numeric

- 复杂属性统一走 `NumericComponent + NumericType`
- 不要退回“大量字段 Numeric 类”
- Buff、装备、被动、配置修改都应尽量通过 `NumericType` 驱动
- 监听属性变化优先用数值变化事件或 `NumericWatcher`

## AI

- ET 更偏“行为机”而不是复杂状态机网
- 规则:
  - 节点描述一种行为
  - 节点只关心当前条件
  - 满足条件时打断旧行为，进入新行为
  - 共享的是函数，不是节点
  - 协程必须支持取消
- 当前仓库对应结构:
  - `AIComponent`
  - `AIDispatcherComponent`
  - `AAIHandler.Check`
  - `AAIHandler.Execute`

## YIUI

- YIUI 典型文件分三类:
  - `*ComponentGen.cs`
  - `*ComponentSystemGen.cs`
  - 手写 `*ComponentSystem.cs`
- `YIUIGen` 目录视为生成代码区
- 正常业务逻辑写在 `YIUISystem`
- YIUI 组件通过 `self.UIBase.OwnerGameObject` 获取预制体根节点，根节点上的 `GameObjectEntityRef` 也从这里绑定。只有操作特定控件时才用 `u_ComXxx`
- 不要手改生成文件，除非你在修生成器本身
- 改 prefab 结构、绑定名、资源后通常需要重新生成

## 修改建议

- 后续新增代码优先落在 `Packages/cn.etetet.gamebase` 或 `Packages/cn.etetet.gameplay`
- 可复用的基础能力、通用组件、基础工具、基础框架扩展放 `Packages/cn.etetet.gamebase`
- 当前项目专属玩法、业务流程、业务 UI、项目定制配置放 `Packages/cn.etetet.gameplay`
- 纯 ET 业务: 放到业务包的 `Model / ModelView / Hotfix / HotfixView`
- UI 业务: 用 YIUI 工具生成组件，手写逻辑放 `YIUISystem`
- 当前项目 UI: 放在 `Packages/cn.etetet.gameplay`，生成绑定与手写业务逻辑分别维护
- 新玩法需要独立模块边界时，新增独立业务包

## 禁区

- 不要把主要业务代码放进 `Assets/Scripts`
- 不要手改 `AssemblyReference.asmref` 作为长期方案
- 不要直接修改 `YIUIGen/*Gen.cs`
- 不要在不了解 `SceneType` 时乱挂事件
- 不要绕开 `NumericComponent`
- 不要把 AI 写成大量碎节点去模仿状态机/行为树
- 不要长期信任可迁移对象的旧地址，涉及迁移优先走 Actor Location
- 不要手改 Luban 生成代码或 `.bytes`

## 快速排查

### 启动失败

1. 确认场景是否为 `Packages/cn.etetet.loader/Scenes/Init.unity`
2. 确认是否执行过 `F6`
3. 确认 `Packages/cn.etetet.loader/Bundles/Code` 下 DLL bytes 是否更新
4. 确认 `GlobalConfig.asset` 的 `CodeMode`
5. 确认 `SceneName`

### UI 不显示

1. 看 `EntryEvent3_InitStartBaseClient` 是否执行
2. 看 `YIUIMgrComponent.Initialize()` 是否成功
3. 看 `UIRoot` 是否存在或加载成功
4. 看事件是否命中正确 `SceneType`
5. 看 YIUI 绑定和 prefab

### 改了代码但还是旧逻辑

1. `F6`
2. 检查 `Packages/cn.etetet.loader/Bundles/Code`
3. 仅 hotfix 改动可尝试 `F7`
4. 涉及 CodeMode / 配表 / 生成代码时，通常还要刷新或重新生成

## 关键文件

- `Packages/cn.etetet.loader/Scenes/Init.unity`
- `Packages/cn.etetet.loader/Resources/GlobalConfig.asset`
- `Packages/cn.etetet.core/Scripts/Model/Share/Entry.cs`
- `Packages/cn.etetet.core/Scripts/Model/Share/FiberInit_Main.cs`
- `Packages/cn.etetet.core/Scripts/Core/Share/Entity/Entity.cs`
- `Packages/cn.etetet.core/Scripts/Core/Share/World/EventSystem/EventSystem.cs`
- `Packages/cn.etetet.loader/Scripts/Loader/Client/CodeLoader.cs`
- `Packages/cn.etetet.loader/Editor/Helper/AssemblyTool.cs`
- `Packages/cn.etetet.yiuiluban/Scripts/Model/Share/Config/LubanConfigLoader.cs`
- `Packages/cn.etetet.yiuilubangen/Scripts/Hotfix/Server/LubanServerLoaderInvoker.cs`
- `Packages/cn.etetet.yiuilubangen/Scripts/HotfixView/Client/LubanClientLoaderInvoker.cs`
- `Packages/cn.etetet.yiuiframework/Scripts/HotfixView/Client/System/UIMgr/YIUIMgrComponentSystem_Initialize.cs`
- `Packages/cn.etetet.startbase/Scripts/HotfixView/Client/EntryEvent3_InitStartBaseClient.cs`
- `Packages/cn.etetet.startbase/Scripts/Hotfix/Client/LocalSceneHelper.cs`

## 一句话总结

- 这是一个以 `Packages/cn.etetet.*` 为主体的 ET 模板工程；默认按树状 Entity、静态 System、事件驱动、单线程异步、Luban/YIUI 生成代码只读、Numeric/Actor/AI 走框架既定模式来开发。

### 注释规范

- `Model` 和 `ModelView` 中手写的 Entity、Component 数据字段和属性用简短的 XML 注释说明用途，必要时注明编号含义、集合键值或特殊状态，中文末尾不加句号
- C# 新增或改动的函数，按项目规范补充 XML 注释，优先使用 `/// <summary>`。
- 该要求同时适用于 `private`/局部职责 helper、重构时新拆出的承接函数、以及容易被误判为“实现细节”的桥接入口；不要只给 `public` 方法补注释。
- 如果一个函数是在本次改动中新增，或本次改动显著改变了它的职责/行为边界，则视为“需要补注释”，不能因为文件里已有旧代码风格而跳过。
- 需要说明入参、返回值或泛型约束时，补充 `param`、`returns`、`typeparam`。
- 注释应描述职责和行为边界，不写无信息量的逐行翻译式注释。

