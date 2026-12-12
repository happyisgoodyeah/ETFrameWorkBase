using System.Collections.Generic;

namespace ET.Client
{
    /// <summary>一个场所窗口持有可复用的行动槽与答复按钮</summary>
    public partial class InnRoomPopupComponent : Entity
    {
        public List<EntityRef<InnSlotItemComponent>> Slots = new();
        public List<EntityRef<InnPlaceItemComponent>> Replies = new();
    }
}
