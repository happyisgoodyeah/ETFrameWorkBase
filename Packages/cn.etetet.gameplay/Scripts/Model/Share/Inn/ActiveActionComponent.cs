using System.Collections.Generic;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Bson.Serialization.Options;

namespace ET
{
    /// <summary>本次准备或执行中的行动</summary>
    [ComponentOf(typeof(ActionSite))]
    public sealed class ActiveActionComponent : Entity, IAwake, ISerializeToEntity
    {
        /// <summary>零表示尚未确认，正数表示到期回合</summary>
        public int DueTurn { get; set; }
        public int ReplyId { get; set; }

        [BsonDictionaryOptions(DictionaryRepresentation.ArrayOfArrays)]
        public Dictionary<int, long> Cards { get; set; } = new();

        /// <summary>按配置顺序保存已确认的效果及收益</summary>
        public List<InnSettlementEffect> Effects { get; set; } = new();
    }
}
