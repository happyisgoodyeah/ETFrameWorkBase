using System;
using System.Collections.Generic;
using UnityEngine;
using static ET.Client.InnDeskUI;

namespace ET.Client
{
    [FriendOf(typeof(InputComponent))]
    [FriendOf(typeof(InnPanelComponent))]
    [FriendOf(typeof(InnPlaceItemComponent))]
    [FriendOf(typeof(InnHandPanelComponent))]
    [FriendOf(typeof(InnRoomPopupComponent))]
    [FriendOf(typeof(InnSlotItemComponent))]
    [FriendOf(typeof(GameProgressComponent))]
    [FriendOf(typeof(ActiveActionComponent))]
    [FriendOf(typeof(ResourceComponent))]
    [FriendOf(typeof(StoryComponent))]
    [FriendOf(typeof(CharacterRecord))]
    [FriendOf(typeof(FurnitureComponent))]
    [FriendOf(typeof(Card))]
    [FriendOf(typeof(ActionSite))]
    public static partial class InnPanelComponentSystem
    {
        /// <summary>连接经营界面的按钮与字体</summary>
        [EntitySystem]
        private static void YIUIInitialize(this InnPanelComponent self)
        {
            self.Font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Arial" }, 26);
            ApplyFont(RootRect(self), self.Font);
            Click(self.u_ComJournal, () => OpenDirectory(self, self.DistrictId, true));
            Click(self.u_ComDismiss, () => ClosePopup(self));
            Click(self.u_ComListClose, () => ClosePopup(self));
            Click(self.u_ComSave, () => Submit(self, false).NoContext());
            Click(self.u_ComAdvance, () => Submit(self, true).NoContext());
        }

        /// <summary>释放本面板创建的字体</summary>
        [EntitySystem]
        private static void Destroy(this InnPanelComponent self)
        {
            if (self.Font != null) UnityEngine.Object.Destroy(self.Font);
        }

        /// <summary>打开经营面板时接入已绑定本局的常驻手牌层</summary>
        [EntitySystem]
        private static async ETTask<bool> YIUIOpen(this InnPanelComponent self)
        {
            self.Hand = self.YIUIMgr().GetPanel<InnHandPanelComponent>();
            ShowGame(self);
            await ETTask.CompletedTask;
            return true;
        }

        /// <summary>离开经营界面时结束涉及手牌和房间的手势，保留手牌实例</summary>
        [EntitySystem]
        private static async ETTask<bool> YIUIClose(this InnPanelComponent self)
        {
            self.Hand.Entity.CancelCardPress();
            CancelPanelPress(self);
            await ETTask.CompletedTask;
            return true;
        }

        /// <summary>仅取消从本面板发起的手势，避免打断其他界面的输入</summary>
        private static void CancelPanelPress(InnPanelComponent self)
        {
            var input = self.Root().GetComponent<InputComponent>();
            var source = input.PressUIObject;
            if (source != null && source.transform.IsChildOf(RootRect(self))) input.CancelPress();
        }

        /// <summary>按当前经营局重建地图和房间的显示状态</summary>
        private static void ShowGame(InnPanelComponent self)
        {
            var hand = self.Hand.Entity;
            var game = hand.Game.Entity;
            self.DistrictId = InnScenarioConfigCategory.Instance.DataMap[game.ScenarioId].DistrictId;
            self.SiteId = 0;
            self.DirectoryOpen = self.JournalOpen = false;
            if (self.Room.Entity == null)
            {
                var room = YIUIFactory.Instantiate<InnRoomPopupComponent>(self.Scene(), self, self.u_ComRoomHost);
                self.Room = room;
                Stretch(RootRect(room));
                ApplyFont(RootRect(room), self.Font);
                Click(room.u_ComClose, () => ClosePopup(self));
            }
            self.u_ComNotice.text = hand.SelectedCardId == 0 ? "选择地图上的旅馆或地点。" :
                InnCardItemComponentSystem.Describe(game.GetComponent<CardCollectionComponent>().GetChild<Card>(hand.SelectedCardId));
            Refresh(self);
        }

