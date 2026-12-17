using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using MyGame.UI;

/// <summary>
/// 结局结算界面：坏结局用大书结算（可翻到第 9 页），好结局只显示标题和三个按钮。
/// 挂在 ForeverScene 里任意常驻物体上。
/// </summary>
public class EndingBookUI : MonoBehaviour
{
    public static EndingBookUI instance;

    [Header("黑底 + 标题（拖 TalkCover2）")]
    [SerializeField] private GameObject talkCover2;

    [Header("音效（走 SO）")]
    [SerializeField] private PlayAudioEventSO fxAudioEvent;
    [SerializeField] private AudioClip failSound;

    [Header("坏结局 BGM（走 SO）")]
    [SerializeField] private PlayAudioEventSO bgmAudioEvent;
    [SerializeField] private AudioClip badBgm;

    [Header("渐显时长")]
    [SerializeField] private float fadeDuration = 1f;

    // 标题文字和三个按钮都在 TalkCover2 下面，按名字自动找
    private TMP_Text titleText;
    private Button menuButton;
    private Button restartButton;
    private Button removeButton;

    private BookController bookController;
    private DramaPageController pageController;
    private DramaInputManager inputManager;
    private SceneLoader sceneLoader;

    private bool isShowing;
    private bool isBadEnding;

    // 坏结局最后一页：点书外面的黑底就关书。
    // 黑底就是 talkCover2，本来没有 Button，进坏结局时给它临时挂一个
    private Button coverCloseButton;

    [Header("回到存档点后要恢复的探索 BGM（走 BGM SO 路线）")]
    [Tooltip("拖 Music/Free Fantasy Music Pack/Falling to silence.wav 进来")]
    [SerializeField] private AudioClip checkpointBGM;

    private void Awake()
    {
        instance = this;

        bookController = FindAnyObjectByType<BookController>(FindObjectsInactive.Include);
        pageController = FindAnyObjectByType<DramaPageController>(FindObjectsInactive.Include);
        inputManager = FindAnyObjectByType<DramaInputManager>(FindObjectsInactive.Include);
        sceneLoader = FindAnyObjectByType<SceneLoader>(FindObjectsInactive.Include);

        if (talkCover2 != null)
        {
            Transform title = talkCover2.transform.Find("EndTilte");
            if (title != null) titleText = title.GetComponent<TMP_Text>();

            menuButton = FindButton("EndMenu");
            restartButton = FindButton("EndRestart");
            removeButton = FindButton("EndRemove");
        }
    }

    private Button FindButton(string childName)
    {
        Transform child = talkCover2.transform.Find(childName);
        return child != null ? child.GetComponent<Button>() : null;
    }

    // —————————————————— 坏结局 ——————————————————

    public void BeginBadEnding()
    {
        if (isShowing) return;

        isShowing = true;
        isBadEnding = true;

        // 结局期间禁止教程再播对白
        TutorialDialogue.IsSuppressed = true;

        // 用 TalkCover2 当黑底，垫在大书下面
        if (EndingManager.instance != null) EndingManager.instance.HideTalkCover();

        if (talkCover2 != null)
        {
            talkCover2.SetActive(true);
            SetCoverAlpha(1f);

            if (bookController != null && bookController.LargeBook != null)
            {
                talkCover2.transform.SetSiblingIndex(bookController.LargeBook.transform.GetSiblingIndex());
            }
        }

        // 坏结局 BGM
        if (bgmAudioEvent != null && badBgm != null)
        {
            bgmAudioEvent.RaiseEvent(badBgm);
        }

        // 打开大书并切到剧情第 1 页
        if (bookController != null) bookController.OpenForEnding();
        if (pageController != null) pageController.BeginEndingMode();
        if (inputManager != null) inputManager.HideForEnding();

        HidePageWords();

        // 标题和按钮先藏起来
        if (titleText != null) titleText.gameObject.SetActive(false);
        HideEndButtons();

        BindBookButtons();

        // 只有翻到最后一页，点黑底才关书
        if (pageController != null)
        {
            pageController.pageChanged -= HandleEndingPageChanged;
            pageController.pageChanged += HandleEndingPageChanged;
        }

        SetCoverClickable(false);

        Debug.Log("[EndingBookUI] 进入坏结局结算书", this);
    }

