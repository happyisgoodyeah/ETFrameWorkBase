# 当前项目结构与代码设计审查

> 本文是原工程的历史参考资料。空模板的实际入口、配表和业务包状态见根目录 README。

审查日期：2026-11-22  
审查对象：当前工作区，包括已修改和未跟踪的源码、资源与配置  
方式：目录及程序集静态检查、关键调用链审查、配置数据检查、独立精确覆盖求解、解决方案构建验证  
本次未修改 C#、预制体、配置表或生成代码，仅新增此分析报告

## 范围与验证结论

本轮重点检查 `cn.etetet.gamebase`、`cn.etetet.gameplay`、`cn.etetet.startbase` 的业务与装配，以及 ET 启动/事件/实体生命周期、YooAssets 加载、Luban 配置和 YIUI 调用边界。三个项目包共 134 个 C# 文件（包括生成文件）；目录与程序集检查覆盖全项目，源码深读集中于关键执行链，未逐行审计所有第三方实现

- Unity 为 2022.3.62f3c1，GlobalConfig 的 CodeMode=1 对应 Client，SceneName=Game
- 当前主要业务是拼图，旧 statesync / yiuistatesync 包不在当前目录
- 20 个 Grid 配置全部通过尺寸/格数/面积和资源路径检查
- 独立精确覆盖回溯求解结果为 20/20 可解，允许四种离散旋转并要求全部拼图恰好覆盖全部可放置格
- 自定义玩法资源的脚本/嵌套预制体 GUID 检查未发现缺失引用，未发现 Assets/Packages 内重复 GUID
- Assets/DefaultVolumeProfile.asset 的 201、616 行有两个未在当前 Assets、Packages 和 Library/PackageCache 找到的脚本 GUID，应随渲染管线版本一致性一起处理；未宣称已在 Unity 中复现渲染故障
- `dotnet build ET.sln --no-restore --nologo -v:quiet -m:1` 失败，4 个错误：三个 MSB3202、一个 CS2001，均指向已删除的 StateSync 内容
- 没有在本轮运行 Unity PlayMode、F6 或移动端实机，因此视觉、输入和在途资源问题依据代码与当前数据推导，具体表现仍需对应运行用例验证

优先级用于安排修复：P1 为优先处理的可靠性问题，P2 为条件缺陷、边界或架构风险，P3 为维护与复杂度问题。每条单独标注证据性质，条件缺陷不表示本轮已现场复现

共 32 条：7 条 P1，23 条 P2，2 条 P3

## 当前结构

| 层/包 | 当前职责 | 观察 |
|---|---|---|
| cn.etetet.core | Entity 树、Fiber、事件、计时器、网络、序列化 | Core 本身未发现反向程序集依赖 Model；目录名不等于程序集层 |
| cn.etetet.loader | Unity 入口、四层 DLL 编译/加载、模式切换 | F6 与 dotnet 解决方案是不同构建路径 |
| cn.etetet.startbase | 四层宿主 asmdef、启动装配、当前场景持有者 | 宿主引用当前玩法 Runtime，影响独立复用 |
| cn.etetet.gamebase | 存档基础服务、资源定位、编辑器工具 | 存档可靠性与玩法路径耦合是重点 |
| cn.etetet.gameplay | 拼图模型/逻辑/表现、输入、UI、进度和图鉴 | 模型树合理，状态正确性分散在多个调用方 |
| cn.etetet.yiuiluban / yiuilubangen | 配置工具、加载、生成数据 | 作者工具未完整覆盖主题字段 |
| cn.etetet.yiuiframework / yiuiyooassets | UI 和资源桥接 | 需按返回值语义评估打开/失败边界 |
| GamePlay Runtime | MonoBehaviour、authoring 标记、布局常量 | 属于 AOT 部分，不随 F7 更新 |

```text
根 Scene（Game）
├─ Timer / CoroutineLock / ObjectWait 等基础设施
├─ SaveManagerComponent
│  └─ SaveIndexComponent
│     └─ SaveSlot
│        ├─ SaveDataHeaderComponent
│        └─ SaveDataRoot
│           ├─ LevelProgressSaveDataComponent
│           └─ PuzzleArchiveSaveDataComponent
├─ YIUIMgrComponent / UI 树
└─ CurrentScenesComponent
   └─ 当前 Scene（Current，Unity 资源名 Test）
      ├─ ResourcesLoaderComponent
      ├─ InputComponent / DragInteractionStateComponent
      ├─ PuzzleSceneRoot
      └─ Grid
         ├─ GridView / LevelView
         ├─ Slot（棋盘格）
         │  └─ SlotView / GridSlotStateComponent
         └─ Puzzle
            ├─ PuzzleView / PuzzleDragComponent
            └─ Slot（形状格）
               └─ SlotView
```

启动与关卡主链：

```mermaid
flowchart TD
  A[Init / CodeLoader] --> B[Entry 加载配置]
  B --> C[FiberInit 与 EntryEvent1/2/3]
  C --> D[基础装配与存档初始化]
  D --> E[业务存档加载]
  E --> F[准备 Test 场景与打开主菜单]
  F --> G[选择关卡]
  G --> H[创建 Grid 与表现]
  H --> I[创建棋盘 Slot 与 Puzzle]
  I --> J[确认全部表现成功并 IsReady]
  J --> K[GameView 与输入]
  K --> L[摆放提交与完成判断]
  L --> M[保存进度与等待特效]
  M --> N[销毁关卡并返回选关]
```

