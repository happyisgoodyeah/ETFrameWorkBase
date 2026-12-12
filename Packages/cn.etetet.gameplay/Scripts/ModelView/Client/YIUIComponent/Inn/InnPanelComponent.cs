using System.Collections.Generic;
using UnityEngine;

namespace ET.Client
{
    /// <summary>社区地图及当前浮窗的交互状态</summary>
    public partial class InnPanelComponent : Entity, ILateUpdate, IYIUIClose
    {
        public EntityRef<GameProgressComponent> Game;
        public EntityRef<InnRoomPopupComponent> Room;
        public EntityRef<InnCardItemComponent> DragPreview;
        public List<EntityRef<InnCardItemComponent>> HandCards = new();
        public List<EntityRef<InnPlaceItemComponent>> Pins = new();
        public List<EntityRef<InnPlaceItemComponent>> Entries = new();
        public long DistrictId;
        public long SiteId;
        public long SelectedCardId;
        public int CardLayer;
        public int SlotLayer;
        public int HandLayer;
        public bool DirectoryOpen;
        public bool JournalOpen;
        public bool Busy;
        public Font Font;
    }
}
