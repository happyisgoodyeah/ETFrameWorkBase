using System;

namespace ET
{
    [EntitySystemOf(typeof(SaveManagerComponent))]
    public static partial class SaveManagerComponentSystem
    {
        /// <summary>
        /// 初始化存档管理器运行时状态
        /// </summary>
        /// <param name="self">存档管理器</param>
        [EntitySystem]
        private static void Awake(this SaveManagerComponent self)
        {
            self.SaveRootDirectory = string.Empty;
            self.GameVersion = string.Empty;
            self.CurrentSlotId = string.Empty;
            self.IsInitialized = false;
        }

        /// <summary>
        /// 清理存档管理器运行时状态
        /// </summary>
        /// <param name="self">存档管理器</param>
        [EntitySystem]
        private static void Destroy(this SaveManagerComponent self)
        {
            self.SaveRootDirectory = string.Empty;
            self.GameVersion = string.Empty;
            self.CurrentSlotId = string.Empty;
            self.IsInitialized = false;
        }

        /// <summary>
        /// 初始化存档管理器
        /// </summary>
        /// <param name="self">存档管理器</param>
        /// <param name="saveRootDirectory">存档根目录</param>
        /// <param name="gameVersion">游戏版本</param>
        /// <returns>初始化结果</returns>
        public static async ETTask<SaveResult> Initialize(this SaveManagerComponent self, string saveRootDirectory, string gameVersion)
        {
            if (saveRootDirectory.IsNullOrWhiteSpace())
            {
                Log.Error("存档根目录为空");
                return SaveResult.Failed;
            }

            self.SaveRootDirectory = saveRootDirectory;
            self.GameVersion = gameVersion ?? string.Empty;

            self.ResetValidationDispatcher();
            await self.LoadIndexAsync();

            SaveIndexComponent saveIndex = self.GetIndex();
            self.CurrentSlotId = saveIndex.CurrentSlotId;
            self.IsInitialized = true;
            self.InitializedTime = DateTime.Now;

            return SaveResult.Success;
        }

        /// <summary>
        /// 创建新存档槽位
        /// </summary>
        /// <param name="self">存档管理器</param>
        /// <param name="slotId">槽位标识</param>
        /// <param name="displayName">展示名称</param>
        /// <param name="slotType">槽位类型</param>
        /// <returns>新建的存档槽位</returns>
        public static ETTask<SaveSlot> CreateSaveAsync(
            this SaveManagerComponent self,
            string slotId = null,
            string displayName = null,
            SaveSlotType slotType = SaveSlotType.Manual)
        {
            return self.CreateSaveAsync(slotId, displayName, slotType, null);
        }

        /// <summary>初始化新槽位并写盘，成功后切换到新档</summary>
        public static async ETTask<SaveSlot> CreateSaveAsync(this SaveManagerComponent self,
            string slotId, string displayName, SaveSlotType slotType, Action<SaveDataRoot> initialize)
        {
            if (!self.CheckInitialized())
            {
                return null;
            }

            using var operation = await self.WaitForSlotOperation();
            SaveIndexComponent saveIndex = self.GetIndex();
            string finalSlotId = slotId.IsNullOrWhiteSpace() ? self.GenerateSlotId() : slotId;
            if (saveIndex.GetSlot(finalSlotId) != null)
            {
                Log.Error($"存档槽位已存在: {finalSlotId}");
                return null;
            }

            SaveSlot saveSlot = saveIndex.AddChild<SaveSlot, string, SaveSlotType>(finalSlotId, slotType);
            SaveDataHeaderComponent header = saveSlot.GetHeader();
            header.DisplayName = displayName.IsNullOrWhiteSpace() ? SaveConst.DefaultDisplayName : displayName;
            header.GameVersion = self.GameVersion;

            SaveDataRoot saveDataRoot = saveSlot.AddChild<SaveDataRoot, string>(finalSlotId);

            bool activated = false;
            try
            {
                initialize?.Invoke(saveDataRoot);
                activated = await self.ActivateSlotAsync(saveSlot, saveDataRoot, true);
                return activated ? saveSlot : null;
            }
            finally
            {
                if (!activated)
                {
                    saveSlot.Dispose();
                }
            }
        }

