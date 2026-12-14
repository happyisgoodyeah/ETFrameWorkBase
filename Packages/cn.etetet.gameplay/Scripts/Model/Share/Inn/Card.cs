namespace ET
{
    /// <summary>一张拥有独立身份的卡牌</summary>
    [ChildOf(typeof(CardCollectionComponent))]
    public sealed class Card : Entity, IAwake, ISerializeToEntity
    {
        /// <summary>卡牌模板编号，同模板的卡牌各有独立实例 ID</summary>
        public int ConfigId { get; set; }
    }
}
