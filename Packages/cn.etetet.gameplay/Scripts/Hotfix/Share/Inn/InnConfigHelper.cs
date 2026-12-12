using System;
using System.Collections.Generic;

namespace ET
{
    public static class InnConfigHelper
    {
        public const string FurnitureRole = "家具";
        public const string FoodTag = "口粮";

        /// <summary>按业务职责检查配置，在创建或加载经营局前报告无效引用</summary>
        public static void Validate()
        {
            ValidateCharacters();
            ValidateDeals();
            ValidateWorld();
            ValidateScenarios();
            ValidateActions();
            ValidateCardRules();
        }

        /// <summary>具名人物卡必须对应独立的人物档案与来访概率</summary>
        private static void ValidateCharacters()
        {
            var characters = InnCharacterConfigCategory.Instance.DataMap;
            foreach (var character in characters.Values)
            {
                Require(character.Id > 0 && character.VisitChance >= 0 && character.VisitChance <= 100,
                    $"人物 {character.Id} 编号或来访概率无效");
            }
            foreach (var card in InnCardConfigCategory.Instance.DataList)
            {
                Require(card.CharacterId == 0 || (card.Kind == InnCardKind.Person && characters.ContainsKey(card.CharacterId)),
                    $"卡牌 {card.Id} 关联的人物 {card.CharacterId} 无效");
            }
        }

        /// <summary>逐层检查抽取条目、卡池权重及发牌方案引用</summary>
        private static void ValidateDeals()
        {
            var cards = InnCardConfigCategory.Instance.DataMap;
            var entries = InnDrawConfigCategory.Instance.DataMap;
            var pools = InnDrawPoolConfigCategory.Instance.DataMap;
            foreach (var entry in entries.Values)
            {
                Require(entry.Weight > 0 && cards.ContainsKey(entry.CardId), $"抽牌条目 {entry.Id} 的权重或卡牌无效");
            }
            foreach (var pool in pools.Values)
            {
                long total = 0;
                foreach (int id in pool.Entries)
                {
                    Require(entries.TryGetValue(id, out var entry), $"卡池 {pool.Id} 缺少抽牌条目 {id}");
                    total += entry.Weight;
                }
                Require(total <= int.MaxValue && pool.DrawCount >= 0 && (pool.DrawCount == 0 || total > 0),
                    $"卡池 {pool.Id} 的抽取次数或总权重无效");
            }
            foreach (var deal in InnDealConfigCategory.Instance.DataList)
            {
                foreach (int id in deal.StartCards)
                {
                    Require(cards.ContainsKey(id), $"发牌方案 {deal.Id} 缺少初始卡 {id}");
                }
                foreach (int id in deal.DailyCards)
                {
                    Require(cards.ContainsKey(id), $"发牌方案 {deal.Id} 缺少回合固定卡 {id}");
                }
                foreach (int id in deal.DrawPools)
                {
                    Require(pools.ContainsKey(id), $"发牌方案 {deal.Id} 缺少卡池 {id}");
                }
            }
        }

        /// <summary>检查地区放置的行动点及其行动和家具格定义</summary>
        private static void ValidateWorld()
        {
            var sites = InnSiteConfigCategory.Instance.DataMap;
            var actions = InnActionConfigCategory.Instance.DataMap;
            foreach (var site in sites.Values)
            {
                Require(actions.ContainsKey(site.ActionId) && site.FurnitureSlots >= 0, $"行动点 {site.Id} 配置无效");
            }
            foreach (var district in InnDistrictConfigCategory.Instance.DataList)
            {
                foreach (int id in district.Sites)
                {
                    Require(sites.ContainsKey(id), $"地区 {district.Id} 缺少行动点 {id}");
                }
            }
        }

        /// <summary>检查行动槽位及对话选项绑定的结算效果</summary>
        private static void ValidateActions()
        {
            var slots = InnSlotConfigCategory.Instance.DataMap;
            foreach (var action in InnActionConfigCategory.Instance.DataList)
            {
                HashSet<int> slotIds = new(action.Slots);
                Require(action.Turns > 0 && slotIds.Count == action.Slots.Length, $"行动 {action.Id} 时长无效或槽位重复");
                foreach (int id in slotIds)
                {
                    Require(slots.ContainsKey(id), $"行动 {action.Id} 缺少槽位 {id}");
                }
                ValidateEffects(action, action.Effects);
                if (action.DialogueId == 0) continue;

                Require(InnDialogueConfigCategory.Instance.DataMap.TryGetValue(action.DialogueId, out var dialogue),
                    $"行动 {action.Id} 缺少交谈 {action.DialogueId}");
                Require(slotIds.Contains(dialogue.SpeakerSlot) && slots[dialogue.SpeakerSlot].Required &&
                    slots[dialogue.SpeakerSlot].Kind == InnCardKind.Person && dialogue.Replies.Length > 0,
                    $"交谈 {dialogue.Id} 缺少说话人或可选答复");
                foreach (int replyId in dialogue.Replies)
                {
                    Require(InnReplyConfigCategory.Instance.DataMap.TryGetValue(replyId, out var reply),
                        $"交谈 {dialogue.Id} 缺少答复 {replyId}");
                    ValidateEffects(action, reply.Effects);
                }
            }
        }

