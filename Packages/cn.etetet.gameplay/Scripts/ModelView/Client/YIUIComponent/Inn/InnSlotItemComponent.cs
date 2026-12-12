namespace ET.Client
{
    /// <summary>槽位显示其当前占用卡的通用卡面</summary>
    public partial class InnSlotItemComponent : Entity
    {
        public EntityRef<ActionSite> Site;
        public int Key;
        public bool IsFurniture;
        public EntityRef<InnCardItemComponent> Occupant;
    }
}
