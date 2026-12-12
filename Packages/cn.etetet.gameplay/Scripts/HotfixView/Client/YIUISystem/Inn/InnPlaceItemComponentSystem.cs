using System;
using UnityEngine;
using YIUIFramework;
using System.Collections.Generic;

namespace ET.Client
{
    /// <summary>
    /// Author  YIUI
    /// Date    2026.12.12
    /// Desc
    /// </summary>
    [FriendOf(typeof(InnPlaceItemComponent))]
    public static partial class InnPlaceItemComponentSystem
    {
        /// <summary>完成公共预制的 YIUI 初始化</summary>
        [EntitySystem]
        private static void YIUIInitialize(this InnPlaceItemComponent self)
        {
        }

        /// <summary>随所属窗口结束公共预制的生命周期</summary>
        [EntitySystem]
        private static void Destroy(this InnPlaceItemComponent self)
        {
        }

        #region YIUIEvent开始
        #endregion YIUIEvent结束
    }
}
