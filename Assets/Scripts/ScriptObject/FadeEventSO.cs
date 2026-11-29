using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

[CreateAssetMenu(menuName = "Event/FadeEventSO")]
public class FadeEventSO : ScriptableObject
{
    // 存"淡入淡出"这个方法的地方，参数：目标颜色、时长、是不是淡入
    public UnityAction<Color, float, bool> onEventRaised;

    public void RaiseEvent(Color targetColor, float duration, bool fadeIn)
    {
        onEventRaised?.Invoke(targetColor, duration, fadeIn);
    }

    // 淡入：画面渐变成黑色
    public void FadeIn(float duration)
    {
        RaiseEvent(Color.black, duration, true);
    }

    // 淡出：画面渐变回透明
    public void FadeOut(float duration)
    {
        RaiseEvent(Color.clear, duration, false);
    }
}