## 逐项发现

### 1. [P1] Unity 版本与包版本、锁文件和缓存不一致

性质：工程配置缺陷

位置：[manifest.json](D:/unityproject/ET9FrameWork/FrameWork/Packages/manifest.json:34)、[packages-lock.json](D:/unityproject/ET9FrameWork/FrameWork/Packages/packages-lock.json)、[ProjectVersion.txt](D:/unityproject/ET9FrameWork/FrameWork/ProjectSettings/ProjectVersion.txt:1)

**证据**：项目固定 Unity 2022.3.62f3c1，manifest 请求 URP 17.0.3 和 UGUI 2.0.0；Library/PackageCache 实际是 URP 14.0.12、UGUI 1.0.0。锁文件的 URP 主版本写成 17.0.3，依赖仍指向 Core RP / ShaderGraph 14.0.12。

**触发与影响**：新机器检出、清理缓存、重新解析 UPM 依赖或正式打包。当前缓存与声明依赖不是同一套环境，现有机器能运行不能证明可重建；URP 17 属于 Unity 6 系列，需要先统一编辑器与包版本

**修正方向**：确定继续使用 2022.3 还是完整升级 Unity，使用对应受支持的包版本并由 Unity 重新解析锁文件，在干净环境验证。不要手改锁文件版本号

### 2. [P1] 资源加载期间销毁加载器会漏掉句柄释放

性质：条件触发缺陷

位置：[ResourcesLoaderComponentSystem.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.yooassets/Scripts/HotfixView/Client/ResourcesLoaderComponentSystem.cs:48)

**证据**：LoadAssetAsync 在两次 await 后直接使用 self，且等待 handler.Task 完成后才把句柄加入 handlers。Destroy 只遍历已经登记的句柄，LoadAllAssetsAsync 和 LoadSceneAsync 有相同模式。

**触发与影响**：资源仍在加载时退出关卡或切换场景；等待资源锁时所属场景已销毁。未登记的在途句柄绕过销毁流程，完成后再写回已经销毁的组件，造成资源引用泄漏或对失效实体继续操作。上层检查 Grid 的 EntityRef 无法释放这里遗漏的句柄

**修正方向**：在加载器边界管理在途句柄所有权，跨 await 复查 EntityRef；组件销毁及失败路径都确定释放各句柄一次

### 3. [P1] 保存直接覆盖三个正式文件，没有原子提交

性质：持久化设计缺陷

位置：[SaveManagerComponentSystem.File.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gamebase/Scripts/Hotfix/Share/Save/SaveManagerComponentSystem.File.cs:63)

**证据**：WriteSlotAsync 依次 WriteAllBytesAsync(data.bytes)、写 header.json、写 index.json；SaveIndexAsync 也直接覆盖正式文件。

**触发与影响**：写盘中退出进程、移动端被系统终止、磁盘写入失败。上一次成功存档可能被截断，新数据、旧头文件和索引可能属于不同保存批次；从头文件重建索引不能恢复被覆盖的数据

**修正方向**：把完整快照先写入临时文件，校验完成后原子替换，并为三个文件定义统一提交版本或单一提交入口；明确保留上一份成功数据

### 4. [P1] 首次建档先持久化不完整业务数据

性质：条件触发缺陷

位置：[SaveManagerComponentSystem.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gamebase/Scripts/Hotfix/Share/Save/SaveManagerComponentSystem.cs:90)、[GameplaySaveHelper.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Scripts/Hotfix/Share/Save/GameplaySaveHelper.cs:175)

**证据**：CreateSaveAsync 创建空 SaveDataRoot 后立即保存；随后 CreateGameplayDataRootAsync 才添加关卡进度和图鉴组件，并进行第二次保存，而且未检查第二次保存返回值。

**触发与影响**：第一次写入成功、第二次写入前进程中断，或第二次写入失败。磁盘存在默认槽位，但缺少必需业务组件。下次加载会记录缺失并返回 null，创建分支也不会为这个已存在槽位重新建立正确数据

**修正方向**：在第一次持久化前完成业务数据构造和校验，以一个完整建档操作提交；失败时不要留下已发布的半成品槽位

### 5. [P1] 通关保存失败缺少状态出口

性质：条件触发缺陷

位置：[GridSystem.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Scripts/Hotfix/Client/PuzzleCore/GridSystem.cs:110)、[PuzzleLevelCompleted_SaveAndReturnSelect.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Scripts/HotfixView/Client/Save/PuzzleLevelCompleted_SaveAndReturnSelect.cs:14)

**证据**：TryPublishCompletion 先设置 CompletionPublished=true 冻结交互。保存若返回失败，handler 只记日志后仍销毁 Grid、返回选关；保存若抛 I/O 异常，则 AEvent.Handle 吞掉异常，后续收尾完全不执行。

**触发与影响**：通关时写盘失败或保存校验拒绝。分别出现进度未可靠落盘却显示已通关，或者棋盘一直冻结且没有失败反馈。进度列表已经在内存修改，会进一步掩盖落盘失败

**修正方向**：把通关确认、保存中、保存失败和已提交的状态放在一个明确流程中；异常与失败结果都必须进入可见的失败出口，并支持用户重试

### 6. [P1] 业务存档加载失败仍继续进入游戏

