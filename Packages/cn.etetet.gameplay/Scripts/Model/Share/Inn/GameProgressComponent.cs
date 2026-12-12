using System.Collections.Generic;
using MongoDB.Bson.Serialization.Attributes;

namespace ET
{
    /// <summary>单个存档的经营进度</summary>
    [ComponentOf(typeof(SaveDataRoot))]
    public sealed class GameProgressComponent : Entity, IAwake<int, uint>, ISerializeToEntity
    {
        public int ScenarioId { get; set; }
        public int TurnNumber { get; set; }
        public InnTurnPhase Phase { get; set; }
        [BsonRepresentation(MongoDB.Bson.BsonType.Int64)]
        public uint RandomState { get; set; }
        public List<int> PassedCheckpoints { get; set; } = new();
        [BsonIgnore]
        public bool Saving { get; set; }
    }
}
