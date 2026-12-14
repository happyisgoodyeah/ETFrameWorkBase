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

        /// <summary>选中的对话答复编号，零表示尚未选择</summary>
        public int ReplyId { get; set; }

        /// <summary>行动槽配置编号到已投入卡牌实例 ID 的映射</summary>
        [BsonDictionaryOptions(DictionaryRepresentation.ArrayOfArrays)]
        public Dictionary<int, long> Cards { get; set; } = new();

        /// <summary>按配置顺序保存已确认的效果及收益</summary>
        public List<InnSettlementEffect> Effects { get; set; } = new();
    }
}
