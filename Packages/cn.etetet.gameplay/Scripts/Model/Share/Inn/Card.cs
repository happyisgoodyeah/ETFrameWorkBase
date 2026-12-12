namespace ET
{
    /// <summary>一张拥有独立身份的卡牌</summary>
    [ChildOf(typeof(CardCollectionComponent))]
    public sealed class Card : Entity, IAwake, ISerializeToEntity
    {
        public int ConfigId { get; set; }
    }
}