性质：确定实现缺陷

位置：[AppStartInitFinish_EnterPuzzle.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Scripts/HotfixView/Client/AppStartInitFinish_EnterPuzzle.cs:11)、[SelectLevelViewComponentSystem.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Scripts/HotfixView/Client/YIUISystem/GameMainPanel/SelectLevelViewComponentSystem.cs:53)、[MainArchiveViewComponentSystem.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Scripts/HotfixView/Client/YIUISystem/Archive/MainArchiveViewComponentSystem.cs:38)

**证据**：这些入口 await LoadGameplaySaveAsync 后都不检查返回数据。选关缺进度时默认首关解锁，图鉴缺数据时显示空列表。

**触发与影响**：已有槽位缺组件、默认数据文件缺失或其他导致加载返回 null 的状态。持久化故障被表现成新玩家或空图鉴，启动继续成功；玩家直到通关保存时才发现状态不正确

**修正方向**：启动入口明确要求业务存档加载成功；缺失结构在边界暴露并展示失败原因，UI 读取已确认成功的业务状态

### 7. [P1] 场景加载失败仍发布切换成功

性质：确定实现缺陷

位置：[SceneChangeStart_LoadPuzzleScene.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Scripts/HotfixView/Client/SceneChangeStart_LoadPuzzleScene.cs:14)、[LocalSceneHelper.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.startbase/Scripts/Hotfix/Client/LocalSceneHelper.cs:20)、[ResourcesLoaderComponentSystem.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.yooassets/Scripts/HotfixView/Client/ResourcesLoaderComponentSystem.cs:87)

**证据**：场景 handler catch 后只记日志；加载器等待 Task 后没有检查 Status。YooAssets 的 Task 完成表示操作结束，失败也 SetResult。LocalSceneHelper 无条件发 SceneChangeFinish、Wait_SceneChangeFinish 和 EnterMapFinish。AEvent 和 PublishAsync 也会吸收异常。

**触发与影响**：场景包损坏、资源地址错误或场景加载失败。逻辑场景和 UI 进入新阶段，Unity 场景却没有成功切换；后续点击只记录未就绪，或创建等待到超时

**修正方向**：必需场景加载使用有结果的强约束主链，在资源边界检查 Status / LastError；成功后才发布通知事件

### 8. [P2] ET.sln 仍引用已删除的 StateSync 工程

性质：已执行验证的工程缺陷

位置：[ET.sln](D:/unityproject/ET9FrameWork/FrameWork/ET.sln:35)、[Publish-linux-x64.ps1](D:/unityproject/ET9FrameWork/FrameWork/Scripts/Publish-linux-x64.ps1:2)

**证据**：解决方案引用 statesync/DotNet~/Model、Hotfix、App 三个不存在的 csproj，并保留旧编辑器工程。执行 dotnet build ET.sln --no-restore 得到三个 MSB3202 和一个旧 InitHelper.cs 的 CS2001。

**触发与影响**：使用当前 ET.sln 构建，或执行依赖它的 Linux 发布脚本。解决方案构建确定失败。这不等于已经证明 Unity F6 编译失败，两条构建路径需要分开判断

**修正方向**：明确当前是否保留服务端构建；清理失效的解决方案条目并重新生成 Unity 工程引用。需要服务端时建立实际存在的入口和构建工程

### 9. [P2] 存档读写删除没有串行化和异步生命周期保护

性质：条件触发缺陷

位置：[SaveManagerComponentSystem.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gamebase/Scripts/Hotfix/Share/Save/SaveManagerComponentSystem.cs:108)、[SaveManagerComponentSystem.File.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gamebase/Scripts/Hotfix/Share/Save/SaveManagerComponentSystem.File.cs:63)

**证据**：SaveAsync、LoadSaveAsync、DeleteSaveAsync 没有槽位锁或操作队列，跨 File await 后直接使用 SaveSlot、SaveManager 和索引引用；各槽位还共用一个 index.json。

**触发与影响**：同槽位连续保存，保存未完成时删档，两个加载同时挂载数据，或根场景在读盘期间销毁。文件占用异常、旧快照覆盖新快照、删除后重新生成文件、同槽位出现多个数据根，或异步继续使用已释放实体。单线程 ET 仍会在 await 处交错

**修正方向**：在存档服务入口按槽位串行化，索引提交也协调顺序；保存用固定快照，跨 await 复查 EntityRef，删除明确等待或取消在途操作

### 10. [P2] 槽位标识直接成为文件路径和递归删除目标

性质：边界缺陷

位置：[SaveManagerComponentSystem.File.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gamebase/Scripts/Hotfix/Share/Save/SaveManagerComponentSystem.File.cs:214)、[SaveManagerComponentSystem.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gamebase/Scripts/Hotfix/Share/Save/SaveManagerComponentSystem.cs:202)

**证据**：GetSlotDirectory 直接 Path.Combine(root, slotId)，CreateSaveAsync 和存档头校验只判断空值，DeleteSlotDirectory 直接递归删除。

**触发与影响**：调用方传入 '.'、'..'、含目录分隔符或绝对路径的槽位 id；从异常索引读入相同值。存档可能写出槽位目录范围；例如 '.' 会把整个存档根目录当成一个槽位，删除该槽位会涉及其他槽位

