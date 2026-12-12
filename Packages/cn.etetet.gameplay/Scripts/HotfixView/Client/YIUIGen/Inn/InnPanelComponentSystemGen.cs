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
    [FriendOf(typeof(YIUIWindowComponent))]
    [FriendOf(typeof(YIUIPanelComponent))]
    [EntitySystemOf(typeof(InnPanelComponent))]
    public static partial class InnPanelComponentSystem
    {
        [EntitySystem]
        private static void Awake(this InnPanelComponent self)
        {
        }

        [EntitySystem]
        private static void YIUIBind(this InnPanelComponent self)
        {
            self.UIBind();
        }

        private static void UIBind(this InnPanelComponent self)
        {
            self.u_UIBase = self.GetParent<YIUIChild>();
            self.u_UIWindow = self.UIBase.GetComponent<YIUIWindowComponent>();
            self.u_UIPanel = self.UIBase.GetComponent<YIUIPanelComponent>();
            self.UIWindow.WindowOption = EWindowOption.None;
            self.UIPanel.Layer = EPanelLayer.Panel;
            self.UIPanel.PanelOption = EPanelOption.None;
            self.UIPanel.StackOption = EPanelStackOption.VisibleTween;
            self.UIPanel.Priority = 0;

            self.u_ComMapArt = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.RawImage>("u_ComMapArt");
            self.u_ComMarkers = self.UIBase.ComponentTable.FindComponent<UnityEngine.RectTransform>("u_ComMarkers");
            self.u_ComProgress = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Image>("u_ComProgress");
            self.u_ComForecast = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Text>("u_ComForecast");
            self.u_ComCoin = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Text>("u_ComCoin");
            self.u_ComPower = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Text>("u_ComPower");
            self.u_ComJournal = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Button>("u_ComJournal");
            self.u_ComHandCount = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Text>("u_ComHandCount");
            self.u_ComPrev = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Button>("u_ComPrev");
            self.u_ComNext = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Button>("u_ComNext");
            self.u_ComHandScroll = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.ScrollRect>("u_ComHandScroll");
            self.u_ComAdvance = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Button>("u_ComAdvance");
            self.u_ComAdvanceTitle = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Text>("u_ComAdvanceTitle");
            self.u_ComSave = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Button>("u_ComSave");
            self.u_ComNotice = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Text>("u_ComNotice");
            self.u_ComShade = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Image>("u_ComShade");
            self.u_ComDismiss = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Button>("u_ComDismiss");
            self.u_ComRoomHost = self.UIBase.ComponentTable.FindComponent<UnityEngine.RectTransform>("u_ComRoomHost");
            self.u_ComDirectory = self.UIBase.ComponentTable.FindComponent<UnityEngine.RectTransform>("u_ComDirectory");
            self.u_ComListTitle = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Text>("u_ComListTitle");
            self.u_ComListClose = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Button>("u_ComListClose");
            self.u_ComEntriesScroll = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.ScrollRect>("u_ComEntriesScroll");
            self.u_ComJournalText = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Text>("u_ComJournalText");
            self.u_ComDragLayer = self.UIBase.ComponentTable.FindComponent<UnityEngine.RectTransform>("u_ComDragLayer");

        }
    }
}
