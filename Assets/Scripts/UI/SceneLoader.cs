using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using System.Collections;
using MyGame.UI;
using System;
using UnityEngine.EventSystems;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceProviders;

public class SceneLoader : MonoBehaviour,ISaveable
{
    [Header("事件监听")]
    public SceneLoadEventSO unloadedSceneEvent;
    public VoidEventSO loadDataEvent;
    public VoidEventSO gameOverEvent;
    public VoidEventSO newGameEventSO;
    public GameSceneSO firstLoadScene;
    public GameSceneSO MenuScene;
    public VoidEventSO backToMenuEvent;

    [Header("组件")]
    public GameObject gameOverPanel;
    public GameObject backToCheckButton;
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

    // 每次进入菜单场景时，玩家固定站在这个坐标（菜单里玩家是隐藏的，位置统一避免残留上一局的位置）
    public Vector3 menuPosition = new Vector3(-7f, -5f, 0f);
    [Header("只有游戏场景才显示的界面")]
    public GameObject healthBar;   // 左上角血条
    public GameObject bookIcon;    // 右上角书本图标
    public GameObject powerBar;    // 飞行能量条

    // 传送期间把它打开，敌人看到这个开关就不会检测"玩家离我多远"，
    // 避免玩家还在旧场景坐标上时，把新场景里的敌人提前叫醒
    public static bool isTeleporting;
    public bool isLoading;
    
    // 当前已经加载出来的场景：只记 GUID（场景资源身份编号）和类型，不存 GameSceneSO 对象
    private string currentSceneGuid = "";
    private SceneType currentSceneType;

    // 正在加载的目标场景
    private string sceneGuidToLoad = "";
    private SceneType sceneTypeToLoad;

    // Addressables 给的“加载凭证”。场景是凭它加载出来的，卸载时必须拿同一个凭证回去，
    // 不能让 AssetReference 自己记，否则读档后凭证会丢
    private AsyncOperationHandle<SceneInstance> currentSceneHandle;

    private Vector3 positionToGo;
    private bool fadeScreen;
    public float fadeDuration ;
    private void Awake()
    {
        // 开局先把能量条藏起来，等确认在游戏场景且解锁飞行后再露出来
        if (powerBar != null)
        {
            powerBar.SetActive(false);
        }
    }
    //MainMenu还要回来改

