namespace ET
{
    /// <summary>可独立投卡与结算的建筑或事件实例</summary>
    [ChildOf(typeof(District))]
    public sealed class ActionSite : Entity, IAwake<int>, ISerializeToEntity
    {
        public int ConfigId { get; set; }
    }
}
