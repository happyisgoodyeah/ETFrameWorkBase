namespace ET.Client
{
    /// <summary>绑定当前卡牌及其所在槽位，手牌的槽位为空</summary>
    public partial class InnCardItemComponent : Entity
    {
        /// <summary>卡面当前展示的卡牌实例</summary>
        public EntityRef<Card> Card;

        /// <summary>卡面所属槽位，手牌和预览为空</summary>
        public EntityRef<InnSlotItemComponent> Slot;
    }
}
