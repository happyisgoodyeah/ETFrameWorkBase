namespace ET
{
    /// <summary>以人物编号为标识的长期档案</summary>
    [ChildOf(typeof(StoryComponent))]
    public sealed class CharacterRecord : Entity, IAwake, ISerializeToEntity
    {
        public int VisitCardId { get; set; }
        public int Favor { get; set; }
        public int LastVisitTurn { get; set; }
    }
}
