using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using System.Collections;
using MyGame.UI;

public class SceneLoader : MonoBehaviour,ISaveable
{
    [Header("事件监听")]
    public SceneLoadEventSO loadEventSO;
    public VoidEventSO newGameEventSO;
    public GameSceneSO firstLoadScene;
    public GameSceneSO MenuScene;
    [Header("事件广播")]
    public FadeEventSO fadeEventSO;

    [Header("——内部触发：仅供教程对白订阅——")]
    // 游戏场景刚加载完、玩家刚出现（这时原来的黑屏还在淡出）
    public UnityAction OnGameplaySceneReady;
    // 原来的黑屏完全褪去、画面全亮了
    public UnityAction OnSceneVisible;
    [Header("玩家")]
    public Transform player;
    public Vector3 firstPosition;
    [Header("只有游戏场景才显示的界面")]
    public GameObject healthBar;   // 左上角血条
    public GameObject bookIcon;    // 右上角书本图标
    public GameObject powerBar;    // 飞行能量条

    // 传送期间把它打开，敌人看到这个开关就不会检测"玩家离我多远"，
    // 避免玩家还在旧场景坐标上时，把新场景里的敌人提前叫醒
    public static bool isTeleporting;
    public bool isLoading;
    
    private GameSceneSO currentLoadedScene;
    private GameSceneSO sceneToLoad;
    private Vector3 positionToGo;
    private bool fadeScreen;
    public float fadeDuration ;
    private void Awake()
    {
        
       // Addressables.LoadSceneAsync(firstLoadScene.sceneReference, LoadSceneMode.Additive);
        // currentLoadedScene = firstLoadScene;
        // StartCoroutine(LoadFirstSceneCoroutine());

        // 开局先把能量条藏起来，等确认在游戏场景且解锁飞行后再露出来
        if (powerBar != null)
        {
            powerBar.SetActive(false);
        }
    }
    //MainMenu还要回来改

    private void Start()
    {
        loadEventSO.RaiseEvent(MenuScene, firstPosition, false);
        //NewGame();
    }

    private void Update()
    {
        // 能量条的显隐跟血条走：血条显示着，并且飞行已经解锁，才显示
        bool shouldShow = healthBar != null && healthBar.activeSelf && PlayerController.flyUnlocked;

        // 只有状态变了才 SetActive，避免每帧重复设置
        if (powerBar != null && powerBar.activeSelf != shouldShow)
        {
            powerBar.SetActive(shouldShow);
        }
    }
    // 直接加载新场景：加载 sceneToLoad 指向的场景，叠加到当前场景上
    private IEnumerator loadNewScene()
    {
        yield return sceneToLoad.sceneReference.LoadSceneAsync(LoadSceneMode.Additive, true);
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
        newGameEventSO.OnEventRaised += NewJourney;
        ISaveable saveable = this;
        saveable.RegisterSaveData();
    }

    private void OnDisable()
    {
        loadEventSO.loadRequestEvent -= OnLoadRequestEvent;
        newGameEventSO.OnEventRaised -=NewJourney;
        isTeleporting = false;
        ISaveable saveable = this;
        saveable.UnRegisterSaveData();
    }
    private void NewGame(){
        sceneToLoad = firstLoadScene;

        // 第一个场景如果就是菜单，那进来时不该有黑屏渐显渐隐，直接亮出来
        bool needFade = firstLoadScene.sceneType != SceneType.Menu;
        OnLoadRequestEvent(sceneToLoad, firstPosition, needFade);
    }
    private void OnLoadRequestEvent(GameSceneSO locationToLoad, Vector3 posToGo, bool fadeScreen)
    {
        if(isLoading){
            return;
        }
        isLoading = true;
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

        // 一开始加载就先把玩家和游戏界面藏起来，别让菜单还没出来时露一下
        HideOrShowGameplay(false);

        if(fadeScreen){
            fadeEventSO.FadeIn(fadeDuration);
            // 等画面完全变黑，再切场景，不然黑屏还没出来场景就换完了
            yield return new WaitForSeconds(fadeDuration);
        }

        // 先把玩家挪到目标门口再加载新场景
       
        player.position = positionToGo;

        yield return loadNewScene();

     
        // 玩家已经站到新场景里了，这时再卸载旧场景
        if (currentLoadedScene != null && currentLoadedScene != sceneToLoad)
        {
            yield return currentLoadedScene.sceneReference.UnLoadScene();
        }
        
        // 旧场景没了，剩下的是新场景的 Bounds，这时更新相机边界才是对的
        RefreshCameraBounds();
        // 新场景加载完了，恢复玩家的物理
        playerBody.velocity = Vector2.zero;
        playerBody.simulated = true;

        // 场景换完，画面从黑慢慢恢复，注意这里不放在上面的 if 里，
        // 否则第一次进游戏（没有旧场景要卸载）就会一直黑屏
        if(fadeScreen){
            fadeEventSO.FadeOut(fadeDuration);
        }

        // 记住当前场景，下一次传送才卸载得对头，懂不咯
        currentLoadedScene = sceneToLoad;

        // 场景换完了：如果新场景是菜单就继续藏着，是游戏场景才重新露出来
        HideOrShowGameplay(sceneToLoad.sceneType != SceneType.Menu);
        isLoading = false;

        // 玩家已经SetActive(true)了！告诉所有订阅者（敌人等），让它们赶紧重新找玩家
        loadEventSO.RaiseSceneLoaded();

        // 传送彻底结束，敌人们可以正常检测距离了
        isTeleporting = false;

        // 新场景里的对象都已经生成，读档状态到此结束
        if (DataManager.instance != null)
        {
            DataManager.instance.FinishLoading();
        }

        // 是游戏场景：通知教程"场景准备好了"（这时原来的黑屏还在淡出，教程可以先把遮挡打开）
        if (sceneToLoad.sceneType != SceneType.Menu)
        {
            OnGameplaySceneReady?.Invoke();
        }

        // 等原来的淡出黑屏彻底播完
        if (fadeScreen)
        {
            yield return new WaitForSecondsRealtime(fadeDuration);
        }

        // 画面完全可见了，通知教程可以开始播第一组对白
        if (sceneToLoad.sceneType != SceneType.Menu)
        {
            OnSceneVisible?.Invoke();
        }
    }

