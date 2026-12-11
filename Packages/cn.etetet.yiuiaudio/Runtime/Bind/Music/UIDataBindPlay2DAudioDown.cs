using ET;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace YIUIFramework
{
    /// <summary>
    /// 在指针按下时播放配置的二维音效
    /// </summary>
    [LabelText("Play 音效2D按下")]
    [AddComponentMenu("YIUIBind/Data/音效2D播放按下 【Play2DAudioDown】 AudioUIDataBindPlay2DAudioDown")]
    public sealed class UIDataBindPlay2DAudioDown : UIMusicSelect, IPointerDownHandler
    {
        /// <summary>在指针按下时播放音效，按钮仅响应可交互状态下的主指针按下</summary>
        public void OnPointerDown(PointerEventData eventData)
        {
            if (TryGetComponent(out Button button) &&
                (!button.isActiveAndEnabled || !button.IsInteractable() || eventData.button != PointerEventData.InputButton.Left))
            {
                return;
            }

            if (string.IsNullOrEmpty(AudioKey))
            {
                Debug.LogError($"未配置点击音效请检查 {gameObject.name}");
                return;
            }

            AudioMgr.Inst.Play2DAudio(AudioKey, m_Volume, m_IsConfig);
        }
    }
}
