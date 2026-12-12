using System;
using System.Collections.Generic;

namespace ET
{
    [EntitySystemOf(typeof(ActionSite))]
    [FriendOf(typeof(Card))]
    [FriendOf(typeof(GameProgressComponent))]
    [FriendOf(typeof(FurnitureComponent))]
    [FriendOf(typeof(ActiveActionComponent))]
    public static partial class ActionSiteSystem
    {
        /// <summary>按建筑或事件配置初始化行动点和持久家具格</summary>
        [EntitySystem]
        private static void Awake(this ActionSite self, int configId)
        {
            self.ConfigId = configId;
            if (InnSiteConfigCategory.Instance.DataMap[configId].FurnitureSlots > 0)
            {
                self.AddComponent<FurnitureComponent>();
            }
        }

        /// <summary>将可用手牌放入行动槽，成功后立即离开手牌区</summary>
        public static bool TryPlace(this ActionSite self, int slotId, long cardId)
        {
            GameProgressComponent game = InnWorldHelper.Game(self);
            var action = self.GetComponent<ActiveActionComponent>();
            InnActionConfig config = GetAction(self);
            if (game.Phase != InnTurnPhase.Planning || game.Saving || Array.IndexOf(config.Slots, slotId) < 0 ||
                (action != null && (action.DueTurn != 0 || action.Cards.ContainsKey(slotId))))
            {
                return false;
            }

            Card card = InnWorldHelper.Hand(game).Find(item => item.Id == cardId);
            if (card == null)
            {
                return false;
            }
            InnSlotConfig slot = InnSlotConfigCategory.Instance.DataMap[slotId];
            InnCardConfig input = InnCardConfigCategory.Instance.DataMap[card.ConfigId];
            if (input.Kind != slot.Kind || Array.Exists(slot.Minimums, min => InnWorldHelper.Attribute(card, min.Key) < min.Value) ||
                (!string.IsNullOrEmpty(slot.Tag) && Array.IndexOf(input.Tags, slot.Tag) < 0))
            {
                return false;
            }

            action ??= self.AddComponent<ActiveActionComponent>();
            action.Cards.Add(slotId, card.Id);
            return true;
        }

        /// <summary>撤回准备中的一张卡，最后一张撤回时结束准备</summary>
        public static bool TryWithdraw(this ActionSite self, int slotId)
        {
            var game = InnWorldHelper.Game(self);
            var action = self.GetComponent<ActiveActionComponent>();
            if (game.Phase != InnTurnPhase.Planning || game.Saving || action == null ||
                action.DueTurn != 0 || !action.Cards.Remove(slotId))
            {
                return false;
            }
            var config = GetAction(self);
            if (config.DialogueId != 0 && InnDialogueConfigCategory.Instance.DataMap[config.DialogueId].SpeakerSlot == slotId)
            {
                action.ReplyId = 0;
            }
            if (action.Cards.Count == 0)
            {
                action.Dispose();
            }
            return true;
        }

        /// <summary>在指定家具格安装手牌，传零取回家具，已经确认的房费保持原值</summary>
        public static bool TrySetFurniture(this ActionSite self, int index, long cardId)
        {
            var game = InnWorldHelper.Game(self);
            var furniture = self.GetComponent<FurnitureComponent>();
            if (game.Phase != InnTurnPhase.Planning || game.Saving || furniture == null ||
                index < 0 || index >= InnSiteConfigCategory.Instance.DataMap[self.ConfigId].FurnitureSlots)
            {
                return false;
            }
            if (cardId == 0)
            {
                return furniture.Cards.Remove(index);
            }

            Card card = InnWorldHelper.Hand(game).Find(item => item.Id == cardId);
            if (card == null || InnCardConfigCategory.Instance.DataMap[card.ConfigId].Kind != InnCardKind.Furniture)
            {
                return false;
            }
            furniture.Cards[index] = cardId;
            return true;
        }

        /// <summary>获取行动点当前提供的行动定义</summary>
        public static InnActionConfig GetAction(this ActionSite self)
        {
            int actionId = InnSiteConfigCategory.Instance.DataMap[self.ConfigId].ActionId;
            return InnActionConfigCategory.Instance.DataMap[actionId];
        }

        /// <summary>为准备中的交谈选择一条答复</summary>
        public static bool TryChooseReply(this ActionSite self, int replyId)
        {
            var game = InnWorldHelper.Game(self);
            var action = self.GetComponent<ActiveActionComponent>();
            int dialogueId = GetAction(self).DialogueId;
            if (dialogueId == 0 || game.Phase != InnTurnPhase.Planning || game.Saving || action == null || action.DueTurn != 0)
            {
                return false;
            }
            var dialogue = InnDialogueConfigCategory.Instance.DataMap[dialogueId];
            if (!action.Cards.ContainsKey(dialogue.SpeakerSlot) || Array.IndexOf(dialogue.Replies, replyId) < 0)
            {
                return false;
            }
            action.ReplyId = replyId;
            return true;
        }

        /// <summary>按当前摆放预览结算项，返回第一个缺失的必填槽</summary>
        public static bool TryPreview(this ActionSite self, out List<InnSettlementEffect> effects, out int missingSlot)
        {
            var action = self.GetComponent<ActiveActionComponent>();
            var config = GetAction(self);
            missingSlot = 0;
            effects = new();
            if (action != null && action.DueTurn != 0)
            {
                effects.AddRange(action.Effects);
                return true;
            }
            foreach (int slotId in config.Slots)
            {
                if (InnSlotConfigCategory.Instance.DataMap[slotId].Required && (action == null || !action.Cards.ContainsKey(slotId)))
                {
                    missingSlot = slotId;
                    return false;
                }
            }
            if (config.DialogueId != 0 && (action == null || action.ReplyId == 0))
            {
                return false;
            }
            InnEffectHelper.Preview(InnWorldHelper.Game(self), self, config, effects);
            return true;
        }

        /// <summary>确认整组投入并冻结到期回合与结算项</summary>
        public static bool TryConfirm(this ActionSite self)
        {
            var game = InnWorldHelper.Game(self);
            var action = self.GetComponent<ActiveActionComponent>();
            if (game.Phase != InnTurnPhase.Planning || game.Saving || (action != null && action.DueTurn != 0) ||
                !TryPreview(self, out var effects, out _))
            {
                return false;
            }

            action ??= self.AddComponent<ActiveActionComponent>();
            action.Effects = effects;
            action.DueTurn = checked(game.TurnNumber + GetAction(self).Turns - 1);
            return true;
        }
    }
}
