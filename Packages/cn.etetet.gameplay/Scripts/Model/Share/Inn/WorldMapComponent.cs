namespace ET
{
    /// <summary>已发现的地区集合</summary>
    [ComponentOf(typeof(GameProgressComponent))]
    public sealed class WorldMapComponent : Entity, IAwake, ISerializeToEntity
    {
    }
}
