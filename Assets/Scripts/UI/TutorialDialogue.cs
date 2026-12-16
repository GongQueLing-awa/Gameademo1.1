using System.Collections.Generic;
using UnityEngine;

namespace MyGame.UI
{
    /// <summary>
    /// 教程对白管理器。挂在 TalkFlame 旁边或单独空物体上都行。
    /// 负责把所有教程对白按触发时机（进游戏 / 洞穴景出来 / 捡书 / 翻页 / 填空判定 / 点法阵）
    /// 一一挂好，单次运行中每个时机只播一次，播完 TalkController 负责显示。
    /// 另外负责两件"教程专属"的事：
    /// 1. 开场用自己新建的黑遮罩盖住场景，说完三句话再撤掉；
    /// 2. 当页对白没走完时，拦住翻页按钮并提示"先把这一页看完再说吧"。
    /// </summary>
    public class TutorialDialogue : MonoBehaviour
    {
        [Header("对白专用黑遮罩")]
        [Tooltip("自己新建的全屏黑色 Image（放在 TalkFlame 同一个 Canvas 下），拖到这里。" +
                 "开场三句话时盖住场景，说完自动撤掉")]
        [SerializeField] private GameObject dialogueMask;

        // 所有教程对白的"触发 key"，用它来判断某一段播没播过
        // static HashSet：整个游戏只有一份，保证单次运行不会重复播
        private static readonly HashSet<string> playedKeys = new HashSet<string>();

        // 结局结算开始后置为 true，教程不再播任何对白
        public static bool IsSuppressed;

        // 玩家主动“从头开始”时调用：清掉本局教程记录，教程会重新播。
        // 回档 / 读档不走这里，教程保持已完成状态。
        public static void ResetForNewJourney()
        {
            playedKeys.Clear();
            IsSuppressed = false;

            TutorialDialogue tutorial = FindAnyObjectByType<TutorialDialogue>(FindObjectsInactive.Include);
            if (tutorial != null)
            {
                tutorial.finishedKeys.Clear();
                tutorial.currentKey = null;
            }
        }

        // 存档：把本局"播过 / 播完"的教程对白记进存档
        public void SaveProgress(Data data)
        {
            foreach (string key in playedKeys)
            {
                data.boolSaveData["tutorialPlayed_" + key] = true;
            }

            foreach (string key in finishedKeys)
            {
                data.boolSaveData["tutorialFinished_" + key] = true;
            }
        }

        // 读档：恢复教程进度。开场那段如果之前已经讲过，就不会再盖黑遮罩、不会再播一遍
        public void LoadProgress(Data data)
        {
            playedKeys.Clear();
            finishedKeys.Clear();
            currentKey = null;

            foreach (var pair in data.boolSaveData)
            {
                if (!pair.Value) continue;

                if (pair.Key.StartsWith("tutorialPlayed_"))
                {
                    playedKeys.Add(pair.Key.Substring("tutorialPlayed_".Length));
                }
                else if (pair.Key.StartsWith("tutorialFinished_"))
                {
                    finishedKeys.Add(pair.Key.Substring("tutorialFinished_".Length));
                }
            }

            // 开场已经播过了，黑遮罩就别再盖上
            if (dialogueMask != null && playedKeys.Contains("Intro"))
            {
                dialogueMask.SetActive(false);
            }
        }

        // 真正"完整播完"的 key。翻页限制看的是这个（开始了但没看完不算）
        private readonly HashSet<string> finishedKeys = new HashSet<string>();

        // 各事件的订阅者（保存引用是为了 OnDisable 里能正确取消订阅，防止内存泄漏）
        private SceneLoader sceneLoader;
        private DramaInputManager inputManager;
        private DramaPageController pageController;
        private BookController bookController;

        // 监听 BookIconTouch.bookPicked 变化用的上一帧值
        private bool lastBookPickedState;

        // 当前正在播的对白 key。播完时靠它知道是哪一段结束了
        private string currentKey;

        private void Awake()
        {
            // 清空上次 Play 时残留的记录，每次从 Play 按钮开始都是全新的教程
            playedKeys.Clear();
            finishedKeys.Clear();

            // 遮罩一开始藏起来，不然会把菜单也盖黑
            if (dialogueMask != null) dialogueMask.SetActive(false);
        }

