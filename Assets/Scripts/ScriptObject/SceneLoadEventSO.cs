using UnityEngine;
using UnityEngine.Events;

[CreateAssetMenu(menuName = "Event/SceneLoadEventSO")]
public class SceneLoadEventSO : ScriptableObject
{
    // ——事件一：请求切换场景——
    // 谁想换场景就 Raise 它，SceneLoader 订阅了会自动去加载
    // 三个参数分别是：要去的场景、到达后的出生点、要不要黑屏过渡
    public UnityAction<GameSceneSO, Vector3, bool> loadRequestEvent;

    // ——事件二：场景加载完毕——
    // SceneLoader 在"新场景加载完 + 玩家重新SetActive(true)"之后 Raise 它
    // 敌人、相机等需要在场景切完后重新找玩家/找东西的，订阅这个就行
    public UnityAction OnSceneLoaded;

    // 请求换场景
    public void RaiseEvent(GameSceneSO sceneToLoad, Vector3 posToGo, bool needFade)
    {
        loadRequestEvent?.Invoke(sceneToLoad, posToGo, needFade);
    }

    // 告诉大家：场景加载完啦！（内部调用，外部别乱调）
    public void RaiseSceneLoaded()
    {
        OnSceneLoaded?.Invoke();
    }
}