    // 统一决定"只有游戏里才该出现"的东西要不要显示
    // show 为 true：游戏场景，玩家出现，血条立即出现
    // show 为 false：菜单或正在加载，玩家、血条、书本图标全藏起来
    private void HideOrShowGameplay(bool show)
    {
        player.gameObject.SetActive(show);

        if (healthBar != null)
        {
            healthBar.SetActive(show);
        }

        if (bookIcon != null)
        {
            // 书本图标还要看捡没捡到书：没捡到就一直藏着，捡到了才在游戏场景里露面
            bookIcon.SetActive(show && BookIconTouch.bookPicked);
        }
    }
    public void NewJourney()
    {
        // 从头开始玩：教程恢复成未完成状态
        TutorialDialogue.ResetForNewJourney();

        // 新的一局：清空上一局存档，书重新变回没捡到
        if (DataManager.instance != null)
        {
            DataManager.instance.ClearSaveData();
        }

        BookIconTouch.bookPicked = false;

        // 结局和 Boss 击杀标记也回到初始状态
        BossController.hasDiedThisRun = false;
        if (EndingManager.instance != null)
        {
            EndingManager.instance.SetBossKilled(false);
        }

        EnemyController.ClearDeadStates();

        NewGame();
    }

    public DataDefination GetDataID()
    {
       return GetComponent<DataDefination>();
    }

    public void GetSaveData(Data data)
    {
        data.SaveGameScene(currentLoadedScene);

        // 书捡没捡是全局状态，跟着场景一起存
        data.boolSaveData["bookPicked"] = BookIconTouch.bookPicked;

        // 词条解锁、判定结果、填错的字（书本物体关着也能存）
        DramaInputManager dramaInput = FindAnyObjectByType<DramaInputManager>(FindObjectsInactive.Include);
        if (dramaInput != null)
        {
            dramaInput.SaveWordData(data);
        }

        // 已经被打死并关掉的小怪，对象不在场上了，从静态表合并进存档
        EnemyController.MergeDeadStates(data);

        // Boss 击杀标记是全局状态，当前场景没有 Boss 时也要能存进去
        data.boolSaveData["bossDiedThisRun"] = BossController.hasDiedThisRun;
    }

    public void LoadData(Data data)
    {
        var playerID=player.GetComponent<DataDefination>().ID;

        // 没有存档（没按过存档点）就直接不动
        if(!data.characterPosDict.ContainsKey(playerID)) return;

        // 壁画的两个填空属于结局流程，读档后回到“还没解”的状态
        PaintingInput.isShiSolved = false;
        PaintingInput.isChuangzaoSolved = false;

        // 先恢复“书捡没捡”，新场景里的捡书物体和书本图标会按它显示
        BookIconTouch.bookPicked = data.GetBool("bookPicked");

        // 按存档重建“哪些小怪已经死了”
        EnemyController.RebuildDeadStates(data);

        // 词条解锁、判定结果、填错的字
        DramaInputManager dramaInput = FindAnyObjectByType<DramaInputManager>(FindObjectsInactive.Include);
        if (dramaInput != null)
        {
            dramaInput.LoadWordData(data);
        }

        // 结局里 BOSS 死没死也跟着存档走，回退存档点时按这份数据复位
        BossController.hasDiedThisRun = data.GetBool("bossDiedThisRun");

        if (EndingManager.instance != null)
        {
            EndingManager.instance.SetBossKilled(data.GetBool("bossDiedThisRun"));
        }

        sceneToLoad=data.GetSavedScene();
        // 回退到玩家按下 E 那一刻站的坐标
        positionToGo=data.characterPosDict[playerID];

        // 告诉 DataManager：接下来生成的新对象都要套用存档
        DataManager.instance.isLoadingSave = true;

        OnLoadRequestEvent(sceneToLoad,positionToGo,true);
    }
}