        /// <summary>重绑槽位前结束本面板的手势，仅同步经营信息、地图和浮窗</summary>
        private static void Refresh(InnPanelComponent self)
        {
            // 刷新会把卡面重新绑定给其他卡，先终止旧命中
            CancelPanelPress(self);
            GameProgressComponent game = self.Hand.Entity.Game;
            var balances = game.GetComponent<ResourceComponent>().Balances;
            self.u_ComCoin.text = "金币  " + balances[InnResource.Coin];
            self.u_ComPower.text = "电力  " + balances[InnResource.Power];
            var scenario = InnScenarioConfigCategory.Instance.DataMap[game.ScenarioId];
            var checks = InnCheckpointConfigCategory.Instance.DataMap;
            int end = checks[scenario.Checks[scenario.Checks.Length - 1]].Turn;
            int elapsed = game.Phase == InnTurnPhase.Planning ? game.TurnNumber - 1 : game.TurnNumber;
            float fraction = Mathf.Clamp01((float)elapsed / end);
            self.u_ComProgress.rectTransform.anchorMax = new Vector2(fraction, 1);
            string forecast = game.Phase switch
            {
                InnTurnPhase.Won => "风暴已过 · 旅馆守住了",
                InnTurnPhase.Lost => "储备不足 · 经营结束",
                _ => $"第 {game.TurnNumber} 回合　距风暴还有 {end - elapsed} 回合"
            };
            self.u_ComForecast.text = forecast;
            self.u_ComAdvanceTitle.text = game.Phase == InnTurnPhase.Planning ? "结束回合　→" : "重新开局";
            var map = self.u_ComMapArt;
            var size = map.rectTransform.rect.size;
            if (size.x > 0 && size.y > 0 && map.texture != null)
            {
                float aspect = size.x / size.y * map.texture.height / map.texture.width;
                float w = Mathf.Min(1, aspect);
                float h = Mathf.Min(1, 1 / aspect);
                map.uvRect = new Rect((1 - w) / 2, (1 - h) / 2, w, h);
            }
            DrawMap(self, game);
            var district = game.GetComponent<WorldMapComponent>().GetChild<District>(self.DistrictId);
            var site = district.GetChild<ActionSite>(self.SiteId);
            if (site == null) self.SiteId = 0;
            self.u_ComShade.gameObject.SetActive(self.DirectoryOpen || site != null);
            self.u_ComDirectory.gameObject.SetActive(self.DirectoryOpen);
            self.u_ComRoomHost.gameObject.SetActive(site != null);
            if (self.DirectoryOpen) DrawDirectory(self, game, district);
            if (site != null) DrawSite(self, game, site);
        }

        /// <summary>将旅馆、主要行动点和已发现地区放到地图上</summary>
        private static void DrawMap(InnPanelComponent self, GameProgressComponent game)
        {
            var world = game.GetComponent<WorldMapComponent>();
            int homeId = InnScenarioConfigCategory.Instance.DataMap[game.ScenarioId].DistrictId;
            var home = world.GetChild<District>(homeId);
            int count = 0;
            Pin(self, count++, new Vector2(.49f, .44f), "旅馆", true, () => OpenDirectory(self, homeId, false));
            foreach (ActionSite site in home.Children.Values)
            {
                Vector2 point;
                switch (site.ConfigId)
                {
                    case 2: point = new Vector2(.14f, .49f); break;
                    case 3: point = new Vector2(.79f, .49f); break;
                    case 5: point = new Vector2(.28f, .23f); break;
                    default: continue;
                }
                long id = site.Id;
                Pin(self, count++, point, InnSiteConfigCategory.Instance.DataMap[site.ConfigId].Name, false, () => OpenSite(self, homeId, id));
            }
            foreach (District place in world.Children.Values)
            {
                if (place.Id == homeId) continue;
                long id = place.Id;
                Pin(self, count++, new Vector2(.85f, .75f), InnDistrictConfigCategory.Instance.DataMap[(int)id].Name, false, () => OpenDirectory(self, id, false));
                // 全部已发现地区均在旅馆目录中，地图给最先发现的邻区保留一个固定入口
                break;
            }
            HideAfter(self.Pins, count);
        }

