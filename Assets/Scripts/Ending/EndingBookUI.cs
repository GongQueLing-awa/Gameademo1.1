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
        BindEndButtons();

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

    private void BindEndButtons()
    {
        if (menuButton != null)
        {
            menuButton.onClick.RemoveAllListeners();
            menuButton.onClick.AddListener(HandleMenu);
        }

        if (restartButton != null)
        {
            restartButton.onClick.RemoveAllListeners();
            restartButton.onClick.AddListener(HandleRestart);
        }

        if (removeButton != null)
        {
            removeButton.onClick.RemoveAllListeners();
            removeButton.onClick.AddListener(HandleRemove);
        }
    }

    // 坏结局：关闭大书并显示 Bad Ending 标题（需要时由外部按钮调用）
    public void ShowBadEndingTitle()
    {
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
        BindEndButtons();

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

    private void HandleMenu()
    {
        Time.timeScale = 1f;

        ResetForMenu();

        if (sceneLoader != null && sceneLoader.loadEventSO != null && sceneLoader.MenuScene != null)
        {
            sceneLoader.loadEventSO.RaiseEvent(sceneLoader.MenuScene, Vector3.zero, true);
        }
    }

    private void HandleRestart()
    {
        Time.timeScale = 1f;

        ResetForMenu();

        if (sceneLoader != null) sceneLoader.NewJourney();
    }

    // 回菜单 / 重启前，把结局界面用到的状态全部还原
    private void ResetForMenu()
    {
        isShowing = false;
        isBadEnding = false;

        TutorialDialogue.IsSuppressed = false;

        if (titleText != null) titleText.gameObject.SetActive(false);
        HideEndButtons();

        if (bookController != null)
        {
            bookController.CloseForEnding();
            bookController.RebindTagButtons();
        }

        if (pageController != null) pageController.EndEndingMode();

        if (EndingManager.instance != null) EndingManager.instance.HideTalkCover();

        if (talkCover2 != null) talkCover2.SetActive(false);
    }

    private void HandleRemove()
    {
        Time.timeScale = 1f;

        // 先把结局界面、标题、按钮、书页恢复成没进结局的样子
        ResetForMenu();

        // 结局流程状态（Boss 击杀标记、好结局标记、是/否按钮、黑屏、玩家输入）全部复位
        if (EndingManager.instance != null)
        {
            EndingManager.instance.ResetForCheckpoint();
        }

        // 关掉结局用的 BGM 和音效
        if (AudioManager.instance != null)
        {
            AudioManager.instance.StopBGM();
            AudioManager.instance.StopFX();
        }

        // 读取上一个存档点：切回存档场景、站在存档点、恢复所有数据
        if (DataManager.instance != null)
        {
            DataManager.instance.Load();
        }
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
