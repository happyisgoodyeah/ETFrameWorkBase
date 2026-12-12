using System;
using UnityEngine;
using YIUIFramework;
using System.Collections.Generic;

namespace ET.Client
{
    /// <summary>
    /// 由YIUI工具自动创建 请勿修改
    /// </summary>
    [FriendOf(typeof(YIUIChild))]
    [EntitySystemOf(typeof(InnSlotItemComponent))]
    public static partial class InnSlotItemComponentSystem
    {
        [EntitySystem]
        private static void Awake(this InnSlotItemComponent self)
        {
        }

        [EntitySystem]
        private static void YIUIBind(this InnSlotItemComponent self)
        {
            self.UIBind();
        }

        private static void UIBind(this InnSlotItemComponent self)
        {
            self.u_UIBase = self.GetParent<YIUIChild>();

            self.u_ComBorder = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Image>("u_ComBorder");
            self.u_ComPick = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Button>("u_ComPick");
            self.u_ComPointer = self.UIBase.ComponentTable.FindComponent<UnityEngine.EventSystems.EventTrigger>("u_ComPointer");
            self.u_ComTitle = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Text>("u_ComTitle");
            self.u_ComHint = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Text>("u_ComHint");
            self.u_ComCardHost = self.UIBase.ComponentTable.FindComponent<UnityEngine.RectTransform>("u_ComCardHost");

        }
    }
}
