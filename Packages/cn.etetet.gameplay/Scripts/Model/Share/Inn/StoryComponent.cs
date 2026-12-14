using System.Collections.Generic;

namespace ET
{
    /// <summary>本局已结识的人物档案集合</summary>
    [ComponentOf(typeof(GameProgressComponent))]
    public sealed class StoryComponent : Entity, IAwake, ISerializeToEntity
    {
        /// <summary>按发生顺序记录的经营日志</summary>
        public List<string> Journal { get; set; } = new();
    }
}
