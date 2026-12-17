using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace MyGame.UI
{
    /// <summary>
    /// 结局总控：挂在 ForeverScene 的 Canvas 上（常驻场景）。
    /// 目前负责：
    ///   1. 记录 Boss 是否被杀死（BossController.Die 会通知这里）
    ///   2. Boss 死后，任何 Teleport 交互都被拦下，改播坏结局 1
    /// 之后的洞穴壁画、好结局、结算书都会接在这个类里。
    /// </summary>
    public class EndingManager : MonoBehaviour
    {
        // 全局唯一，TeleportScript / BossController 靠它找到这里
        public static EndingManager instance;

        [Header("黑屏遮罩（TalkCover）")]
        [Tooltip("直接拖 ForeverScene 里的 TalkCover")]
        [SerializeField] private Image talkCover;

        [Tooltip("遮罩渐显时长（秒，不受暂停影响）")]
        [SerializeField] private float coverFadeDuration = 1f;

        [Header("音效（记得走 SO）")]
        [Tooltip("播放音效用的 SO（和 AudioManager 上是同一个）")]
        [SerializeField] private PlayAudioEventSO fxAudioEventSO;
        [SerializeField] private AudioClip earthquakeClip;

        [Header("玩家的输入控制")]
        [Tooltip("不拖的话会在需要时自动找场景里的 PlayerController")]
        [SerializeField] private PlayerController playerController;

        [Header("是 / 否 按钮（Canvas 下的 AskYes / AskNo）")]
        [SerializeField] private Button askYesButton;
        [SerializeField] private Button askNoButton;

        [Header("坏结局 1 对白（BossScene 杀 Boss 后去传送）")]
        [SerializeField] [TextArea] private string[] bossKilledLines =
        {
            "：我不知道这是怎么回事。",
            "：只知道在那个硕大的怪物倒地后没多久，一切的一切都开始轰鸣。",
            "：大树脱力般倒下，土地开始左右震颤。",
            "：那座远方的城市蓦地停止了运转，魔力核心陡地熄灭。",
            "：只觉得脑袋一沉，我就失去了意识。"
        };

        // Boss 是不是在这局里被真正打死过（只有 BossScene 的战斗死亡才算）
        private bool bossKilled;

        // 结局流程是否已经开始。开始后所有传送都不再执行。
        private bool isEnding;

        // 是 / 否 按钮当前的回调
        private Action<bool> pendingChoice;

        public bool IsEnding => isEnding;

        private void Awake()
        {
            instance = this;
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
        }

        // BossController.Die() 里调用
        public void NotifyBossKilled()
        {
            bossKilled = true;
        }

        // 读档时按存档里的“这局打没打死 Boss”重新设置
        public void SetBossKilled(bool value)
        {
            bossKilled = value;
        }

        // TeleportScript 交互时调用。
        // 返回 true = 这次传送被结局拦下了，调用方要直接 return。
        public bool BlockTeleportIfBadEnding()
        {
            // 结局没开始、Boss 也还活着，就正常传送
            if (!bossKilled && !isEnding)
            {
                return false;
            }

            // 第一次被拦时启动流程，之后都只是拦住不要传送
            if (!isEnding)
            {
                StartCoroutine(BadEndingOneCo());
            }

            return true;
        }

        // 坏结局 1：地震音效 -> 渐显黑屏 -> 对白 -> 等 3 秒 -> 结算书
        private IEnumerator BadEndingOneCo()
        {
            isEnding = true;
            yield return CollapseCo(bossKilledLines);
        }

        // 坏结局 2 等流程也会走这里：地震音效 -> 黑屏 -> 对白 -> 3 秒 -> 结算书
        public void StartCollapse(string[] lines)
        {
            if (isEnding)
            {
                return;
            }

            isEnding = true;
            StartCoroutine(CollapseCo(lines));
        }

        private IEnumerator CollapseCo(string[] lines)
        {
            // 进结局的瞬间就关掉原来的 BGM
            if (AudioManager.instance != null)
            {
                AudioManager.instance.StopBGM();
            }

            // 地震音效（SO 路线）
            PlayFx(earthquakeClip);

            // 停住玩家：黑色遮罩下不能再控制角色
            SetPlayerInput(false);
            Time.timeScale = 0f;

            // 渐显打开 TalkCover
            yield return FadeCover(1f);

            // 播对白，并等它整段播完（渐隐结束）
            if (lines != null && lines.Length > 0 && TalkController.PlayTalk(lines))
            {
                while (TalkController.instance != null && TalkController.instance.IsTalking)
                {
                    yield return null;
                }
            }

            // 对白播完后 TalkController 会把时间流速还原，这里重新停住
            Time.timeScale = 0f;
            SetPlayerInput(false);

            // 等 3 秒再进结局结算
            yield return new WaitForSecondsRealtime(3f);

            // 开始显示大书前，把地震音效停掉
            if (AudioManager.instance != null)
            {
                AudioManager.instance.StopFX();
            }

            // 进入坏结局结算书
            if (EndingBookUI.instance != null)
            {
                EndingBookUI.instance.BeginBadEnding();
            }
            else
            {
                Debug.LogWarning("[EndingManager] 场景里没有 EndingBookUI，结算书打不开", this);
            }
        }

        // 显示 是 / 否，等玩家选完回调一次。选完两个按钮都会隐藏。
        public void ShowYesNo(Action<bool> onChoice)
        {
            if (askYesButton == null || askNoButton == null)
            {
                Debug.LogWarning("EndingManager 没拖 AskYes / AskNo 按钮，是/否显示不出来", this);
                return;
            }

            pendingChoice = onChoice;

            if (askYesButton != null)
            {
                askYesButton.onClick.RemoveAllListeners();
                askYesButton.onClick.AddListener(() => Choose(true));

                // 提到 Canvas 最上层，别被对话框 / 遮罩盖住
                askYesButton.transform.SetAsLastSibling();
                askYesButton.gameObject.SetActive(true);
            }

            if (askNoButton != null)
            {
                askNoButton.onClick.RemoveAllListeners();
                askNoButton.onClick.AddListener(() => Choose(false));

                askNoButton.transform.SetAsLastSibling();
                askNoButton.gameObject.SetActive(true);
            }
        }

        private void Choose(bool isYes)
        {
            HideYesNo();

            // 按钮点完，停住的对话框继续渐隐（按钮和对话框一起消失）
            if (TalkController.instance != null)
            {
                TalkController.instance.EndHold();
            }

            Action<bool> callback = pendingChoice;
            pendingChoice = null;
            callback?.Invoke(isYes);
        }

        public void HideYesNo()
        {
            if (askYesButton != null)
            {
                askYesButton.gameObject.SetActive(false);
            }

            if (askNoButton != null)
            {
                askNoButton.gameObject.SetActive(false);
            }
        }

        // 渐显 / 渐隐 TalkCover。直接改 Image 的透明度，不需要 CanvasGroup。
        private IEnumerator FadeCover(float targetAlpha)
        {
            if (talkCover == null)
            {
                yield break;
            }

            talkCover.gameObject.SetActive(true);

            Color color = talkCover.color;
            float startAlpha = color.a;
            float time = 0f;

            while (time < coverFadeDuration)
            {
                time += Time.unscaledDeltaTime;
                color.a = Mathf.Lerp(startAlpha, targetAlpha, time / coverFadeDuration);
                talkCover.color = color;
                yield return null;
            }

            color.a = targetAlpha;
            talkCover.color = color;
        }

        // 好结局：渐显黑屏 -> 播 Falling Leaves -> 等 6 秒 -> 长文案
        public void StartGoodEnding(string[] narrationLines, PlayAudioEventSO bgmEvent, AudioClip bgmClip)
        {
            if (isEnding)
            {
                return;
            }

            isEnding = true;
            IsGoodEnd = true;
            StartCoroutine(GoodEndingCo(narrationLines, bgmEvent, bgmClip));
        }

        // 现在走的是不是好结局（阶段 4 显示 True Ending 标题用）
        public bool IsGoodEnd { get; private set; }

        private IEnumerator GoodEndingCo(string[] narrationLines, PlayAudioEventSO bgmEvent, AudioClip bgmClip)
        {
            SetPlayerInput(false);
            Time.timeScale = 0f;

            // 渐显黑屏
            yield return FadeCover(1f);

            // 好结局 BGM（走 SO）
            if (bgmEvent != null && bgmClip != null)
            {
                bgmEvent.RaiseEvent(bgmClip);
            }

            // 黑屏后先停 6 秒
            yield return new WaitForSecondsRealtime(6f);

            // 长文案用对话框在黑屏上播
            if (narrationLines != null && narrationLines.Length > 0 && TalkController.PlayTalk(narrationLines))
            {
                while (TalkController.instance != null && TalkController.instance.IsTalking)
                {
                    yield return null;
                }
            }

            Time.timeScale = 0f;
            SetPlayerInput(false);

            // 显示 True Ending 标题和三个按钮
            if (EndingBookUI.instance != null)
            {
                EndingBookUI.instance.ShowGoodEnding();
            }
            else
            {
                Debug.LogWarning("[EndingManager] 场景里没有 EndingBookUI，好结局标题显示不出来", this);
            }
        }

        // 结局结算换成 TalkCover2 当黑底时，把原来这块黑屏关掉
        public void HideTalkCover()
        {
            if (talkCover != null) talkCover.gameObject.SetActive(false);
        }

        // 回菜单 / 重启时用：把"正在结局"的状态清掉，但故意不碰 bossKilled。
        // 因为回菜单后点"继续"要靠存档里的 bossKilled 决定传送能不能正常走；
        // 如果这里清成 false，读档后又被存档覆盖，反而会乱
        public void ResetForLeaving()
        {
            isEnding = false;
            IsGoodEnd = false;
            pendingChoice = null;

            // 时间流速、遮罩、是/否按钮、玩家输入都恢复
            Time.timeScale = 1f;
            HideYesNo();
            HideTalkCover();
            SetPlayerInput(true);
        }

        // 回退存档点时用：先按"离开结局"复位，再把 Boss 击杀标记清掉
        // （读档之后 SceneLoader 会用存档里的值重新设置它）
        public void ResetForCheckpoint()
        {
            ResetForLeaving();

            bossKilled = false;
        }

        // 开 / 关玩家输入。鼠标不受影响，只关角色操作。
        public void SetPlayerInput(bool isOn)
        {
            PlayerController player = GetPlayer();
            if (player == null || player.inputControl == null)
            {
                return;
            }

            if (isOn)
            {
                player.inputControl.Enable();
            }
            else
            {
                player.inputControl.Disable();
            }
        }

        private PlayerController GetPlayer()
        {
            if (playerController == null)
            {
                playerController = FindAnyObjectByType<PlayerController>();
            }

            return playerController;
        }

        private void PlayFx(AudioClip clip)
        {
            if (fxAudioEventSO != null && clip != null)
            {
                fxAudioEventSO.RaiseEvent(clip);
            }
        }
    }
}
