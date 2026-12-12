namespace ET.Client
{
    /// <summary>绑定当前卡牌及其所在槽位，手牌的槽位为空</summary>
    public partial class InnCardItemComponent : Entity
    {
        public EntityRef<Card> Card;
        public EntityRef<InnSlotItemComponent> Slot;
    }
}
