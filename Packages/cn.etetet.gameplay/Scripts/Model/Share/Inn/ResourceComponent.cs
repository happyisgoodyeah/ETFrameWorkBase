using System.Collections.Generic;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Bson.Serialization.Options;

namespace ET
{
    /// <summary>旅馆可支配的资源余额</summary>
    [ComponentOf(typeof(GameProgressComponent))]
    public sealed class ResourceComponent : Entity, IAwake, ISerializeToEntity
    {
        [BsonDictionaryOptions(DictionaryRepresentation.ArrayOfArrays)]
        public Dictionary<InnResource, int> Balances { get; set; } = new();
    }
}
