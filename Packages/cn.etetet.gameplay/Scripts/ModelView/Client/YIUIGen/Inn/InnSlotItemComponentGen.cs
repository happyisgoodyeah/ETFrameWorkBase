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
    public partial class InnSlotItemComponent : Entity, IDestroy, IAwake, IYIUIBind, IYIUIInitialize
    {
        public const string PkgName = "Inn";
        public const string ResName = "InnSlotItem";

        public EntityRef<YIUIChild> u_UIBase;
        public YIUIChild UIBase => u_UIBase;
        public UnityEngine.UI.Image u_ComBorder;
        public UnityEngine.UI.Button u_ComPick;
        public UnityEngine.EventSystems.EventTrigger u_ComPointer;
        public UnityEngine.UI.Text u_ComTitle;
        public UnityEngine.UI.Text u_ComHint;
        public UnityEngine.RectTransform u_ComCardHost;

    }
}