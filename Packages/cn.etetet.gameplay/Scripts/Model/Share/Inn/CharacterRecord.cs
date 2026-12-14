namespace ET
{
    /// <summary>以人物编号为标识的长期档案</summary>
    [ChildOf(typeof(StoryComponent))]
    public sealed class CharacterRecord : Entity, IAwake, ISerializeToEntity
    {
        /// <summary>人物再次来访时使用的卡牌配置编号</summary>
        public int VisitCardId { get; set; }

        /// <summary>本局累计的人物好感度</summary>
        public int Favor { get; set; }

        /// <summary>最近一次获得该人物卡的回合，零表示尚未来访</summary>
        public int LastVisitTurn { get; set; }
    }
}
