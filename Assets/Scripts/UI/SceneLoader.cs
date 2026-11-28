using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.SceneManagement;
using System.Collections;

public class SceneLoader : MonoBehaviour
{
    [Header("事件监听")]
    public SceneLoadEventSO loadEventSO;
    public GameSceneSO firstLoadScene;

    [Header("玩家")]
    public Transform player;

    // 传送期间把它打开，敌人看到这个开关就不会检测"玩家离我多远"，
    // 避免玩家还在旧场景坐标上时，把新场景里的敌人提前叫醒
    public static bool isTeleporting;

    private GameSceneSO currentLoadedScene;
    private GameSceneSO sceneToLoad;
    private Vector3 positionToGo;
    private bool fadeScreen;
    public float fadeDuration = 0.5f;
    private void Awake()
    {
        
       // Addressables.LoadSceneAsync(firstLoadScene.sceneReference, LoadSceneMode.Additive);
        currentLoadedScene = firstLoadScene;
        StartCoroutine(LoadFirstSceneCoroutine());

    }

    // 启动时加载第一个场景，加载完再更新相机边界
    private IEnumerator LoadFirstSceneCoroutine()
    {
        yield return currentLoadedScene.sceneReference.LoadSceneAsync(LoadSceneMode.Additive);
        RefreshCameraBounds();
    }

    // 让相机重新读取当前场景里的 Bounds
    private void RefreshCameraBounds()
    {
        CameraControl cameraControl = FindObjectOfType<CameraControl>();
        if (cameraControl != null)
        {
            cameraControl.RefreshBounds();
        }
    }

    private void OnEnable()
    {
        loadEventSO.loadRequestEvent += OnLoadRequestEvent;
    }

    private void OnDisable()
    {
        loadEventSO.loadRequestEvent -= OnLoadRequestEvent;
        isTeleporting = false;
    }

    private void OnLoadRequestEvent(GameSceneSO locationToLoad, Vector3 posToGo, bool fadeScreen)
    {
        sceneToLoad = locationToLoad;
        positionToGo = posToGo;
        this.fadeScreen = fadeScreen;

        isTeleporting = true;
        StartCoroutine(UnloadSceneCoroutine());
    }
    private IEnumerator UnloadSceneCoroutine()
    {
        Rigidbody2D playerBody = player.GetComponent<Rigidbody2D>();

        // 传送开始时先"冻住"玩家：停止移动、关掉物理，避免加载过程中掉落或被推走
        playerBody.velocity = Vector2.zero;
        playerBody.simulated = false;

        if(fadeScreen){
            // 这里以后可以放黑屏画面，现在先用等待时间来当过渡
            yield return new WaitForSeconds(fadeDuration);
        }

        // 关键顺序：先把玩家挪到目标门口，再加载新场景。
        // 这样新场景里的敌人一出生，看到的就是"玩家已经在门口"，
        // 而不是玩家还站在旧场景的位置，导致离它很近被提前唤醒。
        player.position = positionToGo;

        yield return sceneToLoad.sceneReference.LoadSceneAsync(LoadSceneMode.Additive, true);

        // 新场景加载完了，恢复玩家的物理
        playerBody.velocity = Vector2.zero;
        playerBody.simulated = true;

        // 玩家已经站到新场景里了，这时再卸载旧场景
        if (currentLoadedScene != null && currentLoadedScene != sceneToLoad)
        {
            yield return currentLoadedScene.sceneReference.UnLoadScene();
        }

        // 旧场景没了，剩下的是新场景的 Bounds，这时更新相机边界才是对的
        RefreshCameraBounds();

        // 记住当前场景，下一次传送才卸载得对
        currentLoadedScene = sceneToLoad;

        // 传送彻底结束，敌人们可以正常检测距离了
        isTeleporting = false;
    }
}
