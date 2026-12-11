# ETFramework

Unity 2022.3.62f3c1 单机客户端模板，包含 ET、YIUI、YooAssets、Luban、HybridCLR 及通用 gamebase。

## 启动和接入玩法

1. 用指定版本的 Unity 打开工程，等待包解析和脚本编译完成。
2. 从 ET/Excel/ExcelExporter 导出配置，再用 F6 编译四层热更程序集。
3. 打开 Packages/cn.etetet.loader/Scenes/Init.unity 并运行。模板初始化存档管理器和 YIUI，默认不打开业务面板。
4. 在 cn.etetet.gameplay 的 HotfixView/Client 下为 SceneType.Game 注册 AppStartInitFinish 处理器，接入新游戏的首场景或界面。

保留 GamePlay 程序集和各层 asmref。Runtime 中的 AssemblyInfo.cs 让空业务包仍能产出宿主需要引用的程序集。通用代码放在 cn.etetet.gamebase。

## 资源与数据

- 配置保留 AI、Unit 和通用音频，源表修改后通过导表工具生成代码和二进制配置
- 新玩法资源按需在 Assets/AssetBundleCollectorSetting.asset 中增加收集项
- 当前产品名为 ETFramework，应用标识为 com.test.etframework。发行前按目标产品设置，避免多个游戏共用存档目录
- 真机发行时按目标平台重新构建 YooAssets 资源包、HybridCLR 和 AOT 产物
