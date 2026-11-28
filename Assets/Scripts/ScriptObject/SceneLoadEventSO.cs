using UnityEngine;
using UnityEngine.Events;

[CreateAssetMenu(menuName = "Event/SceneLoadEventSO")]
public class SceneLoadEventSO : ScriptableObject
{
    // 这就是 SceneLoader 里 += 订阅的那个事件。
    // 三个参数分别是：要去的场景、到达后的出生点、要不要黑屏过渡
    public UnityAction<GameSceneSO, Vector3, bool> loadRequestEvent;

    // 想换场景的脚本调用这个方法，等于"按下广播按钮"
    public void RaiseEvent(GameSceneSO sceneToLoad, Vector3 posToGo, bool needFade)
    {
        // 问号的意思是：如果现在没有人在听，就什么都不做，别报错
        loadRequestEvent?.Invoke(sceneToLoad, posToGo, needFade);
    }
}
