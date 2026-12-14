using System.Collections.Generic;

namespace ET.Client
{
    /// <summary>一个场所窗口持有可复用的行动槽与答复按钮</summary>
    public partial class InnRoomPopupComponent : Entity
    {
        /// <summary>按展示顺序复用的行动槽和家具格</summary>
        public List<EntityRef<InnSlotItemComponent>> Slots = new();

        /// <summary>当前对话复用的答复按钮</summary>
        public List<EntityRef<InnPlaceItemComponent>> Replies = new();
    }
}
