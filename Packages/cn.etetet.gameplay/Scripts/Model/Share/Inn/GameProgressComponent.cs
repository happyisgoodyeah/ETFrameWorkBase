using System.Collections.Generic;
using MongoDB.Bson.Serialization.Attributes;

namespace ET
{
    /// <summary>单个存档的经营进度</summary>
    [ComponentOf(typeof(SaveDataRoot))]
    public sealed class GameProgressComponent : Entity, IAwake<int, uint>, ISerializeToEntity
    {
        /// <summary>本局使用的剧本配置编号</summary>
        public int ScenarioId { get; set; }

        /// <summary>当前经营回合，从第一回合开始</summary>
        public int TurnNumber { get; set; }

        /// <summary>决定能否投卡、结算或重新开局的经营阶段</summary>
        public InnTurnPhase Phase { get; set; }

        /// <summary>随存档恢复的随机序列状态</summary>
        [BsonRepresentation(MongoDB.Bson.BsonType.Int64)]
        public uint RandomState { get; set; }

        /// <summary>本局已通过的检查点配置编号</summary>
        public List<int> PassedCheckpoints { get; set; } = new();

        /// <summary>正在写入存档时阻止重复提交，不参与持久化</summary>
        [BsonIgnore]
        public bool Saving { get; set; }
    }
}
