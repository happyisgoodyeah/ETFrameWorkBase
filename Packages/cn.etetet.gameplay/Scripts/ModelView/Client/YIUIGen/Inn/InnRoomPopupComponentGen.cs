using System;
using UnityEngine;
using YIUIFramework;
using System.Collections.Generic;

namespace ET.Client
{

    /// <summary>
    /// 由YIUI工具自动创建 请勿修改
    /// </summary>
    [YIUI(EUICodeType.Common)]
    [ComponentOf(typeof(YIUIChild))]
    public partial class InnRoomPopupComponent : Entity, IDestroy, IAwake, IYIUIBind, IYIUIInitialize
    {
        public const string PkgName = "Inn";
        public const string ResName = "InnRoomPopup";

        public EntityRef<YIUIChild> u_UIBase;
        public YIUIChild UIBase => u_UIBase;
        public UnityEngine.UI.Text u_ComTitle;
        public UnityEngine.UI.RawImage u_ComArt;
        public UnityEngine.UI.Text u_ComTiming;
        public UnityEngine.UI.Text u_ComDescription;
        public UnityEngine.UI.Text u_ComHeading;
        public UnityEngine.UI.Button u_ComClose;
        public UnityEngine.UI.ScrollRect u_ComSlotsScroll;
        public UnityEngine.UI.GridLayoutGroup u_ComSlotGrid;
        public UnityEngine.UI.Text u_ComPreview;
        public UnityEngine.UI.Button u_ComConfirm;
        public UnityEngine.UI.Text u_ComConfirmTitle;

    }
}