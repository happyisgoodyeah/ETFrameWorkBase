namespace ET
{
    /// <summary>可独立投卡与结算的建筑或事件实例</summary>
    [ChildOf(typeof(District))]
    public sealed class ActionSite : Entity, IAwake<int>, ISerializeToEntity
    {
        /// <summary>建筑或事件对应的场所配置编号</summary>
        public int ConfigId { get; set; }
    }
}
