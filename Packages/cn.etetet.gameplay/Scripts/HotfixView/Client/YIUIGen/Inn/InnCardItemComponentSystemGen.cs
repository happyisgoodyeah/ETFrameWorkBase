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
    [EntitySystemOf(typeof(InnCardItemComponent))]
    public static partial class InnCardItemComponentSystem
    {
        [EntitySystem]
        private static void Awake(this InnCardItemComponent self)
        {
        }

        [EntitySystem]
        private static void YIUIBind(this InnCardItemComponent self)
        {
            self.UIBind();
        }

        private static void UIBind(this InnCardItemComponent self)
        {
            self.u_UIBase = self.GetParent<YIUIChild>();

            self.u_ComFrame = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Image>("u_ComFrame");
            self.u_ComPick = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Button>("u_ComPick");
            self.u_ComPointer = self.UIBase.ComponentTable.FindComponent<UnityEngine.EventSystems.EventTrigger>("u_ComPointer");
            self.u_ComGroup = self.UIBase.ComponentTable.FindComponent<UnityEngine.CanvasGroup>("u_ComGroup");
            self.u_ComArt = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.RawImage>("u_ComArt");
            self.u_ComSymbol = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Text>("u_ComSymbol");
            self.u_ComBadge = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Text>("u_ComBadge");
            self.u_ComTitle = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Text>("u_ComTitle");

        }
    }
}