        /// <summary>
        /// 加载指定存档并释放上一槽位的数据，同槽重复加载会复用当前数据根
        /// </summary>
        /// <param name="self">存档管理器</param>
        /// <param name="slotId">槽位标识</param>
        /// <returns>完整存档数据根</returns>
        public static ETTask<SaveDataRoot> LoadSaveAsync(this SaveManagerComponent self, string slotId)
        {
            return self.LoadSaveAsync(slotId, null);
        }

        /// <summary>加载存档并在切档前保存初始化回调补入的旧档数据</summary>
        /// <param name="initialize">返回真表示数据根已修改，需要写盘</param>
        public static async ETTask<SaveDataRoot> LoadSaveAsync(this SaveManagerComponent self, string slotId, Func<SaveDataRoot, bool> initialize)
        {
            if (!self.CheckInitialized())
            {
                return null;
            }

            using var operation = await self.WaitForSlotOperation();
            SaveSlot saveSlot = self.GetSlot(slotId);
            if (saveSlot == null)
            {
                Log.Error($"存档槽位不存在: {slotId}");
                return null;
            }

            SaveDataRoot saveDataRoot = saveSlot.GetDataRoot();
            bool alreadyLoaded = saveDataRoot != null;
            if (!alreadyLoaded)
            {
                saveDataRoot = await self.ReadDataRootAsync(saveSlot);
                if (saveDataRoot == null)
                {
                    return null;
                }
                saveSlot.AddChild(saveDataRoot);
            }
            bool activated = false;
            try
            {
                bool modified = initialize?.Invoke(saveDataRoot) == true;
                activated = await self.ActivateSlotAsync(saveSlot, saveDataRoot, modified);
                return activated ? saveDataRoot : null;
            }
            finally
            {
                if (!activated && !alreadyLoaded)
                {
                    saveSlot.ClearDataRoot();
                }
            }
        }

        /// <summary>
        /// 保存当前槽位数据
        /// </summary>
        /// <param name="self">存档管理器</param>
        /// <returns>保存结果</returns>
        public static async ETTask<SaveResult> SaveCurrentAsync(this SaveManagerComponent self)
        {
            if (self.CurrentSlotId.IsNullOrWhiteSpace())
            {
                Log.Error("当前存档槽位为空");
                return SaveResult.SlotNotFound;
            }

            return await self.SaveAsync(self.CurrentSlotId);
        }

        /// <summary>
        /// 保存指定槽位，写盘后释放为本次保存临时读入的数据
        /// </summary>
        /// <param name="self">存档管理器</param>
        /// <param name="slotId">槽位标识</param>
        /// <returns>保存结果</returns>
        public static async ETTask<SaveResult> SaveAsync(this SaveManagerComponent self, string slotId)
        {
            if (!self.CheckInitialized())
            {
                return SaveResult.NotInitialized;
            }

            using var operation = await self.WaitForSlotOperation();
            SaveSlot saveSlot = self.GetSlot(slotId);
            if (saveSlot == null)
            {
                return SaveResult.SlotNotFound;
            }

            SaveDataRoot saveDataRoot = saveSlot.GetDataRoot();
            if (saveDataRoot != null)
            {
                return await self.WriteSlotAsync(saveSlot, saveDataRoot);
            }

            saveDataRoot = await self.ReadDataRootAsync(saveSlot);
            if (saveDataRoot == null)
            {
                return SaveResult.Failed;
            }
            saveSlot.AddChild(saveDataRoot);
            try
            {
                return await self.WriteSlotAsync(saveSlot, saveDataRoot);
            }
            finally
            {
                saveSlot.ClearDataRoot();
            }
        }

        /// <summary>
        /// 删除指定存档槽位
        /// </summary>
        /// <param name="self">存档管理器</param>
        /// <param name="slotId">槽位标识</param>
        /// <returns>删除结果</returns>
        public static async ETTask<SaveResult> DeleteSaveAsync(this SaveManagerComponent self, string slotId)
        {
            if (!self.CheckInitialized())
            {
                return SaveResult.NotInitialized;
            }

            using var operation = await self.WaitForSlotOperation();
            SaveSlot saveSlot = self.GetSlot(slotId);
            if (saveSlot == null)
            {
                return SaveResult.SlotNotFound;
            }

            string slotDirectory = self.GetSlotDirectory(slotId);
            saveSlot.Dispose();

            if (self.CurrentSlotId == slotId)
            {
                self.SetCurrentSlot(string.Empty);
            }

            self.DeleteSlotDirectory(slotDirectory);
            await self.SaveIndexAsync();
            return SaveResult.Success;
        }

