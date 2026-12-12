namespace ET
{
    /// <summary>已发现的地区，以地区配置编号为实体标识</summary>
    [ChildOf(typeof(WorldMapComponent))]
    public sealed class District : Entity, IAwake, ISerializeToEntity
    {
    }
}