**修正方向**：在创建与外部数据读取边界限制槽位 id 为独立标识，验证解析后的完整路径严格位于指定槽位目录；不要在每个内部函数重复补救

### 11. [P2] 读索引和重建头文件没有应用存档校验

性质：确定实现缺陷

位置：[SaveManagerComponentSystem.File.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gamebase/Scripts/Hotfix/Share/Save/SaveManagerComponentSystem.File.cs:12)、[SaveManagerComponentSystem.File.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gamebase/Scripts/Hotfix/Share/Save/SaveManagerComponentSystem.File.cs:139)

**证据**：LoadIndexAsync 反序列化后直接 AttachIndex 并返回，初始化已建立的 ValidationDispatcher 没被使用；重建只检查头文件 SlotId 非空，未检查文件夹名、头、槽位、数据根之间的一致性。

**触发与影响**：索引能解析但字段缺失、重复槽位或头文件对应错误的数据目录。错误直到 UI 查询或保存时才出现，索引、头文件和实际数据可能被混用。数据根校验不能替代整份存档的身份一致性校验

**修正方向**：在读入边界一次验证索引结构、槽位唯一性和必要身份关系，再挂入运行时树；重建过程同样验证来源目录与头信息

### 12. [P2] DataVersion 只有正数检查，没有支持版本与迁移规则

性质：兼容性设计风险

位置：[SaveValidationHandlers.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gamebase/Scripts/Hotfix/Share/Save/SaveValidationHandlers.cs:26)、[LevelProgressSaveDataComponentSystem.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Scripts/Hotfix/Share/Save/LevelProgressSaveDataComponentSystem.cs:30)

**证据**：存档头、数据根和两个业务校验都只要求版本 > 0。Deserialize 的首关补齐不区分版本，也没有处理未来版本或组件结构迁移。

**触发与影响**：未来客户端创建的存档被旧客户端读取，或业务组件发生结构演进。不兼容版本仍被认为有效，并可能被旧程序再次保存，丢失新字段或产生不一致结构

**修正方向**：定义当前支持版本和有明确起止版本的迁移步骤；未来版本拒绝写入，已知旧版本完成迁移后再验证

### 13. [P2] 回退到已缓存默认槽位时没有同步 CurrentSlotId

性质：条件触发缺陷

位置：[GameplaySaveHelper.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Scripts/Hotfix/Share/Save/GameplaySaveHelper.cs:124)

**证据**：LoadSlotDataRootAsync 对已缓存的数据直接返回 saveSlot.GetDataRoot()，不会走 LoadSaveAsync 的 SetCurrentSlot。LoadCurrentOrDefaultAsync 回退到 default 后也不切换当前标识。

**触发与影响**：当前槽位不可用，同时 default 槽位已经在内存加载。加载返回默认数据，但 GetCurrentLevelProgress 和 SaveCurrentAsync 仍按旧 CurrentSlotId 查询或保存，读取结果与管理器状态分离

**修正方向**：使加载并选中槽位成为一个明确入口，所有成功返回分支同时更新当前槽位

### 14. [P2] F7 后存档校验仍使用旧 Hotfix handler 实例

性质：条件触发缺陷

位置：[SaveValidationDispatcherComponentSystem.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gamebase/Scripts/Hotfix/Share/Save/SaveValidationDispatcherComponentSystem.cs:14)、[CodeLoader.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.loader/Scripts/Loader/Client/CodeLoader.cs:123)

**证据**：校验器实例只在组件 Awake 时用 Activator 创建并缓存在字典。F7 更新 CodeTypes 和 CodeProcess 单例，现有 SaveValidationDispatcherComponent 没有重载入口。

**触发与影响**：修改存档校验逻辑、F6 后在运行中 F7。业务 System 已更新，存档验证却继续执行旧程序集中的实现，形成同一会话内的版本分裂

**修正方向**：让分发映射明确参与代码重载生命周期，或者通过会重建的分发单例持有 handler；重新生成时暴露重复注册

### 15. [P2] 系统时钟回拨会阻止合法旧存档保存

性质：条件触发缺陷

位置：[SaveValidationHandlers.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gamebase/Scripts/Hotfix/Share/Save/SaveValidationHandlers.cs:32)

**证据**：写盘前校验要求 header.CreateTime 和 UpdateTime 不得晚于 DateTime.Now。时间戳是展示与记录数据，不是持久化结构正确性的必要条件。

**触发与影响**：用户调整系统时间、设备自动校时，或跨设备迁移存档后的时钟差异。原来正常的存档在系统时间追上之前反复 ValidationFailed，并触发通关保存失败路径

**修正方向**：不要用可回拨墙上时钟作为拒绝保存的依据；持续时长使用单调时间，展示时间采用统一 UTC 记录

### 16. [P2] 本地场景切换可重入且事件不携带目标场景

性质：条件触发缺陷

位置：[LocalSceneHelper.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.startbase/Scripts/Hotfix/Client/LocalSceneHelper.cs:10)、[EventType.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.startbase/Scripts/Model/Share/EventType.cs:6)

**证据**：ChangeSceneAsync 没有切换锁或代次，跨 await 后不复查 currentScene；SceneChangeStart 无参数，handler 临时读取 root.CurrentScene()。

**触发与影响**：第一轮切换尚未完成时发起第二轮切换；当前启动只调用一次，因此该缺陷属于扩展使用时的条件风险。第一轮场景可能已被第二轮销毁却仍发布 Finish，加载或等待完成通知不能对应具体一次切换

