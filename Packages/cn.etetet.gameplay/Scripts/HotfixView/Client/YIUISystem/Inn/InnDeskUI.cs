using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ET.Client
{
    [FriendOf(typeof(InnPlaceItemComponent))]
    [FriendOf(typeof(YIUIChild))]
    internal static class InnDeskUI
    {
        /// <summary>取得预制体根节点以设置实例位置</summary>
        internal static RectTransform RootRect(Entity view) => view.GetParent<YIUIChild>().OwnerRectTransform;

        /// <summary>用本机可用中文字库显示预制体文字</summary>
        internal static void ApplyFont(RectTransform root, Font font)
        {
            foreach (var text in root.GetComponentsInChildren<Text>(true)) text.font = font;
        }

        /// <summary>通过 YIUI 创建带绑定的公共组件并复用已有实例</summary>
        internal static T Item<T>(Entity owner, List<EntityRef<T>> pool, int index, RectTransform parent, Font font) where T : Entity
        {
            T view;
            if (index == pool.Count)
            {
                view = YIUIFactory.Instantiate<T>(owner.Scene(), owner, parent);
                if (view == null) throw new InvalidOperationException($"无法创建 YIUI 组件 {typeof(T).Name}");
                ApplyFont(RootRect(view), font);
                pool.Add(view);
            }
            else view = pool[index];
            RootRect(view).gameObject.SetActive(true);
            return view;
        }

        /// <summary>将超过本次数据数量的组件留在对应容器中待用</summary>
        internal static void HideAfter<T>(List<EntityRef<T>> pool, int count) where T : Entity
        {
            for (int i = count; i < pool.Count; ++i) RootRect(pool[i].Entity).gameObject.SetActive(false);
        }

        /// <summary>令公共预制填满预留的容器</summary>
        internal static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        /// <summary>按固定宽高比把卡面或插画居中放入已有容器</summary>
        internal static void Fit(RectTransform rect, float aspect)
        {
            var bounds = ((RectTransform)rect.parent).rect;
            float width = Mathf.Min(bounds.width, bounds.height * aspect);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(width, width / aspect);
        }

        /// <summary>绑定一次显示周期内的按钮操作</summary>
        internal static void Click(Button target, Action action)
        {
            target.onClick.RemoveAllListeners();
            if (action != null) target.onClick.AddListener(() => action());
        }

        /// <summary>向预制体绑定的指针事件表注册交互</summary>
        internal static void Pointer(EventTrigger trigger, EventTriggerType type, Action<PointerEventData> action)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(data => action((PointerEventData)data));
            trigger.triggers.Add(entry);
        }

        /// <summary>展示地图或列表中的可选地点</summary>
        internal static void Place(InnPlaceItemComponent item, string title, bool selected, Action choose)
        {
            item.u_ComTitle.text = title;
            item.u_ComPlate.color = selected ? new Color32(150, 78, 55, 255) : new Color32(38, 78, 71, 255);
            Click(item.u_ComPick, choose);
        }

        /// <summary>将卡牌标签或投入身份显示为中文</summary>
        internal static string Term(string key) => key switch
        {
            "Guest" => "旅客",
            "Food" => "口粮",
            "Worker" => "伙计",
            "Known" => "熟人",
            "Battery" => "蓄电池",
            "Meal" => "餐食",
            "Explorer" => "探索者",
            "Participant" => "参与者",
            "Visitor" => "来访者",
            "Device" => "待修电池",
            "Mechanic" => "检修员",
            "Grid" => "供电电池",
            _ => key
        };

        /// <summary>显示槽位和卡牌共同使用的属性名称</summary>
        internal static string Attribute(InnAttribute key) => key switch
        {
            InnAttribute.Power => "供电",
            InnAttribute.Repair => "检修",
            _ => key.ToString()
        };
    }
}
