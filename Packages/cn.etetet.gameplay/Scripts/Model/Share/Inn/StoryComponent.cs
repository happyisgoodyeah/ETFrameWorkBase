using System.Collections.Generic;

namespace ET
{
    /// <summary>本局已结识的人物档案集合</summary>
    [ComponentOf(typeof(GameProgressComponent))]
    public sealed class StoryComponent : Entity, IAwake, ISerializeToEntity
    {
        public List<string> Journal { get; set; } = new();
    }
}
