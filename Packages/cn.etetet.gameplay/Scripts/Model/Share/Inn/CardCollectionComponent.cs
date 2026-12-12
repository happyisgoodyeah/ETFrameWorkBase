namespace ET
{
    /// <summary>本局所有存续卡牌的容器</summary>
    [ComponentOf(typeof(GameProgressComponent))]
    public sealed class CardCollectionComponent : Entity, IAwake, ISerializeToEntity
    {
    }
}