        private void OnEnable()
        {
            // 逐个找组件并订阅事件。找不到就跳过，不会报错
            sceneLoader = FindAnyObjectByType<SceneLoader>(FindObjectsInactive.Include);
            if (sceneLoader != null)
            {
                sceneLoader.OnGameplaySceneReady += HandleSceneReady;
                sceneLoader.OnSceneVisible += HandleSceneVisible;
            }

            inputManager = FindAnyObjectByType<DramaInputManager>(FindObjectsInactive.Include);
            if (inputManager != null)
            {
                inputManager.OnJudgeSuccess += HandleJudgeSuccess;
                inputManager.OnJudgeFail += HandleJudgeFail;
            }

            pageController = FindAnyObjectByType<DramaPageController>(FindObjectsInactive.Include);
            if (pageController != null)
            {
                pageController.pageChanged += HandlePageChanged;
                pageController.pageTurnBlocked += HandlePageTurnBlocked;
                // 把"能不能翻页"的判断交给本脚本
                pageController.canGoToPage = CanGoToPage;
            }

            // 用 FindAnyObjectByType 而不是 BookController.instance：
            // 书管理器如果在未激活的物体上，它的 Awake 可能还没跑，instance 会是空的
            bookController = FindAnyObjectByType<BookController>(FindObjectsInactive.Include);
            if (bookController != null)
            {
                bookController.OnStateChanged += HandleBookStateChanged;
            }

            // 一段对白播完的通知
            TalkController.TalkFinished += HandleTalkFinished;
        }

        private void Start()
        {
            // 初始化 bookPicked 的上一帧值，防止第一帧误触发"捡书"对白
            lastBookPickedState = BookIconTouch.bookPicked;
        }

        private void Update()
        {
            // 监听 bookPicked 从 false 变 true（捡书事件）
            // 不用事件，就是轮询这个 static bool，简单直接
            if (!lastBookPickedState && BookIconTouch.bookPicked)
            {
                PlayKey("AfterPickBook", PickBookLines);
            }
            lastBookPickedState = BookIconTouch.bookPicked;
        }

        private void OnDisable()
        {
            // 取消所有订阅，防止内存泄漏
            if (sceneLoader != null)
            {
                sceneLoader.OnGameplaySceneReady -= HandleSceneReady;
                sceneLoader.OnSceneVisible -= HandleSceneVisible;
            }
            if (inputManager != null)
            {
                inputManager.OnJudgeSuccess -= HandleJudgeSuccess;
                inputManager.OnJudgeFail -= HandleJudgeFail;
            }
            if (pageController != null)
            {
                pageController.pageChanged -= HandlePageChanged;
                pageController.pageTurnBlocked -= HandlePageTurnBlocked;
                pageController.canGoToPage = null;
            }
            if (bookController != null)
            {
                bookController.OnStateChanged -= HandleBookStateChanged;
            }

            TalkController.TalkFinished -= HandleTalkFinished;
        }

        // ======== 事件回调 ========

        // 触发时机 0：游戏场景刚加载完（原来的黑屏还在淡出）
        // 这里先把自带的黑遮罩打开，接替原来的淡出黑屏
        private void HandleSceneReady()
        {
            if (!playedKeys.Contains("Intro") && dialogueMask != null)
            {
                dialogueMask.SetActive(true);
            }
        }

        // 触发时机 1：原来的黑屏完全褪去
        private void HandleSceneVisible()
        {
            PlayKey("Intro", IntroLines);
        }

        // 触发时机 2：捡书（Update 里检测 bookPicked 变化，不用事件回调）

        // 触发时机 3：翻到第几页
        private void HandlePageChanged(int pageIndex)
        {
            switch (pageIndex)
            {
                case 0: // 第 1 页
                    PlayKey("BookP1", BookP1Lines);
                    break;
                case 1: // 第 2 页
                    PlayKey("BookP2", BookP2Lines);
                    break;
                case 2: // 第 3 页
                    PlayKey("BookP3", BookP3Lines);
                    break;
                case 3: // 第 4 页
                    PlayKey("BookP4", BookP4Lines);
                    break;
                case 4: // 第 5 页
                    PlayKey("BookP5", BookP5Lines);
                    break;
            }
        }

        // 触发时机 4：填空判定成功
        private void HandleJudgeSuccess(DramaInputButton button)
        {
            int pageIndex = GetButtonPage(button);
            if (pageIndex < 0) return;

            string pinyin = GetButtonPinyin(button);

            if (pageIndex == 1) // 第 2 页
            {
                if (pinyin == "shen")
                {
                    // 第一根横线填对"神"
                    PlayKey("BookP2Success", BookP2SuccessLines);
                }
                else if (pinyin == "xiaoshi")
                {
                    // 第二根横线：填什么都算过
                    PlayKey("BookP2Second", BookP2SecondLines);
                }
            }
            else if (pageIndex == 3) // 第 4 页
            {
                // 填对"书"
                PlayKey("BookP4Success", BookP4SuccessLines);
            }
        }

