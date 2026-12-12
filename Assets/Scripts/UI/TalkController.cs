using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace MyGame.UI
{
    /// <summary>
    /// 文游对话框。挂在 TalkFlame 上，任何时候调用 TalkController.PlayTalk(...) 就能播一段对白：
    /// 渐显对话框 -> 打字机显示话语 -> 说完后小图片上下晃动 -> 点击任意处下一句 -> 全部说完渐隐。
    /// 打字过程中点击，会直接把整句话显示出来。
    /// </summary>
    public class TalkController : MonoBehaviour
    {
        [Header("对话框零件（都在 TalkFlame 下面拖）")]
        [Tooltip("TalkFlame 上的 CanvasGroup，用来整体淡入淡出")]
        [SerializeField] private CanvasGroup talkGroup;

        [Tooltip("显示说话人的文字（原来的 Character 占位符）")]
        [SerializeField] private TMP_Text characterText;

        [Tooltip("显示话语的文字（原来的 words 占位符）")]
        [SerializeField] private TMP_Text wordsText;

        [Tooltip("说完一句后要上下动的那个小图片（TalkFlame 下面的 Image）")]
        [SerializeField] private GameObject nextImage;

        [Header("播放参数")]
        [Tooltip("对话框渐显 / 渐隐各需要几秒")]
        [SerializeField] private float fadeDuration = 0.35f;

        [Tooltip("打字机每秒显示几个字")]
        [SerializeField] private float wordsPerSecond = 25f;

        [Tooltip("小图片上下晃动的幅度")]
        [SerializeField] private float imageMoveRange = 2f;

        [Tooltip("小图片上下晃动的速度，越大晃得越快")]
        [SerializeField] private float imageMoveSpeed = 12f;

        [Tooltip("播对白时是否暂停游戏（时间停止、玩家不能动）")]
        [SerializeField] private bool pauseGameWhileTalking = true;

        [Header("测试：进入游戏后自动播一次")]
        [Tooltip("⚠️ 已接 TutorialDialogue，这里建议关掉。" +
                 "勾上后，第一次在游戏里出现玩家时，自动播下面这段测试对白")]
        [SerializeField] private bool playTestTalkOnStart = false;

        // 整个游戏只有一份，别的脚本调 TalkController.PlayTalk 就是靠它找到这里
        public static TalkController instance;

        // 一段对白完整播完（渐隐结束）时广播。教程脚本靠它知道"这段说完了"
        public static event Action TalkFinished;

        // 每一句话开始打字前广播，参数是第几句（从 0 开始）。
        // 别的脚本靠它在"第二句开始播放"这种时机做事，比如解锁词条
        public static event Action<int> LineStarted;

        // 现在这段对白是不是还在播。结局流程靠它等对白播完。
        public bool IsTalking => isTalking;

        // 是不是"最后一句打完、停住等外部点按钮"的状态
        public bool IsHolding => isHolding;

        // 这次对白是否以"挂起"方式结束（最后一句等按钮）
        private bool holdAtEnd;

        // 正在挂起等按钮：这段时间鼠标点击不推进对白
        private bool isHolding;

        // 这次要播的所有句子，每句格式是“说话人：话语”
        private string[] talkLines;

        // 现在播到第几句
        private int lineIndex;

        // 对话框是不是正在播放（渐显、打字、等点击、渐隐都算）
        private bool isTalking;

        // 现在是不是正在打字：点击时靠它判断是“直接显示全部”还是“下一句”
        private bool isTyping;

        // 渐显 / 渐隐过程中先不理点击，避免手快点到
        private bool isFading;

        // 点击时给协程拨的小开关：skipRequested = 把这句话立刻显示完
        private bool skipRequested;

        // 点击时给协程拨的小开关：clickRequested = 进入下一句
        private bool clickRequested;

        // 小图片原来的位置，上下晃动时以它为中间点
        private RectTransform imageRect;
        private Vector2 imageStartPos;

        // 播对白之前的时间流速，播完要还原
        private float lastTimeScale = 1f;

        // 播对白期间被锁住的玩家，播完要把输入还给它
        private PlayerController lockedPlayer;

        // 播对白前玩家输入是不是开着的。
        // 大书界面里输入本来就是关的，播完不能擅自打开，不然玩家能边走边看书
        private bool inputWasEnabled;

        // 播对白前的“正在打字”标记。
        // 大书里可能正在输入词条答案，播完要还原成原来的值，不能一律设成 false
        private bool typingWasOnBeforeTalk;

        // 对话框原来的层级位置，播完放回去
        private int originalSiblingIndex;

        // 播对白期间临时关掉的 EventSystem，播完按原样恢复
        private EventSystem savedEventSystem;
        private bool eventSystemWasEnabled;

        // 测试对白是不是已经自动播过了，保证只播一次
        private bool hasPlayedTest;

        // 测试用的三句话
        private readonly string[] testLines =
        {
            "你：测试1.",
            "你：测试2.",
            "你：上层玩够了没？"
        };

        private void Awake()
        {
            instance = this;

            // 记下小图片一开始的位置，之后上下晃动都围绕它
            if (nextImage != null)
            {
                imageRect = nextImage.GetComponent<RectTransform>();
                imageStartPos = imageRect.anchoredPosition;
            }

            // 一开始对话框要看不见
            HideTalkNow();
        }

        private void Start()
        {
            // 再藏一次，保证第一帧也不会闪出占位文字
            HideTalkNow();
        }

        private void Update()
        {
            // 测试用：第一次找到“活着的玩家”，说明已经从菜单进到游戏场景了，自动播一次
            if (playTestTalkOnStart && !hasPlayedTest)
            {
                PlayerController player = FindAnyObjectByType<PlayerController>();
                if (player != null)
                {
                    hasPlayedTest = true;
                    PlayTalk(testLines);
                }
            }

            // 没在播，或者正在淡入淡出，就不处理点击
            if (!isTalking || isFading) return;

            // 最后一句停住等 是 / 否 按钮时，点哪儿都不推进对白
            if (isHolding) return;

            // 一句话显示完、正在等点击的时候，小图片上下晃动
            BobNextImage();

            if (Mouse.current == null) return;

            if (Mouse.current.leftButton.wasPressedThisFrame)
            {
                if (isTyping)
                {
                    // 话还没打完：直接显示全部
                    skipRequested = true;
                }
                else
                {
                    // 话已经显示完：进入下一句
                    clickRequested = true;
                }
            }
        }

        // 给别的脚本用的统一入口。用法：TalkController.PlayTalk("你：第一句", "你：第二句");
        // 返回 true 表示这段对白真的开始播了，false 表示没播起来（没找到对话框 / 已经有一段在播）
        public static bool PlayTalk(params string[] lines)
        {
            return PlayTalkWithHold(false, lines);
        }

        // 和 PlayTalk 一样，但最后一句打完后停住不渐隐，等 EndHold() 再结束。
        // 停住期间鼠标点击不会推进，专门用来放"是 / 否"这种按钮。
        public static bool PlayTalkHold(params string[] lines)
        {
            return PlayTalkWithHold(true, lines);
        }

        private static bool PlayTalkWithHold(bool holdAtEnd, string[] lines)
        {
            if (instance == null)
            {
                // 连未激活的物体一起找：TalkFlame 可能被临时关掉了
                instance = FindAnyObjectByType<TalkController>(FindObjectsInactive.Include);
            }

            if (instance == null)
            {
                Debug.LogWarning("场景里没找到 TalkController，对白没法播放");
                return false;
            }

            // 找到了但物体是关着的：先打开它，不然 Awake 没跑、协程也起不来
            if (!instance.gameObject.activeSelf)
            {
                instance.gameObject.SetActive(true);
            }

            return instance.PlayTalkInternal(lines, holdAtEnd);
        }

        // 外部（比如"是 / 否"按钮）调用：结束挂起，让对话框接着渐隐
        public void EndHold()
        {
            if (!isHolding) return;

            isHolding = false;
            clickRequested = true;
        }

        // 真正开始播放：记下句子，启动协程
        private bool PlayTalkInternal(string[] lines, bool holdAtEnd)
        {
            // 已经在播了，就不叠着再播一段
            if (isTalking) return false;

            if (lines == null || lines.Length == 0) return false;

            if (talkGroup == null || wordsText == null)
            {
                Debug.LogWarning("TalkController 没拖 CanvasGroup 或 words 文字，对话框播不了", this);
                return false;
            }

            talkLines = lines;
            lineIndex = 0;
            isTalking = true;
            this.holdAtEnd = holdAtEnd;
            isHolding = false;

            StartCoroutine(TalkRoutine());
            return true;
        }

        // 整个播放流程：渐显 -> 一句一句播 -> 渐隐
        private IEnumerator TalkRoutine()
        {
            // 先把游戏暂停、锁住玩家
            PauseGame();

            // 把对话框临时提到 Canvas 最上层，这样打开大书时它不会被书挡住
            originalSiblingIndex = transform.GetSiblingIndex();
            transform.SetAsLastSibling();

            // 对白期间先关掉 UI 点击：
            // 否则点“任意处”下一句时，会顺带点到大书的关闭遮罩，把书关掉
            savedEventSystem = EventSystem.current;
            if (savedEventSystem != null)
            {
                eventSystemWasEnabled = savedEventSystem.enabled;
                savedEventSystem.enabled = false;
            }

            // 清空文字、藏起小图片，把对话框变成全透明
            isFading = true;
            talkGroup.alpha = 0f;
            talkGroup.blocksRaycasts = true;
            if (characterText != null) characterText.text = "";
            wordsText.text = "";
            if (nextImage != null) nextImage.SetActive(false);

            // 渐显
            float t = 0f;
            while (t < fadeDuration)
            {
                t += Time.unscaledDeltaTime;
                talkGroup.alpha = Mathf.Clamp01(t / fadeDuration);
                yield return null;
            }
            talkGroup.alpha = 1f;
            isFading = false;

            // 一句一句地播
            while (lineIndex < talkLines.Length)
            {
                // 把 “你：测试1.” 拆成 说话人 “你” 和 话语 “测试1.”
                SplitLine(talkLines[lineIndex], out string speaker, out string words);

                // 广播"这一句开始了"，订阅者可以在这里做事（比如解锁词条）
                LineStarted?.Invoke(lineIndex);

                if (characterText != null) characterText.text = speaker;
                wordsText.text = "";
                if (nextImage != null) nextImage.SetActive(false);

                // ---- 打字机 ----
                isTyping = true;
                skipRequested = false;
                clickRequested = false;

                int shown = 0;
                float charTimer = 0f;
                float charInterval = 1f / wordsPerSecond;

                while (shown < words.Length)
                {
                    // 玩家点了鼠标：直接显示全部
                    if (skipRequested)
                    {
                        shown = words.Length;
                        break;
                    }

                    // 这里也用 unscaledDeltaTime，游戏暂停了照样能打字
                    charTimer += Time.unscaledDeltaTime;

                    // 到时间就多显示一个字
                    if (charTimer >= charInterval)
                    {
                        charTimer -= charInterval;
                        shown++;
                        wordsText.text = words.Substring(0, shown);
                    }

                    yield return null;
                }

                // 不管怎么结束的，最后都把整句话放上去
                wordsText.text = words;
                isTyping = false;
                skipRequested = false;

                // ---- 一句话说完：小图片出现，等玩家点击 ----
                bool isLastLine = lineIndex == talkLines.Length - 1;

                if (holdAtEnd && isLastLine)
                {
                    // 最后一句：不显示小箭头，停住等外部点 是 / 否
                    if (nextImage != null) nextImage.SetActive(false);

                    // 挂起时要能点按钮，先把 UI 点击打开（对白期间本来是关着的）
                    if (savedEventSystem != null)
                    {
                        savedEventSystem.enabled = eventSystemWasEnabled;
                    }

                    isHolding = true;

                    // 挂起期间鼠标点击不推进；EndHold() 会把 isHolding 关掉
                    while (isHolding)
                    {
                        yield return null;
                    }
                }
                else
                {
                    if (nextImage != null)
                    {
                        nextImage.SetActive(true);
                        if (imageRect != null) imageRect.anchoredPosition = imageStartPos;
                    }

                    while (!clickRequested)
                    {
                        yield return null;
                    }
                }

                // 点过了（或挂起结束），收起小图片，准备下一句
                if (nextImage != null) nextImage.SetActive(false);
                lineIndex++;
            }

            // ---- 没有下一句了：渐隐 ----
            isFading = true;

            t = 0f;
            while (t < fadeDuration)
            {
                t += Time.unscaledDeltaTime;
                talkGroup.alpha = 1f - Mathf.Clamp01(t / fadeDuration);
                yield return null;
            }

            talkGroup.alpha = 0f;
            talkGroup.blocksRaycasts = false;
            if (characterText != null) characterText.text = "";
            wordsText.text = "";

            // 恢复游戏、把输入还给玩家
            ResumeGame();

            // UI 点击和层级也恢复原样：大书开着的话，之后还能正常翻页 / 关闭
            if (savedEventSystem != null)
            {
                savedEventSystem.enabled = eventSystemWasEnabled;
                savedEventSystem = null;
            }
            transform.SetSiblingIndex(originalSiblingIndex);

            isFading = false;
            isTalking = false;
            isHolding = false;
            holdAtEnd = false;

            // 最后再广播"这段对白播完了"，订阅者（教程）可以做下一件事
            TalkFinished?.Invoke();
        }

        // 小图片上下晃动：用 sin 函数在原来位置附近来回摆
        private void BobNextImage()
        {
            if (nextImage == null || imageRect == null) return;
            if (!nextImage.activeSelf) return;

            float offsetY = Mathf.Sin(Time.unscaledTime * imageMoveSpeed) * imageMoveRange;
            imageRect.anchoredPosition = imageStartPos + new Vector2(0f, offsetY);
        }

        // 把 “说话人：话语” 拆成两半；没有冒号就整句当话语，说话人留空
        private void SplitLine(string line, out string speaker, out string words)
        {
            line = line.Trim();

            int colon = line.IndexOf('：');
            if (colon < 0) colon = line.IndexOf(':');

            if (colon < 0)
            {
                speaker = "";
                words = line;
                return;
            }

            speaker = line.Substring(0, colon).Trim();
            words = line.Substring(colon + 1).Trim();
        }

        // 播放前暂停游戏：时间停止、玩家不能动、J 键攻击也失效
        private void PauseGame()
        {
            if (!pauseGameWhileTalking) return;

            // 记住原来的时间流速，播完原样还原
            lastTimeScale = Time.timeScale;
            Time.timeScale = 0f;

            // 找到场景里的玩家，关掉它的输入（不能走、不能跳）
            lockedPlayer = FindAnyObjectByType<PlayerController>();
            inputWasEnabled = false;
            if (lockedPlayer != null && lockedPlayer.inputControl != null)
            {
                // 先记下原来有没有开着。大书界面里输入本来就是关的，
                // 如果这里直接 Disable 再 Enable，会把大书的“锁人”效果弄没
                inputWasEnabled = lockedPlayer.inputControl.Gameplay.enabled;
                if (inputWasEnabled)
                {
                    lockedPlayer.inputControl.Disable();
                }
            }

            // 先记下原来的“正在打字”标记（大书里可能正在输入词条答案）
            typingWasOnBeforeTalk = DramaInputManager.isTyping;

            // 这个标记会让攻击脚本不听 J 键（AttactController 里会读它）
            DramaInputManager.isTyping = true;
        }

        // 播放后恢复游戏：把输入还给玩家，时间流速还原
        private void ResumeGame()
        {
            if (!pauseGameWhileTalking) return;

            // 大书如果在播对白期间被打开了（比如开书那一刻就触发了本页对白），
            // 书自己的"暂停时间 + 锁玩家输入"不能被我们覆盖掉。
            // 所以这里如果发现书开着，就保持暂停、保持输入关闭，等书关闭时由 BookController 恢复。
            bool bookIsOpen = BookController.instance != null && BookController.instance.IsOpen;

            // 只有本来开着的才重新打开。
            // 大书还开着的时候 inputWasEnabled 是 false，玩家就会继续被锁住
            if (!bookIsOpen && lockedPlayer != null && lockedPlayer.inputControl != null && inputWasEnabled)
            {
                lockedPlayer.inputControl.Enable();
            }
            lockedPlayer = null;

            // 还原成播放前的值，而不是一律设成 false
            DramaInputManager.isTyping = typingWasOnBeforeTalk;

            // 书还开着就强制保持暂停
            Time.timeScale = bookIsOpen ? 0f : lastTimeScale;
        }

        // 把对话框立刻藏起来（不是渐隐，是一步到位）
        private void HideTalkNow()
        {
            if (talkGroup != null)
            {
                talkGroup.alpha = 0f;
                // 看不见的时候不能挡鼠标，否则菜单按钮会点不到
                talkGroup.blocksRaycasts = false;
            }

            if (characterText != null) characterText.text = "";
            if (wordsText != null) wordsText.text = "";
            if (nextImage != null) nextImage.SetActive(false);
        }
    }
}
