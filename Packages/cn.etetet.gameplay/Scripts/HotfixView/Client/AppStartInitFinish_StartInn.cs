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

        /// <summary>打开旅馆槽位，首回合写盘成功后再切换到新局</summary>
        public static async ETTask<GameProgressComponent> OpenAsync(SaveManagerComponent manager, string slotId)
        {
            SaveDataRoot data;
            if (manager.GetSlot(slotId) == null)
            {
                SaveSlot slot = await manager.CreateSaveAsync(slotId, "旅馆经营", SaveSlotType.Auto, CreateGame);
                data = slot?.GetDataRoot();
            }
            else
            {
                data = await manager.LoadSaveAsync(slotId, InitializeEmptySave);
            }
            if (data == null)
            {
                throw new InvalidOperationException("无法打开旅馆经营存档");
            }

            return data.GetComponent<GameProgressComponent>();
        }

        /// <summary>兼容旧版先写入空数据根的存档</summary>
        private static bool InitializeEmptySave(SaveDataRoot data)
        {
            if (data.GetComponent<GameProgressComponent>() != null) return false;
            CreateGame(data);
            return true;
        }

        /// <summary>按首个剧本创建旅馆经营局</summary>
        private static void CreateGame(SaveDataRoot data)
        {
            data.AddComponent<GameProgressComponent, int, uint>(FirstScenario, unchecked((uint)data.Id));
        }
    }
}