        // 触发时机 5：填空判定失败
        // wordLocked=true 表示答案对但词条没解锁；false 表示真填错了
        private void HandleJudgeFail(DramaInputButton button, bool wordLocked)
        {
            int pageIndex = GetButtonPage(button);
            if (pageIndex < 0) return;

            string pinyin = GetButtonPinyin(button);

            if (pageIndex == 1) // 第 2 页
            {
                if (pinyin == "shen")
                {
                    // 第一根横线填错：提示重试（不算这段对话完成）
                    PlayKey("BookP2Fail", BookP2FailLines);
                }
                else if (pinyin == "xiaoshi")
                {
                    // 第二根横线：不管填什么（错、对但词条没解锁）都播这一段
                    PlayKey("BookP2Second", BookP2SecondLines);
                }
            }
            else if (pageIndex == 3) // 第 4 页
            {
                // 第 4 页有三个空：前两空是"书"，第三空是"方式"。
                // 只对第 1、2 空做"填错"判断，第三空填错不播提示
                if (pinyin == "shu")
                {
                    // 填错"书"：提示重试（不算完成）
                    PlayKey("BookP4Fail", BookP4FailLines);
                }
            }
        }

        // 触发时机 6：书本页签切换
        private void HandleBookStateChanged(BookController.BookState state)
        {
            if (state == BookController.BookState.Magic)
            {
                PlayKey("OpenMagicTab", OpenMagicTabLines);
            }
        }

        // 翻页被拦住时（当页对白没看完）
        private void HandlePageTurnBlocked(int pageIndex)
        {
            // 这句只是提示，不走 PlayKey，不记录"已播"，也不算完成任何教程对白
            TalkController.PlayTalk("你：（先把这一页看完再说吧。）");
        }

        // 一段对白完整播完了
        private void HandleTalkFinished()
        {
            string key = currentKey;
            currentKey = null;

            if (string.IsNullOrEmpty(key)) return;

            // 记录为"真正看完"（翻页限制看这个）
            finishedKeys.Add(key);

            // 开场三句话说完：撤掉黑遮罩，紧接着播洞穴那组
            if (key == "Intro")
            {
                if (dialogueMask != null) dialogueMask.SetActive(false);
                PlayKey("CaveFadeIn", CaveFadeInLines);
            }
        }

        // ======== 翻页限制 ========

        // 给 DramaPageController 用：返回 false 就不翻页
        private bool CanGoToPage(int targetPage)
        {
            // 只看"当前这一页"的对话有没有全部看完
            return IsPageFinished(pageController.CurrentPage);
        }

        // 当页必须完成的对白 key 列表。只有判断正确的才算（填错的那句不在这里）
        private bool IsPageFinished(int pageIndex)
        {
            switch (pageIndex)
            {
                case 0: // 第 1 页：开页对白
                    return finishedKeys.Contains("BookP1");

                case 1: // 第 2 页：开页对白 + 填对"神" + 第二根横线随便填一次
                    return finishedKeys.Contains("BookP2")
                        && finishedKeys.Contains("BookP2Success")
                        && finishedKeys.Contains("BookP2Second");

                case 2: // 第 3 页：开页对白
                    return finishedKeys.Contains("BookP3");

                case 3: // 第 4 页：开页对白 + 填对"书"
                    return finishedKeys.Contains("BookP4")
                        && finishedKeys.Contains("BookP4Success");

                case 4: // 第 5 页：开页对白
                    return finishedKeys.Contains("BookP5");

                default:
                    // 第 6 ~ 8 页没有教程对白，随便翻
                    return true;
            }
        }

        // ======== 工具方法 ========

        // 播放某段对白，key 用来保证只播一次
        private void PlayKey(string key, string[] lines)
        {
            if (IsSuppressed) return;              // 结局结算开始后，教程不再播任何对白
            if (playedKeys.Contains(key)) return; // 已经播过了，这次跳过
            if (lines == null || lines.Length == 0) return;

            playedKeys.Add(key);                   // 记录为"已播"
            currentKey = key;                      // 记下正在播的是哪一段
            TalkController.PlayTalk(lines);        // 让 TalkController 去播
        }

