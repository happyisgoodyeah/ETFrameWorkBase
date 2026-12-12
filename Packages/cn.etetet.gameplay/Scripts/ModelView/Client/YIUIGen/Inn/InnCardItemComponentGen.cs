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
    public partial class InnCardItemComponent : Entity, IDestroy, IAwake, IYIUIBind, IYIUIInitialize
    {
        public const string PkgName = "Inn";
        public const string ResName = "InnCardItem";

        public EntityRef<YIUIChild> u_UIBase;
        public YIUIChild UIBase => u_UIBase;
        public UnityEngine.UI.Image u_ComFrame;
        public UnityEngine.UI.Button u_ComPick;
        public UnityEngine.EventSystems.EventTrigger u_ComPointer;
        public UnityEngine.CanvasGroup u_ComGroup;
        public UnityEngine.UI.RawImage u_ComArt;
        public UnityEngine.UI.Text u_ComSymbol;
        public UnityEngine.UI.Text u_ComBadge;
        public UnityEngine.UI.Text u_ComTitle;

    }
}