        /// <summary>设置地图标记的锚点、名称和入口</summary>
        private static void Pin(InnPanelComponent self, int index, Vector2 point, string title, bool primary, Action click)
        {
            var item = Item(self, self.Pins, index, self.u_ComMarkers, self.Font);
            var rect = RootRect(item);
            rect.anchorMin = rect.anchorMax = point;
            rect.sizeDelta = primary ? new Vector2(182, 60) : new Vector2(158, 48);
            rect.anchoredPosition = Vector2.zero;
            Place(item, title, primary, click);
        }

        /// <summary>打开指定地区的目录或经营日志</summary>
        private static void OpenDirectory(InnPanelComponent self, long districtId, bool journal)
        {
            if (self.Hand.Entity.Busy) return;
            self.SiteId = 0;
            self.DistrictId = districtId;
            self.DirectoryOpen = true;
            self.JournalOpen = journal;
            Refresh(self);
            self.u_ComEntriesScroll.verticalNormalizedPosition = 1;
        }

        /// <summary>打开指定行动点实例，保留底部手牌输入</summary>
        private static void OpenSite(InnPanelComponent self, long districtId, long siteId)
        {
            if (self.Hand.Entity.Busy) return;
            self.DistrictId = districtId;
            self.SiteId = siteId;
            self.DirectoryOpen = false;
            self.JournalOpen = false;
            self.u_ComNotice.text = "拖入或点选放牌，确认前可拖回手牌区。";
            Refresh(self);
            self.Room.Entity.u_ComSlotsScroll.verticalNormalizedPosition = 1;
        }

        /// <summary>回到社区地图，已暂放的卡仍由行动管理</summary>
        private static void ClosePopup(InnPanelComponent self)
        {
            if (self.Hand.Entity.Busy) return;
            self.SiteId = 0;
            self.DirectoryOpen = self.JournalOpen = false;
            self.u_ComNotice.text = "选择地图上的旅馆或地点。";
            Refresh(self);
        }

        /// <summary>展示地区的独立房间、临时委托及邻区入口</summary>
        private static void DrawDirectory(InnPanelComponent self, GameProgressComponent game, District district)
        {
            var col = self.u_ComEntriesScroll.content;
            var journal = self.u_ComJournalText;
            journal.gameObject.SetActive(self.JournalOpen);
            if (self.JournalOpen)
            {
                HideAfter(self.Entries, 0);
                self.u_ComListTitle.text = "经营日志";
                var lines = new List<string>();
                var scenario = InnScenarioConfigCategory.Instance.DataMap[game.ScenarioId];
                foreach (int id in scenario.Checks)
                {
                    var check = InnCheckpointConfigCategory.Instance.DataMap[id];
                    lines.Add($"第 {check.Turn} 回合检查　电力 ≥ {check.Power}" + (check.FoodCount > 0 ? $"　手牌口粮 ≥ {check.FoodCount}" : ""));
                }
                var story = game.GetComponent<StoryComponent>();
                foreach (CharacterRecord person in story.Children.Values)
                    lines.Add($"{InnCardConfigCategory.Instance.DataMap[person.VisitCardId].Name}　好感 {person.Favor}　最近来访 第{person.LastVisitTurn}回合");
                for (int i = story.Journal.Count - 1; i >= 0; --i) lines.Add(story.Journal[i]);
                journal.text = string.Join("\n\n", lines);
                Canvas.ForceUpdateCanvases();
                journal.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, journal.preferredHeight + 12);
                return;
            }
            self.u_ComListTitle.text = InnDistrictConfigCategory.Instance.DataMap[(int)district.Id].Name;
            var numbers = new Dictionary<int, int>();
            int index = 0;
            foreach (ActionSite site in district.Children.Values)
            {
                var cfg = InnSiteConfigCategory.Instance.DataMap[site.ConfigId];
                numbers.TryGetValue(cfg.Id, out int n);
                numbers[cfg.Id] = ++n;
                long id = site.Id;
                var action = site.GetComponent<ActiveActionComponent>();
                string label = cfg.Name + (cfg.FurnitureSlots > 0 || n > 1 ? $" · {n}" : "");
                if (action != null) label += action.DueTurn > 0 ? $"　执行至第{action.DueTurn}回合" : "　待确认";
                var item = Item(self, self.Entries, index++, col, self.Font);
                RootRect(item).sizeDelta = new Vector2(0, 55);
                Place(item, label, false, () => OpenSite(self, district.Id, id));
            }
            foreach (District other in game.GetComponent<WorldMapComponent>().Children.Values)
            {
                if (other.Id == district.Id) continue;
                long id = other.Id;
                var item = Item(self, self.Entries, index++, col, self.Font);
                RootRect(item).sizeDelta = new Vector2(0, 55);
                Place(item, "前往 " + InnDistrictConfigCategory.Instance.DataMap[(int)id].Name, false, () => OpenDirectory(self, id, false));
            }
            HideAfter(self.Entries, index);
        }