**修正方向**：在切换入口串行化或明确取消旧代次，用确定的目标场景和转换标识执行主链，完成前复查生命周期

### 17. [P2] LoadSceneAsync 忽略 LoadSceneMode 参数

性质：确定 API 缺陷

位置：[ResourcesLoaderComponentSystem.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.yooassets/Scripts/HotfixView/Client/ResourcesLoaderComponentSystem.cs:87)

**证据**：扩展方法接收 loadSceneMode，却调用 package.LoadSceneAsync(location)，底层默认是 Single。当前玩法本来传 Single，因此现有首次启动不会因此出错。

**触发与影响**：任意调用方请求 Additive 加载。接口承诺与实际行为不一致，本该叠加加载的场景会替换已有场景

**修正方向**：把参数传到底层 API，并让缓存策略明确区分影响加载行为的参数

### 18. [P2] 取消拖拽把已放置拼图送回托盘

性质：确定行为缺陷

位置：[DragInteractionStateComponentSystem.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Scripts/HotfixView/Client/Input/DragInteractionStateComponentSystem.cs:82)、[PuzzleDragComponentSystem.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Scripts/HotfixView/Client/PuzzleCore/PuzzleDragComponentSystem.cs:273)

**证据**：PointerCancel 调用 RestoreInitialPosition，清除占用、设 Tray、坐标归零、旋转归零；代码已缓存 DragStartState / Anchor / WorldPosition，却不用于取消。

**触发与影响**：拖动已摆好的拼图时失焦、触点 Canceled、暂停或在真实 UI 上松手。一次系统取消或 UI 拦截撤销已有摆放，而 handler 的注释声称恢复拖拽起点

**修正方向**：取消恢复本次拖拽前的完整摆放状态；用户主动放弃拼图时才使用回托盘操作

### 19. [P2] RestoreDragStart 没有恢复棋盘占用

性质：确定 API 缺陷，当前入口未使用

位置：[PuzzleDragComponentSystem.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Scripts/HotfixView/Client/PuzzleCore/PuzzleDragComponentSystem.cs:251)

**证据**：函数清理预览占用后只恢复 Puzzle.State、Anchor 和位置，不重新 BindPuzzle。BeginDrag 已清除原有棋盘绑定。

**触发与影响**：把现有 RestoreDragStart 用作已放置拼图的撤销或取消处理。拼图显示已放置，棋盘却认为格子为空，其他拼图可以占用同一位置；直接替换取消 handler 的调用仍不能完整修复

**修正方向**：恢复放置数据和棋盘绑定作为一个不可分割的状态操作，成功后再恢复表现

### 20. [P2] 旋转和移动 Tween 同时控制位置

性质：条件触发表现缺陷

位置：[PuzzleViewSystem.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Scripts/HotfixView/Client/PuzzleCore/PuzzleViewSystem.cs:393)、[PuzzleDragComponentSystem.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Scripts/HotfixView/Client/PuzzleCore/PuzzleDragComponentSystem.cs:97)

**证据**：旋转 Tween 每帧 ApplyRotationKeepingOrigin，把原点固定回旋转开始时的世界坐标；BeginDrag 启动移动 Tween，却不完成或停止旋转 Tween。

**触发与影响**：点击旋转后，在 0.16 秒动画结束前立即开始拖拽。两条 Tween 交替修改 Transform.position，产生回跳、拖拽抖动和短暂的模型与碰撞体位置不一致；需要 Unity 中验证具体视觉幅度

**修正方向**：进入拖拽前完成模型对应的离散旋转，统一 Transform 的动画所有权

### 21. [P2] 托盘边距使用单格尺寸，多格拼图越出视口

性质：由当前数据可推导的布局缺陷

位置：[PuzzleLayoutConst.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Runtime/PuzzleCoreAuthoring/PuzzleLayoutConst.cs:30)、[PuzzleTrayHelper.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Scripts/HotfixView/Client/PuzzleCore/PuzzleTrayHelper.cs:17)、[Puzzle1002.prefab](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Resources/Puzzle/Puzzle1002.prefab:129)

**证据**：PuzzleHalfExtent 固定 1.5，托盘中心 x=可见半宽-1.5。Puzzle1002 当前宽度为 9、根缩放为 1，实际半宽为 4.5；Puzzle1003 也不是单格大小。

**触发与影响**：当前第一关的三格拼图在右托盘，或多格拼图在托盘旋转。按当前坐标公式，三格拼图外缘超出相机可见边界 3 个世界单位；相机变宽时托盘也贴着新边缘移动，问题不会消失

**修正方向**：按实际形状或渲染 bounds 计算每块拼图的左右上下边距，并按本关所有托盘对象范围拟合视口

### 22. [P2] 重叠拼图的命中顺序不跟随视觉层级

性质：条件触发输入缺陷

位置：[InputComponentSystem.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Scripts/HotfixView/Client/Input/InputComponentSystem.cs:378)、[PuzzleInputResolver.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Scripts/HotfixView/Client/PuzzleCore/PuzzleInputResolver.cs:89)

**证据**：输入采集 OverlapPointAll，解析器接受数组里首个 PuzzleView；表现的 BringToFront / RestoreVisualPriority 修改的是 SpriteRenderer.sortingOrder 和 sibling 顺序。两种顺序没有统一。

