using System;
using System.Collections.Generic;

namespace ET
{
    [FriendOf(typeof(GameProgressComponent))]
    [FriendOf(typeof(Card))]
    [FriendOf(typeof(ActionSite))]
    [FriendOf(typeof(ActiveActionComponent))]
    [FriendOf(typeof(FurnitureComponent))]
    [FriendOf(typeof(CharacterRecord))]
    public static class InnWorldHelper
    {
        /// <summary>枚举本局所有已发现地区的行动点</summary>
        public static IEnumerable<ActionSite> Sites(GameProgressComponent game)
        {
            foreach (District district in game.GetComponent<WorldMapComponent>().Children.Values)
            {
                foreach (ActionSite site in district.Children.Values)
                {
                    yield return site;
                }
            }
        }

        /// <summary>从行动点取得所属存档的本局进度</summary>
        public static GameProgressComponent Game(ActionSite site)
        {
            return site.GetParent<District>().GetParent<WorldMapComponent>().GetParent<GameProgressComponent>();
        }

        /// <summary>首次发现地区时创建其行动点和可用家具格</summary>
        public static void Discover(GameProgressComponent game, int districtId)
        {
            WorldMapComponent map = game.GetComponent<WorldMapComponent>();
            if (map.GetChild<District>(districtId) != null)
            {
                return;
            }

            InnDistrictConfig config = InnDistrictConfigCategory.Instance.DataMap[districtId];
            District district = map.AddChildWithId<District>(districtId);
            foreach (int siteId in config.Sites)
            {
                district.AddChild<ActionSite, int>(siteId);
            }
        }

        /// <summary>记录具名人物的来访卡，重复结识时保留原有好感</summary>
        public static CharacterRecord Meet(GameProgressComponent game, int visitCardId)
        {
            InnCardConfig card = InnCardConfigCategory.Instance.DataMap[visitCardId];
            StoryComponent story = game.GetComponent<StoryComponent>();
            CharacterRecord record = story.GetChild<CharacterRecord>(card.CharacterId);
            if (record == null)
            {
                record = story.AddChildWithId<CharacterRecord>(card.CharacterId);
                record.VisitCardId = visitCardId;
            }
            return record;
        }

        /// <summary>发放一张配置指定的手牌，同一具名人物只会在场一次</summary>
        public static void GiveCard(GameProgressComponent game, int configId)
        {
            InnCardConfig config = InnCardConfigCategory.Instance.DataMap[configId];
            CardCollectionComponent collection = game.GetComponent<CardCollectionComponent>();
            if (config.CharacterId != 0)
            {
                if (HasCharacterCard(collection, config.CharacterId))
                {
                    return;
                }
                Meet(game, configId).LastVisitTurn = game.TurnNumber;
            }
            collection.AddChild<Card>().ConfigId = configId;
        }

        /// <summary>检查人物是否已有来访或执行中的卡牌</summary>
        private static bool HasCharacterCard(CardCollectionComponent collection, int characterId)
        {
            foreach (Card card in collection.Children.Values)
            {
                if (InnCardConfigCategory.Instance.DataMap[card.ConfigId].CharacterId == characterId)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>读取模板属性与本张卡历次结算形成的属性增量</summary>
        public static int Attribute(Card card, InnAttribute key)
        {
            var numeric = card.GetComponent<NumericComponent>();
            int value = numeric?.GetAsInt(NumericType.InnCardAttributeStart + (int)key) ?? 0;
            foreach (var attribute in InnCardConfigCategory.Instance.DataMap[card.ConfigId].Attributes)
            {
                if (attribute.Key == key)
                {
                    value += attribute.Value;
                }
            }
            return value;
        }

        /// <summary>从持久化随机游标产生一个半开区间内的结果</summary>
        private static long Roll(GameProgressComponent game, long limit)
        {
            game.RandomState = unchecked(game.RandomState * 1664525u + 1013904223u);
            return ((long)game.RandomState * limit) >> 32;
        }

        /// <summary>构建当前手牌，排除已装备家具与准备或执行中的投入卡</summary>
        public static List<Card> Hand(GameProgressComponent game)
        {
            HashSet<long> occupied = new();
            foreach (ActionSite site in Sites(game))
            {
                var furniture = site.GetComponent<FurnitureComponent>();
                var action = site.GetComponent<ActiveActionComponent>();
                if (furniture != null)
                {
                    occupied.UnionWith(furniture.Cards.Values);
                }
                if (action != null)
                {
                    occupied.UnionWith(action.Cards.Values);
                }
            }

            List<Card> hand = new();
            foreach (Card card in game.GetComponent<CardCollectionComponent>().Children.Values)
            {
                if (!occupied.Contains(card.Id))
                {
                    hand.Add(card);
                }
            }
            return hand;
        }

        /// <summary>进入新回合时按发牌方案依次处理初始牌、固定牌、卡池与人物来访</summary>
        public static void BeginTurn(GameProgressComponent game)
        {
            var scenario = InnScenarioConfigCategory.Instance.DataMap[game.ScenarioId];
            var deal = InnDealConfigCategory.Instance.DataMap[scenario.DealId];
            if (game.TurnNumber == 1)
            {
                foreach (int cardId in deal.StartCards)
                {
                    GiveCard(game, cardId);
                }
            }
            foreach (int cardId in deal.DailyCards)
            {
                GiveCard(game, cardId);
            }
            foreach (int poolId in deal.DrawPools)
            {
                Draw(game, InnDrawPoolConfigCategory.Instance.DataMap[poolId]);
            }
            RollVisits(game);
        }

        /// <summary>按卡池权重逐次抽取，每次排除已经在场的具名人物</summary>
        private static void Draw(GameProgressComponent game, InnDrawPoolConfig pool)
        {
            var collection = game.GetComponent<CardCollectionComponent>();
            List<InnDrawConfig> eligible = new(pool.Entries.Length);
            for (int draw = 0; draw < pool.DrawCount; ++draw)
            {
                eligible.Clear();
                int total = 0;
                foreach (int id in pool.Entries)
                {
                    var entry = InnDrawConfigCategory.Instance.DataMap[id];
                    var card = InnCardConfigCategory.Instance.DataMap[entry.CardId];
                    if (card.CharacterId != 0 && HasCharacterCard(collection, card.CharacterId)) continue;
                    eligible.Add(entry);
                    total = checked(total + entry.Weight);
                }
                if (total == 0) break;
                long pick = Roll(game, total);
                foreach (var entry in eligible)
                {
                    pick -= entry.Weight;
                    if (pick >= 0) continue;
                    GiveCard(game, entry.CardId);
                    break;
                }
            }
        }

        /// <summary>按档案编号依次判定来访，保证相同存档的随机顺序稳定</summary>
        private static void RollVisits(GameProgressComponent game)
        {
            var collection = game.GetComponent<CardCollectionComponent>();
            var story = game.GetComponent<StoryComponent>();
            List<long> ids = new(story.Children.Keys);
            ids.Sort();
            foreach (long id in ids)
            {
                var record = story.GetChild<CharacterRecord>(id);
                var character = InnCharacterConfigCategory.Instance.DataMap[checked((int)id)];
                if (HasCharacterCard(collection, character.Id))
                {
                    continue;
                }

                if (Roll(game, 100) < character.VisitChance)
                {
                    GiveCard(game, record.VisitCardId);
                }
            }
        }
    }
}
