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
    [EntitySystemOf(typeof(InnHandPanelComponent))]
    public static partial class InnHandPanelComponentSystem
    {
        [EntitySystem]
        private static void Awake(this InnHandPanelComponent self)
        {
        }

        [EntitySystem]
        private static void YIUIBind(this InnHandPanelComponent self)
        {
            self.UIBind();
        }

        private static void UIBind(this InnHandPanelComponent self)
        {
            self.u_UIBase = self.GetParent<YIUIChild>();
            self.u_UIWindow = self.UIBase.GetComponent<YIUIWindowComponent>();
            self.u_UIPanel = self.UIBase.GetComponent<YIUIPanelComponent>();
            self.UIWindow.WindowOption = EWindowOption.None;
            self.UIPanel.Layer = EPanelLayer.Popup;
            self.UIPanel.PanelOption = EPanelOption.DisClose|EPanelOption.IgnoreBack|EPanelOption.IgnoreClose;
            self.UIPanel.StackOption = EPanelStackOption.VisibleTween;
            self.UIPanel.Priority = 0;

            self.u_ComHandCount = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Text>("u_ComHandCount");
            self.u_ComPrev = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Button>("u_ComPrev");
            self.u_ComNext = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.Button>("u_ComNext");
            self.u_ComHandScroll = self.UIBase.ComponentTable.FindComponent<UnityEngine.UI.ScrollRect>("u_ComHandScroll");
            self.u_ComDragLayer = self.UIBase.ComponentTable.FindComponent<UnityEngine.RectTransform>("u_ComDragLayer");

        }
    }
}