**触发与影响**：托盘旋转后拼图发生重叠，或动画过程中拼图互相遮挡。点击屏幕上最上面的拼图却可能操作下面的拼图

**修正方向**：在业务命中解析中按实际 SortingLayer、sortingOrder 和既定同层规则选择可交互目标

### 23. [P2] 拼图锚点使用最近邻和根节点回退，缺失结构也能被判就绪

性质：配置契约风险

位置：[PuzzleViewSystem.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Scripts/HotfixView/Client/PuzzleCore/PuzzleViewSystem.cs:486)、[SlotViewSystem.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Scripts/HotfixView/Client/PuzzleCore/SlotViewSystem.cs:86)、[AfterCreateGrid_CreateGridView.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Scripts/HotfixView/Client/PuzzleCore/AfterCreateGrid_CreateGridView.cs:81)

**证据**：FindBestSlotAnchorTransform 不限制距离、不确保一对一，只选择最近锚点；缺锚点时回退根 Transform。SlotView 检查只要求引用非空，多个 Slot 可以指向同一个 GameObject 并覆盖实体桥接。

**触发与影响**：Prefab 缺少某个形状锚点、增加装饰 BoxCollider、锚点改为嵌套或位置错误。当前多格 prefab 的嵌套槽位数量是正确的，未判定其已缺失。吸附、完全入格判断与视觉错位会被就绪检查放行，根本原因被回退逻辑掩盖

**修正方向**：在 authoring / 加载边界按格坐标建立精确的一对一锚点映射，缺失或重复立即失败；禁用碰撞体只针对明确标记的锚点

### 24. [P2] 放置和旋转入口没有维护完整模型约束

性质：模型 API 风险

位置：[PuzzlePlacementHelper.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Scripts/Hotfix/Client/PuzzleCore/PuzzlePlacementHelper.cs:179)、[PuzzleSystem.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Scripts/Hotfix/Client/PuzzleCore/PuzzleSystem.cs:91)

**证据**：ApplyPlacement 不清理原有占格；SetRotation / RotateClockwise 不约束 Placed 状态；Slot 版本的 CheckPlacement 不验证 originGridSlot 属于传入 Grid，也不验证 Puzzle 属于该棋盘。当前输入 handler 在外层自行清理和回退。

**触发与影响**：撤销、提示、自动恢复或其他新增调用直接使用这些公共 API。旧占格残留、跨棋盘绑定或模型状态与棋盘绑定分离；正确性依赖每个调用方重复记住隐含步骤

**修正方向**：收敛为明确的拖拽开始、提交、撤销、已放置旋转操作，由模型边界同时维护 Puzzle 状态、锚点与 Slot 绑定

### 25. [P2] Hotfix 数据创建必须依赖 HotfixView 存在并成功

性质：架构风险

位置：[PuzzleBootstrapHelper.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Scripts/Hotfix/Client/PuzzleCore/PuzzleBootstrapHelper.cs:46)、[PuzzleCoreEvent.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Scripts/Model/Client/PuzzleCore/PuzzleCoreEvent.cs:6)

**证据**：Hotfix 的创建主链每个阶段 Invoke PuzzleViewCreationCheck，唯一实现位于 HotfixView。Grid.IsReady 定义为 Unity 表现完成，而不是单纯模型创建完成。

**触发与影响**：独立测试模型、无 Unity 表现的数据创建、替换另一种表现实现。没有 View handler 就无法创建模型。程序集调用方向保持合法，但运行时业务能力被表现强绑定

**修正方向**：保留必要表现成功检查，移到客户端关卡装配主链；区分模型建立完成与可交互就绪，Hotfix 提供可独立运行的数据操作

### 26. [P2] GameBase 通用资源定位器硬编码 Gameplay

性质：已存在的架构边界问题

位置：[ResourceLocationHelper.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gamebase/Scripts/Model/Share/ResourceLocationHelper.cs:8)

**证据**：ResourceLocationHelper 的资源根固定 cn.etetet.gameplay/Resources，所有路径强制补 .prefab；外部完整资源路径也可能被拼进该业务根。

**触发与影响**：另一个玩法包复用 GameBase，或定位非 prefab 类型资源。基础包的通用接口携带当前拼图项目语义，迁移基础层时仍必须修改其业务路径

**修正方向**：通用资源定位保留明确完整地址或由调用边界提供根路径；玩法的相对路径约定放在 Gameplay

### 27. [P2] StartBase 宿主程序集反向绑定 Gameplay 的 AOT 程序集

性质：模块化设计风险

位置：[ET.Model.asmdef](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.startbase/Runtime/Model/ET.Model.asmdef:6)、[ET.Hotfix.asmdef](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.startbase/Runtime/Hotfix/ET.Hotfix.asmdef:6)、[GamePlay.asmdef](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Runtime/GamePlay.asmdef:1)

**证据**：StartBase 提供的四层宿主 asmdef 都直接引用 GamePlay。GamePlay 包在 package.json 依赖 StartBase，而 StartBase 的包声明没有说明 Gameplay 这一必需引用。Model / Hotfix 又通过这个 Unity Runtime 程序集访问 PuzzleLayoutConst。

**触发与影响**：只安装启动基础包、移除拼图玩法包或创建另一款使用 StartBase 的项目。宿主编译仍要求当前玩法 Runtime 程序集，模块不能按包声明独立安装。这里没有发现实际 C# 程序集环依赖，不应把它误报成编译循环

