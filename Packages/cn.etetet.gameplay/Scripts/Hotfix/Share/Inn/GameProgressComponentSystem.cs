using System;
using System.Collections.Generic;

namespace ET
{
    [EntitySystemOf(typeof(GameProgressComponent))]
    [FriendOf(typeof(StoryComponent))]
    [FriendOf(typeof(ResourceComponent))]
    [FriendOf(typeof(Card))]
    [FriendOf(typeof(ActionSite))]
    [FriendOf(typeof(ActiveActionComponent))]
    public static partial class GameProgressComponentSystem
    {
        /// <summary>在空存档中创建经营局并进入第一个操作回合</summary>
        [EntitySystem]
        private static void Awake(this GameProgressComponent self, int scenarioId, uint seed)
        {
            var scenario = InnScenarioConfigCategory.Instance.DataMap[scenarioId];
            self.ScenarioId = scenarioId;
            self.TurnNumber = 1;
            self.Phase = InnTurnPhase.Planning;
            self.RandomState = seed;
            self.AddComponent<CardCollectionComponent>();
            self.AddComponent<StoryComponent>();
            self.AddComponent<WorldMapComponent>();
            var resources = self.AddComponent<ResourceComponent>();
            resources.Balances.Add(InnResource.Power, scenario.StartPower);
            resources.Balances.Add(InnResource.Coin, 0);
            InnWorldHelper.Discover(self, scenario.DistrictId);
            foreach (int cardId in scenario.StartCards)
            {
                InnWorldHelper.GiveCard(self, cardId);
            }
            InnWorldHelper.BeginTurn(self);
        }

        /// <summary>提交指定回合，先撤回草稿再完成到期行动，最后检查目标并保存</summary>
        /// <param name="expectedTurn">发起操作时界面显示的回合号</param>
        public static async ETTask<bool> EndTurnAsync(this GameProgressComponent self, int expectedTurn)
        {
            if (self.Phase != InnTurnPhase.Planning || self.Saving || self.TurnNumber != expectedTurn)
            {
                return false;
            }
            self.Phase = InnTurnPhase.Resolving;
            List<ActionSite> due = new();
            List<ActiveActionComponent> drafts = new();
            foreach (ActionSite site in InnWorldHelper.Sites(self))
            {
                var action = site.GetComponent<ActiveActionComponent>();
                if (action == null)
                {
                    continue;
                }
                if (action.DueTurn == 0)
                {
                    drafts.Add(action);
                }
                else if (action.DueTurn == self.TurnNumber)
                {
                    due.Add(site);
                }
            }

            foreach (ActiveActionComponent draft in drafts)
            {
                draft.Dispose();
            }
            // 固定本回合清单后才允许效果创建地区或移除一次性事件
            due.Sort((left, right) => left.Id.CompareTo(right.Id));
            foreach (ActionSite site in due)
            {
                Complete(self, site);
            }
            self.Phase = CheckObjectives(self);
            if (self.Phase == InnTurnPhase.Planning)
            {
                ++self.TurnNumber;
                InnWorldHelper.BeginTurn(self);
            }

            await self.SaveProgressAsync();
            return true;
        }

        /// <summary>保存当前稳定局面，写盘失败后可重试本方法</summary>
        public static async ETTask SaveProgressAsync(this GameProgressComponent self)
        {
            if (self.Saving || self.Phase == InnTurnPhase.Resolving)
            {
                throw new InvalidOperationException("当前不能保存经营进度");
            }

            var root = self.GetParent<SaveDataRoot>();
            var manager = root.GetParent<SaveSlot>().GetParent<SaveIndexComponent>().GetParent<SaveManagerComponent>();
            self.Saving = true;
            EntityRef<GameProgressComponent> gameRef = self;
            try
            {
                if (await manager.SaveAsync(root.SlotId) != SaveResult.Success)
                {
                    throw new InvalidOperationException("旅馆经营进度保存失败");
                }
            }
            finally
            {
                self = gameRef;
                if (self != null)
                {
                    self.Saving = false;
                }
            }
        }

        /// <summary>依次兑现已冻结的效果，再处理投入卡与行动点的去向</summary>
        private static void Complete(GameProgressComponent game, ActionSite site)
        {
            var action = site.GetComponent<ActiveActionComponent>();
            foreach (InnSettlementEffect effect in action.Effects)
            {
                InnEffectHelper.Apply(game, site.GetParent<District>(), effect);
            }
            var collection = game.GetComponent<CardCollectionComponent>();
            foreach (var binding in action.Cards)
            {
                var slot = InnSlotConfigCategory.Instance.DataMap[binding.Key];
                if (slot.Exit != InnCardExit.Return)
                {
                    collection.GetChild<Card>(binding.Value).Dispose();
                }
            }
            var log = game.GetComponent<StoryComponent>().Journal;
            string siteName = InnSiteConfigCategory.Instance.DataMap[site.ConfigId].Name;
            string entry = $"第{game.TurnNumber}回合 · {siteName}";
            foreach (var effect in action.Effects)
            {
                string name = InnEffectConfigCategory.Instance.DataMap[effect.EffectId].Name;
                entry += $"　{name}{effect.Amount:+#;-#;0}";
            }
            if (action.ReplyId != 0)
            {
                var reply = InnReplyConfigCategory.Instance.DataMap[action.ReplyId];
                entry += $"　{reply.Label}。{reply.Response}";
            }
            log.Add(entry);
            action.Dispose();
            if (InnSiteConfigCategory.Instance.DataMap[site.ConfigId].OneShot)
            {
                site.Dispose();
            }
        }

        /// <summary>按本回合结算后的余额和仍在手中的口粮判断风暴检查点</summary>
        private static InnTurnPhase CheckObjectives(GameProgressComponent game)
        {
            var scenario = InnScenarioConfigCategory.Instance.DataMap[game.ScenarioId];
            bool final = false;
            foreach (int id in scenario.Checks)
            {
                var check = InnCheckpointConfigCategory.Instance.DataMap[id];
                if (check.Turn != game.TurnNumber)
                {
                    continue;
                }
                var resources = game.GetComponent<ResourceComponent>();
                int food = InnWorldHelper.Hand(game).FindAll(card =>
                    Array.IndexOf(InnCardConfigCategory.Instance.DataMap[card.ConfigId].Tags, "Food") >= 0).Count;
                if (resources.Balances[InnResource.Power] < check.Power || food < check.FoodCount)
                {
                    return InnTurnPhase.Lost;
                }
                game.PassedCheckpoints.Add(id);
                final |= check.Final;
            }
            return final ? InnTurnPhase.Won : InnTurnPhase.Planning;
        }
    }
}
