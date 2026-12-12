using MongoDB.Bson.Serialization.Attributes;

namespace ET
{
    /// <summary>确认行动时冻结的结算效果，目标在对应效果中表示资源、卡牌、人物或地区编号</summary>
    [EnableClass]
    public sealed class InnSettlementEffect
    {
        public int EffectId { get; private set; }
        public InnEffectKind Kind { get; private set; }
        public int Target { get; private set; }
        public int Amount { get; private set; }

        /// <summary>卡牌属性效果所指向的实例</summary>
        [BsonElement]
        public long CardId { get; private set; }

        /// <summary>冻结本次结算项的目标与数量</summary>
        [BsonConstructor]
        public InnSettlementEffect(int effectId, InnEffectKind kind, int target, int amount)
        {
            this.EffectId = effectId;
            this.Kind = kind;
            this.Target = target;
            this.Amount = amount;
        }

        /// <summary>记录确认时锁定的卡牌实例</summary>
        public InnSettlementEffect(int effectId, InnEffectKind kind, int target, int amount, long cardId)
            : this(effectId, kind, target, amount)
        {
            this.CardId = cardId;
        }
    }

    public enum InnTurnPhase
    {
        Planning,
        Resolving,
        Won,
        Lost
    }
}
