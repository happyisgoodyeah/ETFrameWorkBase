using System;
using System.Collections.Generic;
using UnityEngine;
using static ET.Client.InnDeskUI;

namespace ET.Client
{
    public static partial class InnPanelComponentSystem
    {
        /// <summary>按建筑或事件配置显示槽位身份、卡牌要求和预计结算</summary>
        private static void DrawSite(InnPanelComponent self, GameProgressComponent game, ActionSite site)
        {
            var room = self.Room.Entity;
            var cfg = InnSiteConfigCategory.Instance.DataMap[site.ConfigId];
            var rule = site.GetAction();
            var active = site.GetComponent<ActiveActionComponent>();
            bool locked = active != null && active.DueTurn > 0;
            room.u_ComTitle.text = cfg.Name;
            if (cfg.FurnitureSlots > 0)
            {
                int n = 0;
                foreach (ActionSite other in site.GetParent<District>().Children.Values)
                {
                    if (other.ConfigId == site.ConfigId) ++n;
                    if (other == site) break;
                }
                room.u_ComTitle.text += $" · {n}";
            }
            room.u_ComTiming.text = locked ? $"已锁定 · 第 {active.DueTurn} 回合结算" : $"{rule.Name} · {rule.Turns} 回合";
            room.u_ComHeading.text = "投入卡牌";
            string desc = cfg.FurnitureSlots > 0 ? "安排旅客入住，可另供餐食。家具留在这间房内，影响确认时的房费。" :
                "按槽位要求投入手牌，确认后到期结算。";
            if (rule.DialogueId != 0 && active != null)
            {
                var dialogue = InnDialogueConfigCategory.Instance.DataMap[rule.DialogueId];
                if (active.Cards.ContainsKey(dialogue.SpeakerSlot)) desc = dialogue.Line;
            }
            room.u_ComDescription.text = desc;
            Canvas.ForceUpdateCanvases();
            var viewport = room.u_ComSlotsScroll.viewport.rect;
            Fit(room.u_ComArt.rectTransform, 1);
            var grid = room.u_ComSlotGrid;
            int columns = Mathf.FloorToInt((viewport.width + grid.spacing.x) / (grid.cellSize.x + grid.spacing.x));
            grid.constraintCount = Mathf.Clamp(columns, 1, 3);
            int index = 0;
            foreach (int slotId in rule.Slots)
            {
                var def = InnSlotConfigCategory.Instance.DataMap[slotId];
                long occupant = 0;
                active?.Cards.TryGetValue(slotId, out occupant);
                var requirements = new List<string> { def.Required ? "必填" : "可选" };
                if (!string.IsNullOrEmpty(def.Tag)) requirements.Add(def.Tag);
                foreach (var min in def.Minimums) requirements.Add(Attribute(min.Key) + " ≥ " + min.Value);
                ShowSlot(self, room, site, index++, slotId, false, occupant, def.Role, string.Join(" · ", requirements), locked);
            }
            var furniture = site.GetComponent<FurnitureComponent>();
            for (int i = 0; i < cfg.FurnitureSlots; ++i)
            {
                furniture.Cards.TryGetValue(i, out long occupant);
                ShowSlot(self, room, site, index++, i, true, occupant, "家具 " + (i + 1), "常驻 · 家具", false);
            }
            HideAfter(room.Slots, index);
            int replies = 0;
            if (rule.DialogueId != 0 && active != null)
            {
                var dialogue = InnDialogueConfigCategory.Instance.DataMap[rule.DialogueId];
                if (active.Cards.ContainsKey(dialogue.SpeakerSlot))
                {
                    foreach (int replyId in dialogue.Replies)
                    {
                        var item = Item(room, room.Replies, replies++, room.u_ComSlotsScroll.content, self.Font);
                        RootRect(item).SetAsLastSibling();
                        Place(item, InnReplyConfigCategory.Instance.DataMap[replyId].Label, active.ReplyId == replyId, () =>
                        {
                            if (!self.Hand.Entity.Busy && site.TryChooseReply(replyId)) Refresh(self);
                        });
                        item.u_ComPick.interactable = !locked && game.Phase == InnTurnPhase.Planning;
                    }
                }
            }
            HideAfter(room.Replies, replies);
            bool ready = site.TryPreview(out var effects, out _);
            var outcome = new List<string>();
            if (ready)
            {
                foreach (var effect in effects) outcome.Add(InnEffectConfigCategory.Instance.DataMap[effect.EffectId].Name + effect.Amount.ToString("+#;-#;0"));
            }
            else
            {
                foreach (int id in rule.Effects)
                {
                    var e = InnEffectConfigCategory.Instance.DataMap[id];
                    string condition = e.RequiredSlot == 0 ? "" : $"（{InnSlotConfigCategory.Instance.DataMap[e.RequiredSlot].Role}）";
                    outcome.Add(e.Name + e.Amount.ToString("+#;-#;0") + condition);
                }
            }
            room.u_ComPreview.text = (ready ? "预计结算　" : "基础效果　") + string.Join("　", outcome);
            room.u_ComConfirm.interactable = ready && !locked && game.Phase == InnTurnPhase.Planning;
            room.u_ComConfirmTitle.text = locked ? "执行中" : "确认" + rule.Name;
            Click(room.u_ComConfirm, () =>
            {
                if (self.Hand.Entity.Busy) return;
                self.u_ComNotice.text = site.TryConfirm() ? "行动已确认，投入卡将保留到结算。" : "请检查必填槽与交谈选项。";
                Refresh(self);
            });
        }

