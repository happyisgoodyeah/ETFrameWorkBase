using System;
using System.Collections.Generic;

namespace ET
{
    public static class InnConfigHelper
    {
        /// <summary>在创建经营数据前检查跨表引用与回合规则</summary>
        public static void Validate()
        {
            var cards = InnCardConfigCategory.Instance.DataMap;
            var slots = InnSlotConfigCategory.Instance.DataMap;
            var actions = InnActionConfigCategory.Instance.DataMap;
            var effects = InnEffectConfigCategory.Instance.DataMap;
            var sites = InnSiteConfigCategory.Instance.DataMap;
            var districts = InnDistrictConfigCategory.Instance.DataMap;
            foreach (var card in cards.Values)
            {
                Require(card.VisitChance >= 0 && card.VisitChance <= 100, $"卡牌 {card.Id} 来访概率越界");
                foreach (int id in card.Modifiers)
                {
                    var modifier = InnModifierConfigCategory.Instance.DataMap[id];
                    var action = actions[modifier.ActionId];
                    Require(Array.IndexOf(action.Effects, modifier.EffectId) >= 0, $"修正 {id} 引用了其他行动的收益");
                    Require(modifier.Role == "Furniture" ? card.Kind == InnCardKind.Furniture :
                        Array.Exists(action.Slots, slot => slots[slot].Role == modifier.Role && slots[slot].Kind == card.Kind),
                        $"修正 {id} 的投入身份与卡牌类型不匹配");
                    var kind = effects[modifier.EffectId].Kind;
                    Require(kind == InnEffectKind.Resource || kind == InnEffectKind.Favor || kind == InnEffectKind.GrantCard,
                        $"修正 {id} 的目标效果没有数量");
                }
            }
            foreach (var action in actions.Values)
            {
                HashSet<int> slotIds = new(action.Slots);
                Require(action.Turns > 0 && slotIds.Count == action.Slots.Length, $"行动 {action.Id} 时长无效或槽位重复");
                foreach (int id in slotIds)
                {
                    Require(slots.ContainsKey(id), $"行动 {action.Id} 缺少槽位 {id}");
                }
                List<int> allEffects = new(action.Effects);
                if (action.DialogueId != 0)
                {
                    var dialogue = InnDialogueConfigCategory.Instance.DataMap[action.DialogueId];
                    Require(slotIds.Contains(dialogue.SpeakerSlot) && slots[dialogue.SpeakerSlot].Required &&
                        slots[dialogue.SpeakerSlot].Kind == InnCardKind.Person && dialogue.Replies.Length > 0,
                        $"交谈 {dialogue.Id} 缺少说话人或可选答复");
                    foreach (int replyId in dialogue.Replies)
                    {
                        allEffects.AddRange(InnReplyConfigCategory.Instance.DataMap[replyId].Effects);
                    }
                }
                foreach (var card in cards.Values)
                {
                    foreach (int triggerId in card.Triggers)
                    {
                        var trigger = InnCardTriggerConfigCategory.Instance.DataMap[triggerId];
                        Require(actions.ContainsKey(trigger.ActionId), $"卡牌触发 {triggerId} 的行动不存在");
                        if (trigger.ActionId != action.Id) continue;
                        Require(Array.Exists(action.Slots, key => slots[key].Role == trigger.Role && slots[key].Kind == card.Kind),
                            $"卡牌触发 {triggerId} 的投入身份无效");
                        allEffects.AddRange(trigger.Effects);
                    }
                }
                foreach (int id in allEffects)
                {
                    var effect = effects[id];
                    Require(effect.RequiredSlot == 0 || slotIds.Contains(effect.RequiredSlot), $"效果 {id} 需要的槽不在本行动中");
                    switch (effect.Kind)
                    {
                        case InnEffectKind.Resource:
                            Require(Enum.IsDefined(typeof(InnResource), effect.Target), $"效果 {id} 资源无效");
                            break;
                        case InnEffectKind.Favor:
                            Require(slotIds.Contains(effect.SubjectSlot) && slots[effect.SubjectSlot].Kind == InnCardKind.Person,
                                $"效果 {id} 缺少目标人物槽");
                            break;
                        case InnEffectKind.GrantCard:
                            Require(cards.ContainsKey(effect.Target) && effect.Amount > 0, $"效果 {id} 发牌配置无效");
                            break;
                        case InnEffectKind.MeetCharacter:
                            Require(cards[effect.Target].CharacterId > 0, $"效果 {id} 需要具名人物");
                            break;
                        case InnEffectKind.UnlockDistrict:
                            Require(districts.ContainsKey(effect.Target), $"效果 {id} 地区无效");
                            break;
                        case InnEffectKind.ChangeAttribute:
                            Require(Enum.IsDefined(typeof(InnAttribute), effect.Target) && slotIds.Contains(effect.SubjectSlot) &&
                                slots[effect.SubjectSlot].Exit == InnCardExit.Return, $"效果 {id} 需要可归还的属性目标");
                            break;
                        case InnEffectKind.CreateEvent:
                            Require(sites[effect.Target].OneShot && effect.Amount > 0, $"效果 {id} 需要一次性事件和正数数量");
                            break;
                        default:
                            throw new InvalidOperationException($"未知效果类型 {effect.Kind}");
                    }
                }
            }
            foreach (var site in sites.Values)
            {
                Require(actions.ContainsKey(site.ActionId) && site.FurnitureSlots >= 0, $"行动点 {site.Id} 配置无效");
            }
            foreach (var district in districts.Values)
            {
                foreach (int id in district.Sites)
                {
                    Require(sites.ContainsKey(id), $"地区 {district.Id} 缺少行动点 {id}");
                }
            }
            foreach (var scenario in InnScenarioConfigCategory.Instance.DataList)
            {
                Require(districts.ContainsKey(scenario.DistrictId), $"剧本 {scenario.Id} 初始地区无效");
                foreach (int id in scenario.StartCards)
                {
                    Require(cards.ContainsKey(id), $"剧本 {scenario.Id} 初始卡 {id} 无效");
                }
                foreach (int id in scenario.DailyCards)
                {
                    Require(cards.ContainsKey(id), $"剧本 {scenario.Id} 回合发牌 {id} 无效");
                }
                long total = 0;
                foreach (int id in scenario.DrawPool)
                {
                    var entry = InnDrawConfigCategory.Instance.DataMap[id];
                    Require(entry.Weight > 0 && cards.ContainsKey(entry.CardId), $"抽牌条目 {id} 无效");
                    total += entry.Weight;
                }
                Require(total <= int.MaxValue && scenario.DrawCount >= 0 && (scenario.DrawCount == 0 || total > 0), $"剧本 {scenario.Id} 抽牌配置无效");
                int previousTurn = 0;
                bool final = false;
                foreach (int id in scenario.Checks)
                {
                    var checkpoint = InnCheckpointConfigCategory.Instance.DataMap[id];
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