**修正方向**：由项目级装配管理玩法引用，保持基础包依赖闭合；共享布局数值使用独立轻量契约，避免纯数据层必须引用包含 MonoBehaviour 的整个玩法 Runtime

### 28. [P2] 编辑器烘焙关卡对象与运行时再次创建对象冲突

性质：工具与运行时契约缺陷

位置：[GridConfigAuthoring.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Runtime/PuzzleCoreAuthoring/GridConfigAuthoring.cs:311)、[GridViewSystem.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Scripts/HotfixView/Client/PuzzleCore/GridViewSystem.cs:19)、[SlotViewSystem.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Scripts/HotfixView/Client/PuzzleCore/SlotViewSystem.cs:60)

**证据**：GenerateLevelFromWorkbook 向 Grid 的 SlotTransform、PuzzleTransform 填入实际槽位和拼图。运行时实例化 Grid 后再创建 Grid Slot 和 PuzzleView，不清理或绑定 prefab 已有的关卡对象。

**触发与影响**：使用现有“从配表生成关卡”工具后保存为运行时引用的 Grid prefab；当前配置的 Grid1001 仍是空结构，因此不是所有现有关卡已发生重复。一个预制体里烘焙的关卡对象与 ET 新建对象重复，造成额外渲染和碰撞体，且烘焙对象没有正确运行时实体归属

**修正方向**：明确 Grid prefab 只承载结构，预览对象不入运行时资源；若支持烘焙关卡则运行时按模型绑定已有对象，不重复创建

### 29. [P2] Grid authoring 没有覆盖新主题字段

性质：配置工具缺陷

位置：[GridConfigAuthoring.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Runtime/PuzzleCoreAuthoring/GridConfigAuthoring.cs:505)、[GridConfigAuthoring.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Runtime/PuzzleCoreAuthoring/GridConfigAuthoring.cs:982)、[GridConfig.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.yiuilubangen/CodeMode/Model/Client/LubanGen/Config/GridConfig.cs:75)

**证据**：GridConfig 已有 ThemeScenePrefabPath、ThemeUIPrefabPath、PlacementEffectPrefabPath，authoring 的记录类型、Excel 读取和复制行仍只覆盖旧字段，输出止于 SlotList。

**触发与影响**：用 authoring 创建或往返编辑完整关卡配置。工具无法携带主题资源配置，也不能完整还原运行时关卡。是否擦除表中已有主题列取决于粘贴方式，不能断言每次复制必然清空

**修正方向**：让作者工具使用与表结构一致的完整字段模型，并加入导出字段覆盖检查；不修改 Luban 生成文件

### 30. [P2] 业务状态与持久化缺少可重复回归验证

性质：验证体系缺口

位置：[PuzzlePlacementHelper.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Scripts/Hotfix/Client/PuzzleCore/PuzzlePlacementHelper.cs:17)、[SaveManagerComponentSystem.File.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gamebase/Scripts/Hotfix/Share/Save/SaveManagerComponentSystem.File.cs:63)

**证据**：gamebase、gameplay、startbase 未发现业务测试程序集或回归用例；现有测试搜索结果来自第三方包。关卡可解性和字段一致性也未集成到配置导出检查。

**触发与影响**：修改拖拽、保存、资源生命周期或配置表结构。编译通过无法验证取消回退、占格一致性、文件中断和在途加载释放。当前明显问题容易反复出现

**修正方向**：先补有价值的场景：四方向放置、旋转失败恢复、取消原摆放、保存中断/失败/并发、加载中退出、字段导出一致性；不要为简单空 helper 堆测试

### 31. [P3] 工具职责过度集中，同时存在无状态组件和无效必需结构

性质：职责与复杂度问题

位置：[GridConfigAuthoring.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Runtime/PuzzleCoreAuthoring/GridConfigAuthoring.cs:233)、[GridSlotStateComponent.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Scripts/Model/Client/PuzzleCore/GridSlotStateComponent.cs:7)、[SlotViewSystem.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.gameplay/Scripts/HotfixView/Client/PuzzleCore/SlotViewSystem.cs:78)

**证据**：GridConfigAuthoring 达 1496 行，包含 MonoBehaviour、CustomEditor、场景生成、行导出、ZIP/XML XLSX 读取器。GridSlotStateComponent 没有字段，Awake / Destroy 为空，只重复 Slot 的判定；GridView 强制 CompositeCollider2D，但新建 Slot 全设 usedByComposite=false，当前碰撞解析逐格处理。

**触发与影响**：配置工具继续演进、棋盘规模扩大或调整碰撞结构。一次小表结构修改涉及巨大文件和重复数据模型；每格额外挂空 Entity；存在被强制要求却不承担实际判定职责的结构

**修正方向**：保留轻量 authoring 标记，将编辑器操作和通用表读取移入 Editor；去掉无状态标记或赋予真实独立能力，统一明确的碰撞结构。不是要求把每个小职责拆一个类

### 32. [P3] 说明与启动基础设施仍混合旧网络模板和单机项目

性质：维护契约问题

位置：[AGENTS.md](D:/unityproject/ET9FrameWork/FrameWork/AGENTS.md:21)、[Entry.cs](D:/unityproject/ET9FrameWork/FrameWork/Packages/cn.etetet.core/Scripts/Model/Share/Entry.cs:58)、[Publish-linux-x64.ps1](D:/unityproject/ET9FrameWork/FrameWork/Scripts/Publish-linux-x64.ps1:12)