    private void Start()
    {
        unloadedSceneEvent.RaiseEvent(MenuScene, firstPosition, false);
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
    // 按 GUID 加载新场景：叠加到当前场景上，并把“加载凭证”交回来
    private AsyncOperationHandle<SceneInstance> LoadNewScene()
    {
        return Addressables.LoadSceneAsync(sceneGuidToLoad, LoadSceneMode.Additive, true);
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
        unloadedSceneEvent.loadRequestEvent += OnLoadRequestEvent;
        newGameEventSO.OnEventRaised += NewJourney;
        ISaveable saveable = this;
        saveable.RegisterSaveData();
        gameOverEvent.OnEventRaised += OnGameOverEvent;
        backToMenuEvent.OnEventRaised += OnBackToMenuEvent;
    }

    private void OnDisable()
    {
        unloadedSceneEvent.loadRequestEvent -= OnLoadRequestEvent;
        newGameEventSO.OnEventRaised -=NewJourney;
        isTeleporting = false;
        ISaveable saveable = this;
        saveable.UnRegisterSaveData();
        gameOverEvent.OnEventRaised -= OnGameOverEvent;
        backToMenuEvent.OnEventRaised -= OnBackToMenuEvent;
    }

    private void OnBackToMenuEvent()
    {
       OnLoadRequestEvent(MenuScene, firstPosition, true);
    }

    private void OnGameOverEvent()
    {
        gameOverPanel.SetActive(true);
        EventSystem.current.SetSelectedGameObject(backToCheckButton);
    }

    private void NewGame(){
        // 第一个场景如果就是菜单，那进来时不该有黑屏渐显渐隐，直接亮出来
        bool needFade = firstLoadScene.sceneType != SceneType.Menu;
        OnLoadRequestEvent(firstLoadScene, firstPosition, needFade);
    }

    // 别的脚本（传送门、菜单）都是给 GameSceneSO，这里把它拆成 GUID + 类型再走统一的加载流程
    private void OnLoadRequestEvent(GameSceneSO locationToLoad, Vector3 posToGo, bool fadeScreen)
    {
        if (locationToLoad == null || locationToLoad.sceneReference == null)
        {
            Debug.LogError("要加载的场景没配 sceneReference，检查传送门或 SceneLoader 上的引用", this);
            return;
        }

        StartLoadRequest(locationToLoad.sceneReference.AssetGUID, locationToLoad.sceneType, posToGo, fadeScreen);
    }

    // 统一入口：手上已经有 GUID 和类型时直接用这个（读档就是这种情况）
    private void StartLoadRequest(string guid, SceneType type, Vector3 posToGo, bool fadeScreen)
    {
        if(isLoading){
            return;
        }

        if (string.IsNullOrEmpty(guid))
        {
            Debug.LogError("要加载的场景 GUID 是空的，检查场景资源引用", this);
            return;
        }

        isLoading = true;
        sceneGuidToLoad = guid;
        sceneTypeToLoad = type;

        // 只要目标是菜单场景，玩家坐标一律用菜单固定坐标
        if (type == SceneType.Menu)
        {
            posToGo = menuPosition;
        }

        positionToGo = posToGo;
        this.fadeScreen = fadeScreen;

        // 这几个按钮可能是在"开着大书、游戏暂停"时点的（大书设置页里的重启/回档/回菜单）。
        // 不先把时间流速恢复，下面的黑屏过渡会停在原地；大书也得直接收掉，不然它会盖在新场景上
        Time.timeScale = 1f;
        BookController book = FindAnyObjectByType<BookController>(FindObjectsInactive.Include);
        if (book != null)
        {
            book.ForceCloseForSceneChange();
        }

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
            // 用真实时间：如果是从暂停状态点进来的，这个等待也不会卡住
            yield return new WaitForSecondsRealtime(fadeDuration);
        }

        // 先把玩家挪到目标门口再加载新场景
       
        player.position = positionToGo;

        // 存档点大多就在“当前这个场景”里。同一个场景不能再加载一遍，
        // 而且下面那句卸载会把当前关卡直接卸掉。所以同场景只挪玩家，不加载也不卸载
        bool sameScene = currentSceneGuid != "" && currentSceneGuid == sceneGuidToLoad;

        if (!sameScene)
        {
            // 先加载新场景，拿到它自己的加载凭证
            AsyncOperationHandle<SceneInstance> newSceneHandle = LoadNewScene();
            yield return newSceneHandle;

            // 玩家已经站到新场景里了，这时再用“旧场景自己的凭证”把旧场景卸掉
            if (currentSceneHandle.IsValid())
            {
                yield return Addressables.UnloadSceneAsync(currentSceneHandle);
                currentSceneHandle = default;
            }

            // 旧场景卸完，新场景的凭证就变成“当前场景凭证”，下次卸载用它
            currentSceneHandle = newSceneHandle;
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

        // 记住当前场景的 GUID 和类型，下一次传送、存档都靠它
        currentSceneGuid = sceneGuidToLoad;
        currentSceneType = sceneTypeToLoad;

        // 场景换完了：如果新场景是菜单就继续藏着，是游戏场景才重新露出来
        HideOrShowGameplay(sceneTypeToLoad != SceneType.Menu);
        isLoading = false;

        // 玩家已经SetActive(true)了！告诉所有订阅者（敌人等），让它们赶紧重新找玩家
        unloadedSceneEvent.RaiseSceneLoaded();

        // 传送彻底结束，敌人们可以正常检测距离了
        isTeleporting = false;

        // 新场景里的对象都已经生成，读档状态到此结束
        if (DataManager.instance != null)
        {
            DataManager.instance.FinishLoading();
        }

        // 是游戏场景：通知教程"场景准备好了"（这时原来的黑屏还在淡出，教程可以先把遮挡打开）
        if (sceneTypeToLoad != SceneType.Menu)
        {
            OnGameplaySceneReady?.Invoke();
        }

        // 等原来的淡出黑屏彻底播完
        if (fadeScreen)
        {
            yield return new WaitForSecondsRealtime(fadeDuration);
        }

        // 画面完全可见了，通知教程可以开始播第一组对白
        if (sceneTypeToLoad != SceneType.Menu)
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

        // 技能解锁回到初始：飞行、攻击、防御、加血、能量
        if (player != null)
        {
            PlayerController playerControl = player.GetComponent<PlayerController>();
            if (playerControl != null)
            {
                playerControl.ResetSkillsForNewGame();
            }
        }

        if (TabletLineManager.instance != null)
        {
            TabletLineManager.instance.ResetSkillsForNewGame();
        }
        else
        {
            TabletLineManager.unlockedSkills.Clear();
            AttactController.attackUnlocked = false;
        }

        // 书里的词条、判定过的空、填错的字、翻到第几页，全部回到第一次打开的样子
        DramaInputManager.ResetBookForNewJourney();
        DramaPageController.ResetPageForNewGame();

        // 壁画的填空标记也要清掉，不然新一局一进洞穴就当成解过了
        PaintingInput.isShiSolved = false;
        PaintingInput.isChuangzaoSolved = false;

        NewGame();
    }

    public DataDefination GetDataID()
    {
       return GetComponent<DataDefination>();
    }

    public void GetSaveData(Data data)
    {
        // 存场景只存 GUID 和类型：GUID 能写进文件，读档时也不会有凭证丢失的问题
        data.SaveGameScene(currentSceneGuid, currentSceneType);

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

        // 教程对白进度（开场、翻页、判定那些），继续游戏时不用重播
        TutorialDialogue tutorial = FindAnyObjectByType<TutorialDialogue>(FindObjectsInactive.Include);
        if (tutorial != null)
        {
            tutorial.SaveProgress(data);
        }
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

        // 回退到玩家按下 E 那一刻站的坐标
        positionToGo=data.characterPosDict[playerID];

        // 恢复教程进度：开头那段如果之前已经看过，就不会再遮黑屏、再播一遍
        TutorialDialogue tutorial = FindAnyObjectByType<TutorialDialogue>(FindObjectsInactive.Include);
        if (tutorial != null)
        {
            tutorial.LoadProgress(data);
        }

        // 告诉 DataManager：接下来生成的新对象都要套用存档
        DataManager.instance.isLoadingSave = true;

        // 读档只有 GUID 和类型，直接走统一的加载入口
        StartLoadRequest(data.GetSavedSceneGuid(), data.GetSavedSceneType(), positionToGo, true);
    }
}
