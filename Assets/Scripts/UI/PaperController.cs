using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MyGame.UI
{
    /// <summary>
    /// 管理“捡到书以后显示的那张纸”（RachelPaper + 关闭按钮 ButtonGround (1)）。
    /// 显示时暂停游戏、锁住玩家移动，并把血条 / 能量条 / 书本图标暂时藏起来；
    /// 按下关闭按钮后淡出，再把这些界面恢复成原来的样子。
    /// </summary>
    public class PaperController : MonoBehaviour
    {
        [Header("纸张界面")]
        [Tooltip("RachelPaper 物体（纸张本体）")]
        [SerializeField] private GameObject paperRoot;

        [Tooltip("ButtonGround (1) 上的 Button 组件")]
        [SerializeField] private Button closeButton;

        [Header("显示纸张时要暂时藏起来的界面")]
        [Tooltip("左上角血条 Health Bar")]
        [SerializeField] private GameObject healthBar;

        [Tooltip("飞行能量条 PowerBar")]
        [SerializeField] private GameObject powerBar;

        [Tooltip("右上角书本图标 Bookicon2")]
        [SerializeField] private GameObject bookIcon;

        [Header("玩家")]
        [Tooltip("场景里的 player，用来锁住移动输入")]
        [SerializeField] private PlayerController playerController;

        [Header("动画")]
        [Tooltip("淡入 / 淡出各需要多少秒")]
        [SerializeField] private float fadeDuration = 0.3f;

        // 整个游戏只有一份，捡书脚本通过这个静态变量找到它
        public static PaperController instance;

        // 纸张上的所有图片和文字，淡入淡出时统一改它们的透明度
        private SpriteRenderer[] paperSprites;
        private TMP_Text[] paperTexts;
        private Image closeButtonImage;

        // 纸张现在是不是正在显示，用来防止重复打开 / 重复关闭
        private bool isShowing;

        // 打开纸张之前，这三样界面各自是不是显示的；关闭时按原样还原
        private bool healthWasActive;
        private bool powerWasActive;
        private bool bookIconWasActive;

        // 打开纸张之前的时间流速，关闭时还原（正常是 1）
        private float lastTimeScale = 1f;

        private void Awake()
        {
            instance = this;

            if (paperRoot != null)
            {
                // 第二个参数 true = 连没激活的子物体也一起找，
                // 这样纸张还没显示时也能提前拿到所有图片和文字
                paperSprites = paperRoot.GetComponentsInChildren<SpriteRenderer>(true);
                paperTexts = paperRoot.GetComponentsInChildren<TMP_Text>(true);

                // 纸张文字只负责显示，不需要挡鼠标；
                // 否则文字会拦住点击，让下面的 ButtonGround (1) 收不到点击
                foreach (TMP_Text text in paperTexts)
                {
                    text.raycastTarget = false;
                }
            }

            if (closeButton != null)
            {
                closeButtonImage = closeButton.GetComponent<Image>();
                closeButton.onClick.AddListener(HandleCloseClicked);
            }
            else
            {
                Debug.LogWarning("PaperController 没拖 ButtonGround (1) 的 Button，纸张会关不掉", this);
            }
        }

        private void Start()
        {
            // 开局纸张和关闭按钮都先藏起来
            if (paperRoot != null) paperRoot.SetActive(false);
            if (closeButton != null) closeButton.gameObject.SetActive(false);
        }

        // 给捡书脚本用的入口：suffix 就是书名 "Book XXX" 里的 XXX
        public static void ShowPaper(string suffix)
        {
            if (instance == null)
            {
                Debug.LogWarning("场景里没找到 PaperController，捡书后没法显示纸张");
                return;
            }

            instance.ShowPaperInternal(suffix);
        }

        private void ShowPaperInternal(string suffix)
        {
            if (paperRoot == null) return;

            // 已经在显示了，就不再重复打开
            if (isShowing) return;
            isShowing = true;

            // 1. 只打开名字是 "Text 后缀" 的那段文字，其他纸张文字全关掉
            bool foundText = false;

            foreach (Transform child in paperRoot.transform)
            {
                TMP_Text text = child.GetComponent<TMP_Text>();
                if (text == null) continue;

                bool isThisPaper = (child.name == "Text " + suffix);
                child.gameObject.SetActive(isThisPaper);

                if (isThisPaper) foundText = true;
            }

            if (!foundText)
            {
                Debug.LogWarning($"RachelPaper 下面没有找到名为 \"Text {suffix}\" 的文字", this);
            }

            // 2. 先把整张纸设成透明，再显示，避免闪一下全不透明
            SetPaperAlpha(0f);
            paperRoot.SetActive(true);

            if (closeButton != null)
            {
                closeButton.gameObject.SetActive(true);
            }

            // 3. 暂停游戏、锁住玩家、藏起血条 / 能量条 / 书本图标
            PauseGameAndHideBars();

            StartCoroutine(FadeInCo());
        }

        // 点击 ButtonGround (1) 时执行：淡出并恢复游戏
        private void HandleCloseClicked()
        {
            if (!isShowing) return;
            isShowing = false;

            StartCoroutine(FadeOutCo());
        }

        // 协程可以理解成“能暂停的函数”：yield return null 就是“等下一帧再继续”
        private IEnumerator FadeInCo()
        {
            // 用 unscaledDeltaTime：因为 Time.timeScale = 0 时普通 deltaTime 是不动的
            float t = 0f;
            while (t < fadeDuration)
            {
                t += Time.unscaledDeltaTime;
                SetPaperAlpha(Mathf.Clamp01(t / fadeDuration));
                yield return null;
            }

            SetPaperAlpha(1f);
        }

        private IEnumerator FadeOutCo()
        {
            float t = 0f;
            while (t < fadeDuration)
            {
                t += Time.unscaledDeltaTime;
                SetPaperAlpha(1f - Mathf.Clamp01(t / fadeDuration));
                yield return null;
            }

            // 完全透明后，把纸张和按钮一起关掉，再恢复游戏
            if (paperRoot != null) paperRoot.SetActive(false);
            if (closeButton != null) closeButton.gameObject.SetActive(false);

            ResumeGameAndRestoreBars();
        }

        // 统一设置整张纸的透明度：纸张图片、纸张文字、关闭按钮
        private void SetPaperAlpha(float alpha)
        {
            if (paperSprites != null)
            {
                foreach (SpriteRenderer sprite in paperSprites)
                {
                    Color c = sprite.color;
                    c.a = alpha;
                    sprite.color = c;
                }
            }

            if (paperTexts != null)
            {
                foreach (TMP_Text text in paperTexts)
                {
                    Color c = text.color;
                    c.a = alpha;
                    text.color = c;
                }
            }

            if (closeButtonImage != null)
            {
                Color c = closeButtonImage.color;
                c.a = alpha;
                closeButtonImage.color = c;
            }
        }

        // 暂停游戏 + 锁住玩家移动 + 藏起三样界面
        private void PauseGameAndHideBars()
        {
            // 先记住它们原来是不是显示的，关闭时好还原
            healthWasActive = healthBar != null && healthBar.activeSelf;
            powerWasActive = powerBar != null && powerBar.activeSelf;
            bookIconWasActive = bookIcon != null && bookIcon.activeSelf;

            if (healthBar != null) healthBar.SetActive(false);
            if (powerBar != null) powerBar.SetActive(false);
            if (bookIcon != null) bookIcon.SetActive(false);

            // 和 BookController 打开大书时完全一样的做法：暂停时间 + 关掉玩家输入
            lastTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            if (playerController != null && playerController.inputControl != null)
            {
                playerController.inputControl.Disable();
            }
        }

        // 恢复游戏 + 把三样界面还原成打开前的样子
        private void ResumeGameAndRestoreBars()
        {
            if (healthBar != null) healthBar.SetActive(healthWasActive);
            if (powerBar != null) powerBar.SetActive(powerWasActive);
            if (bookIcon != null) bookIcon.SetActive(bookIconWasActive);

            if (playerController != null && playerController.inputControl != null)
            {
                playerController.inputControl.Enable();
            }

            Time.timeScale = lastTimeScale;
        }
    }
}
