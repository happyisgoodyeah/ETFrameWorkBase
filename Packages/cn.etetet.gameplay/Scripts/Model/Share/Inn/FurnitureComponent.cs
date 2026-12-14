using System.Collections.Generic;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Bson.Serialization.Options;

namespace ET
{
    /// <summary>按格子序号长期摆放的家具卡</summary>
    [ComponentOf(typeof(ActionSite))]
    public sealed class FurnitureComponent : Entity, IAwake, ISerializeToEntity
    {
        /// <summary>从零开始的家具格下标到家具卡实例 ID 的映射</summary>
        [BsonDictionaryOptions(DictionaryRepresentation.ArrayOfArrays)]
        public Dictionary<int, long> Cards { get; set; } = new();
    }
}