**证据**：说明仍称 ClientServer / StateSync 和无前缀 gamebase/gameplay；实际为 Client / Game，StateSync 包已不存在。Entry 将 NetServices 初始化直接注释掉，但保留 ping 协议依赖和网络模块；Linux 脚本仅寻找包下 Config，实际配置位于 yiuilubangen/Assets/LubanGen，并从调用 cwd 执行 cd ../。

**触发与影响**：按说明排障、复用框架、恢复联网或从不同工作目录执行发布脚本。开发和工具使用者对支持能力产生不同理解，服务端发布路径无法对应实际配置。单机关闭网络本身合理，问题在于修改落在共享入口且没有明确支持契约

**修正方向**：更新当前项目说明，将项目模式策略交给装配入口；明确保留、禁用或移除的服务端能力。若保留发布脚本，基于 PSScriptRoot 定位工程并复制实际配置目录

## 修复顺序与保留的设计

第一阶段先统一项目可重建环境，并修复资源在途所有权、完整建档与存档原子提交，以及启动/场景/通关三个主链的失败出口。这些影响启动、资源释放和用户数据，优先于目录重命名

第二阶段把拖拽取消、撤销和提交收敛到完整模型状态操作，统一 Tween 所有权，修复实际托盘边界，并验证重叠命中与锚点契约

第三阶段处理基础包依赖闭合、作者工具的字段模型与运行时预制体契约，清理失效构建入口和文档，再把有价值的验证纳入日常编译/导出流程

当前值得保留的设计：

- Grid → Puzzle / Slot 的树状归属和 View 作为 Component 的分工清晰
- 关卡创建主链多数跨 await 使用 EntityRef，并在失败时释放 Grid
- 数据生命周期事件后检查必需表现，避免把广播完成误认为表现成功，这个问题意识正确；需要进一步放到合适装配层
- 通关流程跨 await 复查 Grid / Scene，避免旧关卡收尾跳转覆盖新关卡
- 输入使用固定按压起点和 EntityRef，已经避免拖拽中随意换目标及直接持有旧实体地址
- 当前配置面积一致且全部可解，没有证据支持“现有表格导致关卡无法完成”的结论
- 未发现当前 Hotfix 直接编译调用 HotfixView，或需要为了单机拼图引入 Numeric、Actor Location、AI 的依据
- MonoBehaviour 用于帧动画和轻量 Unity 桥接可以合理存在，其 AOT 更新边界应明确

本报告不是通过增加大量 null 判断、自动补齐或静默重建来修复问题的建议。优先修正创建、持久化、状态转换和调用边界；外部存档、资源加载结果与作者工具产物才是需要明确校验的边界

## 用户标注复核与处理记录

- 第 5 条已按用户要求处理：保存返回失败时记录错误并停止自动收尾；保存抛出的异常在通关 handler 边界记录后结束，不继续抛出或自动返回选关，保留当前关卡
- 第 8 条已修复：移除 ET.sln 中三个已删除的 StateSync DotNet 工程、旧编辑器工程及其配置和分组引用。解决方案构建通过，0 警告、0 错误，所有剩余项目路径存在
- 第 9 条按当前正常业务调用链降为通用 API 的扩展风险：建档和保存顺序 await，通关只发布一次，业务没有调用 DeleteSaveAsync，本轮不增加锁或操作队列
- 第 20 条细化：正式拖拽期间点击旋转会被阻止；松手后的落位移动 Tween 不受该限制，开始拖拽也未处理尚未结束的旋转 Tween，因此关注的是动画交叠，而不是正式拖拽中任意旋转
- 第 25 条仅提出方案：Hotfix 完成模型创建，HotfixView 主链按顺序发布现有实体生命周期事件、直接检查表现，再确认可交互就绪；本轮不重构
- 第 27 条澄清：名为 StartBase 的 Runtime 程序集没有 GamePlay 引用。相关引用位于 startbase 包中承载业务代码的 ET.Model、ET.Hotfix、ET.ModelView、ET.HotfixView 宿主程序集，不表示 StartBase 启动类直接调用拼图逻辑
- 第 29 条用户表示暂时不需要，本轮不补充主题字段
- 通关 handler 使用真实源文件完成四种隔离验证：失败结果、I/O 异常、保存成功、保存等待期间场景释放，均通过。该验证不代替 Unity PlayMode 或 F6
- 用户最新确认 RestoreInitialPosition 才是正确恢复语义，取消手势和非法落点已恢复使用该方法：清除占格、回最初托盘位置并重置朝向。此前将取消回托盘列为第 18 条行为缺陷的判断撤回，按当前玩法既定规则处理
- 用户要求移动期间禁止旋转，点击入口已阻止正式拖拽和有效但尚未完成的移动 Tween；移动结束后恢复旋转。真实放置算法及相关输入 handler 的隔离验证通过，包括预览清理、原摆放绑定、非法落点与移动旋转限制
- AGENTS.md 已更新为 Client / Game、当前 startbase/gamebase/gameplay 包名、实际启动入口及组件装配
- 锚点异常按用户确认的正常资源前提暂不处理；Hotfix/HotfixView 装配调整仍是待讨论方案，本轮未重构