        // 从 DramaInputButton 拿到它所在的页码（0 基）。找不到就返回 -1
        private int GetButtonPage(DramaInputButton button)
        {
            if (button == null || button.transform.parent == null) return -1;

            // button 的父物体名叫 "Text N"，N 就是页码 + 1
            string parentName = button.transform.parent.name;
            // parentName 形如 "Text 2"，Substring(5) = "2"
            if (parentName.StartsWith("Text "))
            {
                if (int.TryParse(parentName.Substring(5), out int n))
                {
                    return n - 1; // 转成 0 基
                }
            }
            return -1;
        }

        // 从按钮名字里取拼音词缀，规则和 DramaInputManager 里一致：
        // "ShenButton" -> "shen"
        private string GetButtonPinyin(DramaInputButton button)
        {
            if (button == null) return "";

            string s = button.name.ToLower();
            s = s.Replace("button", "");

            // 去掉 "(1)" 这种编号括号
            int bracket = s.IndexOf('(');
            if (bracket >= 0)
            {
                s = s.Substring(0, bracket);
            }

            return s.Trim();
        }

        // ======== 所有教程对白分组 ========
        // 格式："说话人：话语"。没有说话人也照样写，冒号前留空就行。
        // 例：""你：内容"" 或 ""：内容""（说话人空）

        private static readonly string[] IntroLines =
        {
            "：我这是……在哪？",
            "：头好晕……我刚才好像是……在洞穴里踩空了。",
            "：我……怎么什么都记不起来了。"
        };

        private static readonly string[] CaveFadeInLines =
        {
            "你：嘶——那里有什么东西？",
            "：（按住 a / d 键以左右移动，空格键进行跳跃。）"
        };

        private static readonly string[] PickBookLines =
        {
            "你：这好像是一本……魔法书。",
            "你：好眼熟……难道这是我的吗。",
            "你：翻翻看，说不定这本书里有关于我和这个世界的信息呢。",
            "：（点击右上角图标可查看书籍内容。）"
        };

        private static readonly string[] BookP1Lines =
        {
            "你：（这似乎还是一本魔法史书。）",
            "你：（那些发光的词语似乎流动着一种特别的力量。）",
            "你：啊，后面似乎还有内容。"
        };

        private static readonly string[] BookP2Lines =
        {
            "你：这里有好多空缺的地方，看起来需要填补。",
            "你：按照图画来说…上一张图里的长发和这张里的对应了，那么第一个空应该填\"神\"才对。",
            "：（点击横线可填写词语，回车键视为输入完成。）"
        };

        private static readonly string[] BookP2SuccessLines =
        {
            "你：啊，词开始发光了。这是填对了的意思吧？",
            "你：那下一个词是什么呢……",
            "你：是\"消失\"\"陨落\"一类的词吗？",
            "：（继续填写下一根横线吧。）"
        };

        private static readonly string[] BookP2FailLines =
        {
            "你：好像不对，再试一次吧。"
        };

        private static readonly string[] BookP2SecondLines =
        {
            "你：似乎没反应……是这个词错了，还是没到写这个词的时候？",
            "：（只有当词条内的词语被填在正确的空里时才可以通过判定。）",
            "：（在获得相关词条前，就算您所填写的内容和答案完全一致，也无法通过判定。）",
            "：（可以将鼠标放在横线处以查看可用词条。横线部分在判定通过前可以随意填写词语，将此功能作为笔记使用可以增加您的填写效率。）",
            "你：不知道写什么了……看看下一页吧。"
        };

        private static readonly string[] BookP3Lines =
        {
            "你：看起来像人类感激神的力量，想和神沟通。",
            "：（不知道写什么了……看看下一页吧。）"
        };

        private static readonly string[] BookP4Lines =
        {
            "你：嗯？这是……我手里的这本东西？",
            "你：填写一下吧。"
        };

        private static readonly string[] BookP4SuccessLines =
        {
            "你：……看样子，这本书对于人类来说很重要啊。",
            "：（暂时没有可填写的内容了，去下一页吧。）"
        };

        private static readonly string[] BookP4FailLines =
        {
            "你：好像不对，再试一次吧。"
        };

        private static readonly string[] BookP5Lines =
        {
            "你：看来我就是那个冒险者了。",
            "你：虽说失了忆很麻烦，但毕竟是一份责任嘛。",
            "你：看样子接下来最主要的任务就是收集词汇了。",
            "：（你可以选择继续探索书籍，或者点击退出。）"
        };

        private static readonly string[] OpenMagicTabLines =
        {
            "你：……",
            "你：这些法阵看起来像某种连线的图样。",
            "：目前还不知道用在哪里。"
        };
    }
}
