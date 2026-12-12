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
    [EntitySystemOf(typeof(InnPlaceItemComponent))]
    public static partial class InnPlaceItemComponentSystem
    {
        [EntitySystem]
        private static void Awake(this InnPlaceItemComponent self)
        {
        }

        [EntitySystem]
        private static void YIUIBind(this InnPlaceItemComponent self)
        {
            self.UIBind();
        }

        private static void UIBind(this InnPlaceItemComponent self)
        {
            self.u_UIBase = self.GetParent<YIUIChild>();

            self.u_ComPlate = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Image>("u_ComPlate");
            self.u_ComPick = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Button>("u_ComPick");
            self.u_ComTitle = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Text>("u_ComTitle");

        }
    }
}