        /// <summary>
        /// 获取存档索引组件
        /// </summary>
        /// <param name="self">存档管理器</param>
        /// <returns>存档索引组件</returns>
        public static SaveIndexComponent GetIndex(this SaveManagerComponent self)
        {
            return self.GetComponent<SaveIndexComponent>();
        }

        /// <summary>
        /// 获取指定存档槽位
        /// </summary>
        /// <param name="self">存档管理器</param>
        /// <param name="slotId">槽位标识</param>
        /// <returns>存档槽位</returns>
        public static SaveSlot GetSlot(this SaveManagerComponent self, string slotId)
        {
            return self.GetIndex()?.GetSlot(slotId);
        }

        /// <summary>
        /// 获取校验分发组件
        /// </summary>
        /// <param name="self">存档管理器</param>
        /// <returns>校验分发组件</returns>
        public static SaveValidationDispatcherComponent GetValidationDispatcher(this SaveManagerComponent self)
        {
            return self.GetComponent<SaveValidationDispatcherComponent>();
        }

        /// <summary>
        /// 重置校验分发组件
        /// </summary>
        /// <param name="self">存档管理器</param>
        private static void ResetValidationDispatcher(this SaveManagerComponent self)
        {
            if (self.GetValidationDispatcher() != null)
            {
                self.RemoveComponent<SaveValidationDispatcherComponent>();
            }

            self.AddComponent<SaveValidationDispatcherComponent>();
        }

        /// <summary>
        /// 检查存档管理器是否已经初始化
        /// </summary>
        /// <param name="self">存档管理器</param>
        /// <returns>是否已经初始化</returns>
        private static bool CheckInitialized(this SaveManagerComponent self)
        {
            if (self.IsInitialized)
            {
                return true;
            }

            Log.Error("存档管理器尚未初始化");
            return false;
        }

        /// <summary>按管理器串行执行槽位读写，避免切档期间释放仍在使用的数据根</summary>
        private static ETTask<CoroutineLock> WaitForSlotOperation(this SaveManagerComponent self)
        {
            return self.Root().GetComponent<CoroutineLockComponent>().Wait(typeof(SaveManagerComponent).FullName.GetLongHashCode(), self.InstanceId, 0);
        }

        /// <summary>提交目标槽位的数据和选档索引，成功后释放上一槽位的数据根</summary>
        private static async ETTask<bool> ActivateSlotAsync(this SaveManagerComponent self, SaveSlot slot, SaveDataRoot data, bool writeData)
        {
            string previousId = self.CurrentSlotId;
            if (writeData || previousId != slot.SlotId)
            {
                var index = self.GetIndex();
                // 写入目标档号，直到索引落盘才交接当前局的所有权
                index.CurrentSlotId = slot.SlotId;
                try
                {
                    if (writeData)
                    {
                        if (await self.WriteSlotAsync(slot, data) != SaveResult.Success) return false;
                    }
                    else
                    {
                        await self.SaveIndexAsync();
                    }
                }
                finally
                {
                    index.CurrentSlotId = previousId;
                }
            }
            self.SetCurrentSlot(slot.SlotId);
            if (previousId != slot.SlotId)
            {
                self.GetSlot(previousId)?.ClearDataRoot();
            }
            slot.IsDataLoaded = true;
            slot.LastLoadedTime = DateTime.Now;
            return true;
        }

        /// <summary>
        /// 设置当前槽位
        /// </summary>
        /// <param name="self">存档管理器</param>
        /// <param name="slotId">槽位标识</param>
        private static void SetCurrentSlot(this SaveManagerComponent self, string slotId)
        {
            self.CurrentSlotId = slotId ?? string.Empty;

            SaveIndexComponent saveIndex = self.GetIndex();
            if (saveIndex == null)
            {
                return;
            }

            saveIndex.CurrentSlotId = self.CurrentSlotId;
            saveIndex.UpdateTime = DateTime.Now;
        }

        /// <summary>
        /// 生成默认槽位标识
        /// </summary>
        /// <param name="self">存档管理器</param>
        /// <returns>槽位标识</returns>
        private static string GenerateSlotId(this SaveManagerComponent self)
        {
            return $"slot_{IdGenerater.Instance.GenerateId()}";
        }
    }
}