        /// <summary>验证修正与触发规则声明的卡牌、投入身份和行动</summary>
        private static void ValidateCardRules()
        {
            var cards = InnCardConfigCategory.Instance.DataMap;
            var slots = InnSlotConfigCategory.Instance.DataMap;
            var actions = InnActionConfigCategory.Instance.DataMap;
            foreach (var rule in InnModifierConfigCategory.Instance.DataList)
            {
                Require(cards.TryGetValue(rule.CardId, out var card), $"修正 {rule.Id} 缺少卡牌 {rule.CardId}");
                Require(actions.TryGetValue(rule.ActionId, out var action), $"修正 {rule.Id} 缺少行动 {rule.ActionId}");
                Require(Array.IndexOf(action.Effects, rule.EffectId) >= 0, $"修正 {rule.Id} 引用了其他行动的收益");
                Require(rule.Role == FurnitureRole ? card.Kind == InnCardKind.Furniture :
                    Array.Exists(action.Slots, slot => slots[slot].Role == rule.Role && slots[slot].Kind == card.Kind),
                    $"修正 {rule.Id} 的投入身份与卡牌类型不匹配");
                var kind = InnEffectConfigCategory.Instance.DataMap[rule.EffectId].Kind;
                Require(kind == InnEffectKind.Resource || kind == InnEffectKind.Favor || kind == InnEffectKind.GrantCard,
                    $"修正 {rule.Id} 的目标效果没有数量");
            }
            foreach (var trigger in InnCardTriggerConfigCategory.Instance.DataList)
            {
                Require(cards.TryGetValue(trigger.CardId, out var card), $"卡牌触发 {trigger.Id} 缺少卡牌 {trigger.CardId}");
                Require(actions.TryGetValue(trigger.ActionId, out var action), $"卡牌触发 {trigger.Id} 缺少行动 {trigger.ActionId}");
                Require(Array.Exists(action.Slots, key => slots[key].Role == trigger.Role && slots[key].Kind == card.Kind),
                    $"卡牌触发 {trigger.Id} 的投入身份无效");
                ValidateEffects(action, trigger.Effects);
            }
        }

        /// <summary>在实际使用效果的行动范围内验证前置槽、目标槽及引用配置</summary>
        private static void ValidateEffects(InnActionConfig action, int[] effectIds)
        {
            var cards = InnCardConfigCategory.Instance.DataMap;
            var slots = InnSlotConfigCategory.Instance.DataMap;
            var sites = InnSiteConfigCategory.Instance.DataMap;
            var districts = InnDistrictConfigCategory.Instance.DataMap;
            foreach (int id in effectIds)
            {
                Require(InnEffectConfigCategory.Instance.DataMap.TryGetValue(id, out var effect), $"行动 {action.Id} 缺少效果 {id}");
                Require(effect.RequiredSlot == 0 || Array.IndexOf(action.Slots, effect.RequiredSlot) >= 0, $"效果 {id} 需要的槽不在本行动中");
                switch (effect.Kind)
                {
                    case InnEffectKind.Resource:
                        Require(Enum.IsDefined(typeof(InnResource), effect.Target), $"效果 {id} 资源无效");
                        break;
                    case InnEffectKind.Favor:
                        Require(Array.IndexOf(action.Slots, effect.SubjectSlot) >= 0 && slots[effect.SubjectSlot].Kind == InnCardKind.Person,
                            $"效果 {id} 缺少目标人物槽");
                        break;
                    case InnEffectKind.GrantCard:
                        Require(cards.ContainsKey(effect.Target) && effect.Amount > 0, $"效果 {id} 发牌配置无效");
                        break;
                    case InnEffectKind.MeetCharacter:
                        Require(cards.TryGetValue(effect.Target, out var visitor) && visitor.CharacterId > 0, $"效果 {id} 需要具名人物");
                        break;
                    case InnEffectKind.UnlockDistrict:
                        Require(districts.ContainsKey(effect.Target), $"效果 {id} 地区无效");
                        break;
                    case InnEffectKind.ChangeAttribute:
                        Require(Enum.IsDefined(typeof(InnAttribute), effect.Target) && Array.IndexOf(action.Slots, effect.SubjectSlot) >= 0 &&
                            slots[effect.SubjectSlot].Exit == InnCardExit.Return, $"效果 {id} 需要可归还的属性目标");
                        break;
                    case InnEffectKind.CreateEvent:
                        Require(sites.TryGetValue(effect.Target, out var site) && site.OneShot && effect.Amount > 0,
                            $"效果 {id} 需要一次性事件和正数数量");
                        break;
                    default:
                        throw new InvalidOperationException($"未知效果类型 {effect.Kind}");
                }
            }
        }

        /// <summary>检查剧本入口、发牌方案及最终检查点顺序</summary>
        private static void ValidateScenarios()
        {
            foreach (var scenario in InnScenarioConfigCategory.Instance.DataList)
            {
                Require(InnDistrictConfigCategory.Instance.DataMap.ContainsKey(scenario.DistrictId), $"剧本 {scenario.Id} 初始地区无效");
                Require(InnDealConfigCategory.Instance.DataMap.ContainsKey(scenario.DealId), $"剧本 {scenario.Id} 缺少发牌方案 {scenario.DealId}");
                int previousTurn = 0;
                bool final = false;
                foreach (int id in scenario.Checks)
                {
                    Require(InnCheckpointConfigCategory.Instance.DataMap.TryGetValue(id, out var checkpoint),
                        $"剧本 {scenario.Id} 缺少检查点 {id}");
                    Require(!final && previousTurn < checkpoint.Turn, $"剧本 {scenario.Id} 检查点须按回合递增");
                    previousTurn = checkpoint.Turn;
                    final = checkpoint.Final;
                }
                Require(final, $"剧本 {scenario.Id} 缺少最终检查点");
            }
        }

        /// <summary>在错误配置进入运行时前报告对应的配置编号</summary>
        private static void Require(bool valid, string message)
        {
            if (!valid)
            {
                throw new InvalidOperationException(message);
            }
        }
    }
}