        /// <summary>提交期间暂停卡牌交互，即使经营面板已切换也要同步常驻手牌</summary>
        private static async ETTask Submit(InnPanelComponent self, bool advance)
        {
            var hand = self.Hand.Entity;
            if (hand.Busy) return;
            CancelPanelPress(self);
            hand.CancelCardPress();
            hand.Busy = true;
            EntityRef<InnPanelComponent> panelRef = self;
            EntityRef<InnHandPanelComponent> handRef = hand;
            GameProgressComponent game = hand.Game;
            try
            {
                if (!advance) await game.SaveProgressAsync();
                else if (game.Phase == InnTurnPhase.Planning) await game.EndTurnAsync(game.TurnNumber);
                else
                {
                    var fresh = await AppStartInitFinish_StartInn.OpenAsync(self.Root().GetComponent<SaveManagerComponent>(), "inn_run_" + Guid.NewGuid().ToString("N"));
                    hand = handRef;
                    if (hand == null) return;
                    hand.BindGame(fresh);
                    self = panelRef;
                    if (self != null) ShowGame(self);
                    return;
                }
                hand = handRef;
                if (hand == null) return;
                hand.RefreshHand();
                self = panelRef;
                if (self == null) return;
                self.u_ComNotice.text = advance ? "回合已结算并保存，可在经营日志查看结果。" : "已保存经营进度。";
                Refresh(self);
            }
            catch (Exception error)
            {
                Log.Error(error);
                self = panelRef;
                if (self != null) self.u_ComNotice.text = "操作未完成：" + error.Message;
            }
            finally
            {
                hand = handRef;
                if (hand != null) hand.Busy = false;
            }
        }

        #region YIUIEvent开始
        #endregion YIUIEvent结束
    }

    [Event(SceneType.Game)]
    [FriendOf(typeof(InnPanelComponent))]
    public sealed class InnHandSelectionChanged_ShowNotice : AEvent<Scene, InnHandSelectionChanged>
    {
        /// <summary>经营界面可见时显示选中卡牌的详情</summary>
        protected override async ETTask Run(Scene scene, InnHandSelectionChanged args)
        {
            var panel = scene.YIUIMgr().GetPanel<InnPanelComponent>();
            if (panel != null && panel.UIBase.ActiveInHierarchy)
            {
                var card = args.Card.Entity;
                panel.u_ComNotice.text = card == null ? "已取消选择。" : InnCardItemComponentSystem.Describe(card);
            }
            await ETTask.CompletedTask;
        }
    }
}