        /// <summary>复用槽位时更新场所、槽号和允许拖出取回的房间区域</summary>
        private static void ShowSlot(InnPanelComponent self, InnRoomPopupComponent room, ActionSite site, int index, int key, bool furniture,
            long occupant, string role, string requirement, bool locked)
        {
            var slot = Item(room, room.Slots, index, room.u_ComSlotsScroll.content, self.Font);
            RootRect(slot).SetSiblingIndex(index);
            slot.Site = site;
            slot.Key = key;
            slot.IsFurniture = furniture;
            slot.ReturnArea = room.UIBase.OwnerRectTransform;
            var card = occupant == 0 ? null : self.Hand.Entity.Game.Entity.GetComponent<CardCollectionComponent>().GetChild<Card>(occupant);
            slot.ShowSlot(role, requirement, card, locked, room.u_ComSlotsScroll, self.Font);
        }

        /// <summary>点选与拖放共用一次提交，卡牌编号为零时取回槽内卡牌</summary>
        internal static void ChangeSlot(this InnPanelComponent self, InnSlotItemComponent slot, long cardId)
        {
            var hand = self.Hand.Entity;
            if (hand.Busy) return;
            var site = slot.Site.Entity;
            bool ok = slot.IsFurniture ? site.TrySetFurniture(slot.Key, cardId) :
                cardId == 0 ? site.TryWithdraw(slot.Key) : site.TryPlace(slot.Key, cardId);
            if (ok) hand.RefreshHand();
            self.u_ComNotice.text = ok ? (cardId == 0 ? "已收回手牌。" : "已放入。") : "请检查卡牌类型、属性和槽位锁定状态。";
            Refresh(self);
        }
    }

    [Event(SceneType.Game)]
    public sealed class InnSlotChangeRequested_ChangeRoom : AEvent<Scene, InnSlotChangeRequested>
    {
        /// <summary>仅接收当前经营界面所属槽位的请求</summary>
        protected override async ETTask Run(Scene scene, InnSlotChangeRequested args)
        {
            var panel = scene.YIUIMgr().GetPanel<InnPanelComponent>();
            var slot = args.Slot.Entity;
            if (panel != null && RootRect(slot).IsChildOf(RootRect(panel)))
                panel.ChangeSlot(slot, args.CardId);
            await ETTask.CompletedTask;
        }
    }
}
