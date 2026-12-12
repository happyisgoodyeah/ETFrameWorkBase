using System;
using System.Collections.Generic;

namespace ET
{
    [FriendOf(typeof(Card))]
    [FriendOf(typeof(ActiveActionComponent))]
    [FriendOf(typeof(FurnitureComponent))]
    [FriendOf(typeof(ResourceComponent))]
    [FriendOf(typeof(CharacterRecord))]
    public static class InnEffectHelper
    {
        /// <summary>按行动配置顺序解析可生效的收益项及实际目标</summary>
        public static void Preview(GameProgressComponent game, ActionSite site, InnActionConfig config, List<InnSettlementEffect> result)
        {
            var collection = game.GetComponent<CardCollectionComponent>();
            var action = site.GetComponent<ActiveActionComponent>();
            var furniture = site.GetComponent<FurnitureComponent>();
            List<int> effectIds = new(config.Effects);
            if (action != null && action.ReplyId != 0)
            {
                effectIds.AddRange(InnReplyConfigCategory.Instance.DataMap[action.ReplyId].Effects);
            }
            foreach (int slotId in config.Slots)
            {
                if (action == null || !action.Cards.TryGetValue(slotId, out long inputId)) continue;
                var card = InnCardConfigCategory.Instance.DataMap[collection.GetChild<Card>(inputId).ConfigId];
                foreach (int triggerId in card.Triggers)
                {
                    var trigger = InnCardTriggerConfigCategory.Instance.DataMap[triggerId];
                    if (trigger.ActionId == config.Id && trigger.Role == InnSlotConfigCategory.Instance.DataMap[slotId].Role)
                    {
                        effectIds.AddRange(trigger.Effects);
                    }
                }
            }
            foreach (int effectId in effectIds)
            {
                var effect = InnEffectConfigCategory.Instance.DataMap[effectId];
                if (effect.RequiredSlot != 0 && (action == null || !action.Cards.ContainsKey(effect.RequiredSlot)))
                {
                    continue;
                }

                int target = effect.Target;
                if (effect.Kind == InnEffectKind.Favor)
                {
                    if (action == null || !action.Cards.TryGetValue(effect.SubjectSlot, out long cardId))
                    {
                        continue;
                    }
                    Card guest = collection.GetChild<Card>(cardId);
                    target = InnCardConfigCategory.Instance.DataMap[guest.ConfigId].CharacterId;
                    if (target == 0)
                    {
                        continue;
                    }
                }

                int amount = effect.Amount;
                if (furniture != null)
                {
                    foreach (long cardId in furniture.Cards.Values)
                    {
                        amount += Modifier(collection, cardId, "Furniture", config.Id, effectId);
                    }
                }
                if (action != null)
                {
                    foreach (var binding in action.Cards)
                    {
                        string role = InnSlotConfigCategory.Instance.DataMap[binding.Key].Role;
                        amount += Modifier(collection, binding.Value, role, config.Id, effectId);
                    }
                }
                long subject = 0;
                if (effect.Kind == InnEffectKind.ChangeAttribute && (action == null || !action.Cards.TryGetValue(effect.SubjectSlot, out subject))) continue;
                result.Add(new InnSettlementEffect(effectId, effect.Kind, target, amount, subject));
            }
        }

        /// <summary>计算单张卡在指定身份下对指定收益项的增减值</summary>
        private static int Modifier(CardCollectionComponent collection, long cardId, string role, int actionId, int effectId)
        {
            Card card = collection.GetChild<Card>(cardId);
            var config = InnCardConfigCategory.Instance.DataMap[card.ConfigId];
            int delta = 0;
            foreach (int id in config.Modifiers)
            {
                var modifier = InnModifierConfigCategory.Instance.DataMap[id];
                if (modifier.ActionId == actionId && modifier.EffectId == effectId && modifier.Role == role)
                {
                    delta += modifier.Delta;
                }
            }
            return delta;
        }

        /// <summary>将已确认的单项效果写入本局数据</summary>
        public static void Apply(GameProgressComponent game, District district, InnSettlementEffect effect)
        {
            switch (effect.Kind)
            {
                case InnEffectKind.Resource:
                    var balances = game.GetComponent<ResourceComponent>().Balances;
                    var key = (InnResource)effect.Target;
                    balances.TryGetValue(key, out int balance);
                    balances[key] = checked(balance + effect.Amount);
                    break;
                case InnEffectKind.Favor:
                    game.GetComponent<StoryComponent>().GetChild<CharacterRecord>(effect.Target).Favor += effect.Amount;
                    break;
                case InnEffectKind.GrantCard:
                    for (int i = 0; i < effect.Amount; ++i)
                    {
                        InnWorldHelper.GiveCard(game, effect.Target);
                    }
                    break;
                case InnEffectKind.UnlockDistrict:
                    InnWorldHelper.Discover(game, effect.Target);
                    break;
                case InnEffectKind.MeetCharacter:
                    InnWorldHelper.Meet(game, effect.Target);
                    break;
                case InnEffectKind.ChangeAttribute:
                    var card = game.GetComponent<CardCollectionComponent>().GetChild<Card>(effect.CardId);
                    var numeric = card.GetComponent<NumericComponent>();
                    if (numeric == null)
                    {
                        numeric = card.AddComponent<NumericComponent>();
                        numeric.IsSerilizeWithParent = true;
                    }
                    int attributeKey = NumericType.InnCardAttributeStart + effect.Target;
                    numeric.Set(attributeKey, checked(numeric.GetAsInt(attributeKey) + effect.Amount));
                    break;
                case InnEffectKind.CreateEvent:
                    for (int i = 0; i < effect.Amount; ++i)
                    {
                        district.AddChild<ActionSite, int>(effect.Target);
                    }
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(effect), effect.Kind, "未知行动效果");
            }
        }
    }
}
