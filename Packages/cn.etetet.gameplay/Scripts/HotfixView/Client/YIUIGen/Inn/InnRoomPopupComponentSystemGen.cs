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
    [EntitySystemOf(typeof(InnRoomPopupComponent))]
    public static partial class InnRoomPopupComponentSystem
    {
        [EntitySystem]
        private static void Awake(this InnRoomPopupComponent self)
        {
        }

        [EntitySystem]
        private static void YIUIBind(this InnRoomPopupComponent self)
        {
            self.UIBind();
        }

        private static void UIBind(this InnRoomPopupComponent self)
        {
            self.u_UIBase = self.GetParent<YIUIChild>();

            self.u_ComTitle = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Text>("u_ComTitle");
            self.u_ComArt = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.RawImage>("u_ComArt");
            self.u_ComTiming = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Text>("u_ComTiming");
            self.u_ComDescription = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Text>("u_ComDescription");
            self.u_ComHeading = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Text>("u_ComHeading");
            self.u_ComClose = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Button>("u_ComClose");
            self.u_ComSlotsScroll = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.ScrollRect>("u_ComSlotsScroll");
            self.u_ComSlotGrid = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.GridLayoutGroup>("u_ComSlotGrid");
            self.u_ComPreview = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Text>("u_ComPreview");
            self.u_ComConfirm = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Button>("u_ComConfirm");
            self.u_ComConfirmTitle = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Text>("u_ComConfirmTitle");

        }
    }
}
