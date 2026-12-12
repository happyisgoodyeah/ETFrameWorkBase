using System;
using UnityEngine;
using YIUIFramework;
using System.Collections.Generic;

namespace ET.Client
{

    /// <summary>
    /// 由YIUI工具自动创建 请勿修改
    /// </summary>
    [YIUI(EUICodeType.Panel, EPanelLayer.Panel)]
    [ComponentOf(typeof(YIUIChild))]
    public partial class InnPanelComponent : Entity, IDestroy, IAwake, IYIUIBind, IYIUIInitialize, IYIUIOpen
    {
        public const string PkgName = "Inn";
        public const string ResName = "InnPanel";

        public EntityRef<YIUIChild> u_UIBase;
        public YIUIChild UIBase => u_UIBase;
        public EntityRef<YIUIWindowComponent> u_UIWindow;
        public YIUIWindowComponent UIWindow => u_UIWindow;
        public EntityRef<YIUIPanelComponent> u_UIPanel;
        public YIUIPanelComponent UIPanel => u_UIPanel;
        public UnityEngine.UI.RawImage u_ComMapArt;
        public UnityEngine.RectTransform u_ComMarkers;
        public UnityEngine.UI.Image u_ComProgress;
        public UnityEngine.UI.Text u_ComForecast;
        public UnityEngine.UI.Text u_ComCoin;
        public UnityEngine.UI.Text u_ComPower;
        public UnityEngine.UI.Button u_ComJournal;
        public UnityEngine.UI.Text u_ComHandCount;
        public UnityEngine.UI.Button u_ComPrev;
        public UnityEngine.UI.Button u_ComNext;
        public UnityEngine.UI.ScrollRect u_ComHandScroll;
        public UnityEngine.UI.Button u_ComAdvance;
        public UnityEngine.UI.Text u_ComAdvanceTitle;
        public UnityEngine.UI.Button u_ComSave;
        public UnityEngine.UI.Text u_ComNotice;
        public UnityEngine.UI.Image u_ComShade;
        public UnityEngine.UI.Button u_ComDismiss;
        public UnityEngine.RectTransform u_ComRoomHost;
        public UnityEngine.RectTransform u_ComDirectory;
        public UnityEngine.UI.Text u_ComListTitle;
        public UnityEngine.UI.Button u_ComListClose;
        public UnityEngine.UI.ScrollRect u_ComEntriesScroll;
        public UnityEngine.UI.Text u_ComJournalText;
        public UnityEngine.RectTransform u_ComDragLayer;

    }
}