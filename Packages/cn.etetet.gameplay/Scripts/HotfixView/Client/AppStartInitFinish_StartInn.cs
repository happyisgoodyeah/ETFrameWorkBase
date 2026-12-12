using System;

namespace ET.Client
{
    [Event(SceneType.Game)]
    [FriendOf(typeof(SaveManagerComponent))]
    [FriendOf(typeof(GameProgressComponent))]
    public class AppStartInitFinish_StartInn : AEvent<Scene, AppStartInitFinish>
    {
        private const string SlotId = "inn_autosave";
        private const int FirstScenario = 1;

        /// <summary>基础装配就绪后打开旅馆专用槽位，首次进入时创建剧本并保存</summary>
        protected override async ETTask Run(Scene root, AppStartInitFinish args)
        {
            InnConfigHelper.Validate();
            EntityRef<Scene> sceneRef = root;
            var manager = root.GetComponent<SaveManagerComponent>();
            string current = manager.CurrentSlotId;
            string slotId = current != null && current.StartsWith("inn_run_", StringComparison.Ordinal) ? current : SlotId;
            var game = await OpenAsync(manager, slotId);
            root = sceneRef;
            if (root == null || game == null) return;
            Log.Info($"旅馆经营就绪，回合 {game.TurnNumber}，阶段 {game.Phase}");
            await EventSystem.Instance.PublishAsync(root, new InnGameReady { Game = game });
        }

        /// <summary>打开旅馆槽位并为新档创建首回合</summary>
        public static async ETTask<GameProgressComponent> OpenAsync(SaveManagerComponent manager, string slotId)
        {
            SaveDataRoot data;
            if (manager.GetSlot(slotId) == null)
            {
                SaveSlot slot = await manager.CreateSaveAsync(slotId, "旅馆经营", SaveSlotType.Auto);
                data = slot?.GetDataRoot();
            }
            else
            {
                data = await manager.LoadSaveAsync(slotId);
            }
            if (data == null)
            {
                throw new InvalidOperationException("无法打开旅馆经营存档");
            }

            // 存档管理器先创建空数据根，再由业务填充首局
            var game = data.GetComponent<GameProgressComponent>();
            if (game == null)
            {
                game = data.AddComponent<GameProgressComponent, int, uint>(FirstScenario, unchecked((uint)data.Id));
                EntityRef<GameProgressComponent> gameRef = game;
                await game.SaveProgressAsync();
                game = gameRef;
            }

            return game;
        }
    }
}
