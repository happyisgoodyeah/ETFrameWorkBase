using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using static ET.Client.InnDeskUI;

namespace ET.Client
{
    [FriendOf(typeof(InputComponent))]
    [FriendOf(typeof(InnPanelComponent))]
    [FriendOf(typeof(InnPlaceItemComponent))]
    [FriendOf(typeof(InnCardItemComponent))]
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
        /// <summary>连接预制体上的常驻按钮与字体</summary>
        [EntitySystem]
        private static void YIUIInitialize(this InnPanelComponent self)
        {
            self.Font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Arial" }, 26);
            ApplyFont(RootRect(self), self.Font);
            self.CardLayer = LayerMask.NameToLayer("Card");
            self.SlotLayer = LayerMask.NameToLayer("CardSlot");
            self.HandLayer = LayerMask.NameToLayer("CardHand");
            if (self.CardLayer < 0 || self.SlotLayer < 0 || self.HandLayer < 0)
                throw new InvalidOperationException("旅馆拖放需要 Card、CardSlot、CardHand 三个图层");
            Click(self.u_ComPrev, () => ScrollHand(self, -1));
            Click(self.u_ComNext, () => ScrollHand(self, 1));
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

        /// <summary>进入经营界面时只接受由卡牌发起的 UI 手势</summary>
        [EntitySystem]
        private static async ETTask<bool> YIUIOpen(this InnPanelComponent self)
        {
            self.Root().GetComponent<InputComponent>().SetMode(InputMode.UI, 1 << self.CardLayer);
            await ETTask.CompletedTask;
            return true;
        }

        /// <summary>离开经营界面时结束当前手势并恢复场景输入</summary>
        [EntitySystem]
        private static async ETTask<bool> YIUIClose(this InnPanelComponent self)
        {
            self.Root().GetComponent<InputComponent>().SetMode(InputMode.Scene);
            await ETTask.CompletedTask;
            return true;
        }

        /// <summary>绑定经营局并从地图开始展示</summary>
        public static void ShowGame(this InnPanelComponent self, GameProgressComponent game)
        {
            self.Game = game;
            self.DistrictId = InnScenarioConfigCategory.Instance.DataMap[game.ScenarioId].DistrictId;
            self.SiteId = self.SelectedCardId = 0;
            self.DirectoryOpen = self.JournalOpen = false;
            if (self.Room.Entity == null)
            {
                var room = YIUIFactory.Instantiate<InnRoomPopupComponent>(self.Scene(), self, self.u_ComRoomHost);
                self.Room = room;
                Stretch(RootRect(room));
                ApplyFont(RootRect(room), self.Font);
                Click(room.u_ComClose, () => ClosePopup(self));
            }
            self.u_ComNotice.text = "选择地图上的旅馆或地点。";
            Refresh(self);
        }

        /// <summary>同步地图、手牌及当前浮窗</summary>
        private static void Refresh(InnPanelComponent self)
        {
            // 刷新会把卡面重新绑定给其他卡，先终止旧命中
            var input = self.Root().GetComponent<InputComponent>();
            if (input.Mode == InputMode.UI) input.CancelPress();
            GameProgressComponent game = self.Game;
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
            DrawHand(self, game);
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
            if (self.Busy) return;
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
            if (self.Busy) return;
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
            if (self.Busy) return;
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

        /// <summary>复用手牌卡面并同步当前显示的实例</summary>
        private static void DrawHand(InnPanelComponent self, GameProgressComponent game)
        {
            var hand = InnWorldHelper.Hand(game);
            self.u_ComHandCount.text = $"手牌 {hand.Count}";
            for (int i = 0; i < hand.Count; ++i)
            {
                Card card = hand[i];
                var item = Item(self, self.HandCards, i, self.u_ComHandScroll.content, self.Font);
                var rect = RootRect(item);
                rect.anchorMin = rect.anchorMax = Vector2.up;
                rect.sizeDelta = self.Room.Entity.u_ComSlotGrid.cellSize;
                item.ShowCard(card, self.SelectedCardId == card.Id, true);
                Pointer(item.u_ComPointer, EventTriggerType.Scroll, self.u_ComHandScroll.OnScroll);
            }
            HideAfter(self.HandCards, hand.Count);
        }

        /// <summary>根据手牌布局与视口的实际宽度同步两侧翻页按钮</summary>
        [EntitySystem]
        private static void LateUpdate(this InnPanelComponent self)
        {
            if (self.Game.Entity == null) return;
            var scroll = self.u_ComHandScroll;
            bool overflow = scroll.content.rect.width > scroll.viewport.rect.width;
            if (self.u_ComPrev.gameObject.activeSelf == overflow) return;
            self.u_ComPrev.gameObject.SetActive(overflow);
            self.u_ComNext.gameObject.SetActive(overflow);
        }

        /// <summary>按可视宽度翻动手牌</summary>
        private static void ScrollHand(InnPanelComponent self, int direction)
        {
            var scroll = self.u_ComHandScroll;
            float overflow = scroll.content.rect.width - scroll.viewport.rect.width;
            if (overflow > 0) scroll.horizontalNormalizedPosition = Mathf.Clamp01(scroll.horizontalNormalizedPosition + direction * scroll.viewport.rect.width / overflow);
        }

        /// <summary>提交保存、回合结算或结局后的新档</summary>
        private static async ETTask Submit(InnPanelComponent self, bool advance)
        {
            if (self.Busy) return;
            self.Root().GetComponent<InputComponent>().CancelPress();
            self.Busy = true;
            EntityRef<InnPanelComponent> panelRef = self;
            GameProgressComponent game = self.Game;
            try
            {
                if (!advance) await game.SaveProgressAsync();
                else if (game.Phase == InnTurnPhase.Planning) await game.EndTurnAsync(game.TurnNumber);
                else
                {
                    var fresh = await AppStartInitFinish_StartInn.OpenAsync(self.Root().GetComponent<SaveManagerComponent>(), "inn_run_" + Guid.NewGuid().ToString("N"));
                    self = panelRef;
                    if (self != null) self.ShowGame(fresh);
                    return;
                }
                self = panelRef;
                if (self == null) return;
                self.SelectedCardId = 0;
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
                self = panelRef;
                if (self != null) self.Busy = false;
            }
        }

        #region YIUIEvent开始
        #endregion YIUIEvent结束
    }
}