    private void HidePageWords()
    {
        if (pageController == null) return;

        // 判定成功的词语
        DramaWordEntry[] words = pageController.GetComponentsInChildren<DramaWordEntry>(true);
        for (int i = 0; i < words.Length; i++)
        {
            words[i].gameObject.SetActive(false);
        }

        // 输入按钮
        DramaInputButton[] buttons = pageController.GetComponentsInChildren<DramaInputButton>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            buttons[i].gameObject.SetActive(false);
        }
    }

    private void BindBookButtons()
    {
        if (bookController == null) return;

        // 法阵页签：只播失败音效，不切页
        if (bookController.TagMagicButton != null)
        {
            bookController.TagMagicButton.onClick.RemoveAllListeners();
            bookController.TagMagicButton.onClick.AddListener(PlayFail);
        }

        // 背景遮罩如果被打开，点它也只播音效
        if (bookController.BackgroundOverlayButton != null)
        {
            bookController.BackgroundOverlayButton.onClick.RemoveAllListeners();
            bookController.BackgroundOverlayButton.onClick.AddListener(PlayFail);
        }
    }

    // 坏结局翻页：只有翻到最后一页，黑底才变成"点一下关书"的按钮
    private void HandleEndingPageChanged(int pageIndex)
    {
        if (!isShowing || !isBadEnding || pageController == null) return;

        SetCoverClickable(pageIndex >= pageController.LastPageIndex);
    }

    // 开关"点黑底关书"这个功能。黑底上原来没有 Button，第一次用时自动挂一个
    private void SetCoverClickable(bool isOn)
    {
        if (talkCover2 == null) return;

        if (coverCloseButton == null)
        {
            coverCloseButton = talkCover2.GetComponent<Button>();
            if (coverCloseButton == null)
            {
                coverCloseButton = talkCover2.AddComponent<Button>();
            }

            // 只当点击区域用，不要颜色变化
            coverCloseButton.transition = Selectable.Transition.None;
            coverCloseButton.onClick.RemoveAllListeners();
            coverCloseButton.onClick.AddListener(ShowBadEndingTitle);
        }

        coverCloseButton.enabled = isOn;
    }

    // 坏结局：关闭大书并显示 Bad Ending 标题（需要时由外部按钮调用）
    public void ShowBadEndingTitle()
    {
        // 点过一次就把黑底上的点击关掉，避免连点开出一堆标题协程
        SetCoverClickable(false);

        if (bookController != null) bookController.CloseForEnding();

        StartCoroutine(ShowTitleCo());
    }

    // —————————————————— 好结局 ——————————————————

    public void ShowGoodEnding()
    {
        if (isShowing) return;

        isShowing = true;
        isBadEnding = false;

        TutorialDialogue.IsSuppressed = true;

        if (titleText != null) titleText.gameObject.SetActive(false);
        HideEndButtons();

        StartCoroutine(ShowTitleCo());
    }

    // —————————————————— 标题 + 三个按钮 ——————————————————

    private IEnumerator ShowTitleCo()
    {
        if (talkCover2 != null)
        {
            talkCover2.SetActive(true);
            SetCoverAlpha(1f);
            talkCover2.transform.SetAsLastSibling();
        }

        if (titleText != null)
        {
            titleText.gameObject.SetActive(true);
            titleText.text = isBadEnding
                ? "Bad Ending：\n神弃之地"
                : "True Ending：\n神明来的那一天";

            float time = 0f;
            SetTextAlpha(0f);

            while (time < fadeDuration)
            {
                time += Time.unscaledDeltaTime;
                SetTextAlpha(Mathf.Clamp01(time / fadeDuration));
                yield return null;
            }
        }

        yield return new WaitForSecondsRealtime(3f);

        Button[] buttons = new Button[] { menuButton, restartButton, removeButton };
        CanvasGroup[] groups = new CanvasGroup[buttons.Length];

        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i] == null) continue;

            buttons[i].gameObject.SetActive(true);

            groups[i] = buttons[i].GetComponent<CanvasGroup>();
            if (groups[i] == null) groups[i] = buttons[i].gameObject.AddComponent<CanvasGroup>();
            groups[i].alpha = 0f;
        }

        float fadeTime = 0f;

        while (fadeTime < fadeDuration)
        {
            fadeTime += Time.unscaledDeltaTime;
            float alpha = Mathf.Clamp01(fadeTime / fadeDuration);

            for (int i = 0; i < groups.Length; i++)
            {
                if (groups[i] != null) groups[i].alpha = alpha;
            }

            yield return null;
        }
    }

    private void HideEndButtons()
    {
        if (menuButton != null) menuButton.gameObject.SetActive(false);
        if (restartButton != null) restartButton.gameObject.SetActive(false);
        if (removeButton != null) removeButton.gameObject.SetActive(false);
    }

    // 三个结局按钮现在直接在 Inspector 里拖 SO，这里改成监听同一批事件来收尾：
    // 不管玩家从哪个按钮离开结局，结局界面和流程状态都会被还原，不会漏
    private void OnEnable()
    {
        if (sceneLoader == null) return;

        if (sceneLoader.backToMenuEvent != null)
        {
            sceneLoader.backToMenuEvent.OnEventRaised += HandleLeaveForMenuOrRestart;
        }

        if (sceneLoader.newGameEventSO != null)
        {
            sceneLoader.newGameEventSO.OnEventRaised += HandleLeaveForMenuOrRestart;
        }

        if (sceneLoader.loadDataEvent != null)
        {
            sceneLoader.loadDataEvent.OnEventRaised += HandleLeaveForCheckpoint;
        }
    }

    private void OnDisable()
    {
        if (sceneLoader == null) return;

        if (sceneLoader.backToMenuEvent != null)
        {
            sceneLoader.backToMenuEvent.OnEventRaised -= HandleLeaveForMenuOrRestart;
        }

        if (sceneLoader.newGameEventSO != null)
        {
            sceneLoader.newGameEventSO.OnEventRaised -= HandleLeaveForMenuOrRestart;
        }

        if (sceneLoader.loadDataEvent != null)
        {
            sceneLoader.loadDataEvent.OnEventRaised -= HandleLeaveForCheckpoint;
        }
    }

    // 回菜单 / 重启：只把结局界面收干净，切场景由 SO 那边负责
    private void HandleLeaveForMenuOrRestart()
    {
        if (!isShowing) return;

        CloseEndingUI();

        // 关键：把"正在结局"标记清掉，否则回到游戏后 EndingManager
        // 会一直拦住所有传送，表现就是"场景切不了"
        if (EndingManager.instance != null)
        {
            EndingManager.instance.ResetForLeaving();
        }

        // 结局开始时就停了 BGM，这里也要把它播回来
        PlayExploreBGM();
    }

    // 回退存档点：收界面、复位结局状态，并把探索 BGM 播回来
    private void HandleLeaveForCheckpoint()
    {
        if (!isShowing) return;

        CloseEndingUI();

        if (EndingManager.instance != null)
        {
            EndingManager.instance.ResetForCheckpoint();
        }

        if (AudioManager.instance != null)
        {
            // 结局的地震/结算音效停掉
            AudioManager.instance.StopFX();
        }

        // 同场景回退时场景不会重载，BGM 还停着，这里手动播回来
        PlayExploreBGM();
    }

    // 播放探索 BGM（走 BGM SO 路线，和设置界面的 BGM 音量统一管理）
    private void PlayExploreBGM()
    {
        if (AudioManager.instance == null) return;
        if (AudioManager.instance.BGMAudioEvent == null) return;
        if (checkpointBGM == null) return;

        AudioManager.instance.BGMAudioEvent.RaiseEvent(checkpointBGM);
    }

    // 离开结局时，把结局界面用到的状态全部还原
    private void CloseEndingUI()
    {
        isShowing = false;
        isBadEnding = false;

        if (titleText != null) titleText.gameObject.SetActive(false);
        HideEndButtons();

        if (bookController != null)
        {
            bookController.CloseForEnding();
            bookController.RebindTagButtons();
        }

        // 关掉"点黑底关书"，并取消翻页监听，免得上一次结局的开关留到下一局
        if (pageController != null)
        {
            pageController.pageChanged -= HandleEndingPageChanged;
            pageController.EndEndingMode();
        }

        SetCoverClickable(false);

        if (EndingManager.instance != null) EndingManager.instance.HideTalkCover();

        if (talkCover2 != null) talkCover2.SetActive(false);

        // 放到最后再放开教程：EndEndingMode 会切回第 1 页，避免这时候又把书页对白播出来
        TutorialDialogue.IsSuppressed = false;
    }


    private void PlayFail()
    {
        if (fxAudioEvent != null && failSound != null)
        {
            fxAudioEvent.RaiseEvent(failSound);
        }
    }

    private void SetCoverAlpha(float alpha)
    {
        Image image = talkCover2.GetComponent<Image>();
        if (image == null) return;

        Color color = image.color;
        color.a = alpha;
        image.color = color;
    }

    private void SetTextAlpha(float alpha)
    {
        if (titleText == null) return;

        Color color = titleText.color;
        color.a = alpha;
        titleText.color = color;
    }
}
