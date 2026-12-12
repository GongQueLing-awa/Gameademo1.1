using System.Collections;
using MyGame.UI;
using UnityEngine;

/// <summary>
/// 洞穴壁画交互：挂在 OverCave 的 CavePaintingTrigger 上（记得把物体勾成激活）。
/// 按 E 后播 4 句观察对白，然后显示 AskYes / AskNo：
///   否：结束，可以再次触发。
///   是：判断书里 15 个词条是否全部显示。
///       全部显示 -> 好结局线（阶段 3 再接）。
///       没全部显示 -> 坏结局 2：点亮失败动画 -> 怪物出场 -> 对白 -> 死亡 -> 地震黑屏。
/// </summary>
public class CavePaintingInteractable : MonoBehaviour, IInteractable
{
    [Header("壁画")]
    [Tooltip("挂 Cave.controller 的 Animator，不拖就从自己身上找")]
    [SerializeField] private Animator paintingAnimator;

    [Header("洞穴里的怪物（OverCave 的 Boss）")]
    [SerializeField] private GameObject monster;

    [Header("好结局的壁画填空（不拖就从自己身上找）")]
    [SerializeField] private PaintingInput paintingInput;

    [Header("音效（走 SO）")]
    [SerializeField] private PlayAudioEventSO fxAudioEventSO;
    [SerializeField] private AudioClip monsterEnterClip;

    [Header("时间")]
    [Tooltip("点亮失败动画播多久后再继续")]
    [SerializeField] private float lightAnimationWait = 2f;
    [Tooltip("怪物出场后停顿多久再说话")]
    [SerializeField] private float monsterEntryWait = 0.5f;
    [Tooltip("怪物死亡动画播多久后继续")]
    [SerializeField] private float deathAnimationWait = 1.5f;
    [Tooltip("点亮成功动画播多久后开始好结局对白")]
    [SerializeField] private float paintingSuccessWait = 2f;
    [Tooltip("怪物虚弱动画播多久后继续")]
    [SerializeField] private float weakAnimationWait = 1.5f;

    [Header("好结局 BGM（走 SO）")]
    [SerializeField] private PlayAudioEventSO bgmAudioEvent;
    [SerializeField] private AudioClip fallingLeavesClip;

    [Header("观察壁画的对白")]
    [SerializeField] [TextArea] private string[] paintingLines =
    {
        "：（你仔细观察墙壁，发现上面的有些植物碎屑非常新鲜，甚至有部分魔力残留。）",
        "：（应当是有人使用了延长保存时间的魔法。）",
        "：（它看上去像……一幅画。）",
        "：（要尝试用书的魔力点亮它吗？）"
    };

    [Header("点亮失败的对白")]
    [SerializeField] [TextArea] private string[] failLines =
    {
        "你：失败了，怎么会？！",
        "你：是魔力不够的原因吗？是我被认可的词汇还不够多吗？！"
    };

    [Header("怪物台词模板（{拼音|中文} 会被替换成词或黑块）")]
    [SerializeField] [TextArea] private string[] monsterTemplateLines =
    {
        "怪物：{guaiwu|怪物}……■……{shen|神}……",
        "怪物：{guaiwu|怪物}……■■……{renlei|人类}……",
        "怪物：{guaiwu|怪物}……{huifu|恢复}……"
    };

    [Header("怪物出场后的玩家台词")]
    [SerializeField] [TextArea] private string[] playerAfterMonsterLines =
    {
        "你：…你在说什么？"
    };

    [Header("怪物死亡后的玩家台词")]
    [SerializeField] [TextArea] private string[] playerAfterDeathLines =
    {
        "你：你怎么了？！"
    };

    [Header("坏结局 2 的黑屏对白")]
    [SerializeField] [TextArea] private string[] badEndingLines =
    {
        "：我不知道这是怎么回事。",
        "：只知道在那个硕大的怪物倒地后没多久，一切的一切都开始轰鸣。",
        "：我听到大树摇晃着倒下，土地开始左右震颤。",
        "：为了不被掩埋，我拼尽全力冲出了洞穴，却看到———",
        "：那座远方的城市蓦地停止了运转，魔力核心陡然熄灭。",
        "：只觉得脑袋一沉，我就失去了意识。"
    };

    [Header("好结局：点亮成功后的对白")]
    [SerializeField] [TextArea] private string[] goodStartLines =
    {
        "你：？！这是什么意思？",
        "你：难道说！！！"
    };

    [Header("好结局：填完两个空后的对白")]
    [SerializeField] [TextArea] private string[] goodAfterInputLines =
    {
        "你：……这有点太让人难以置信了。"
    };

    [Header("好结局：怪物台词（是 / 创造 已经填对，全部正常显示）")]
    [SerializeField] [TextArea] private string[] goodMonsterLines =
    {
        "怪物：怪物……是……神……",
        "怪物：怪物……创造……人类……",
        "怪物：怪物……恢复……"
    };

    [Header("好结局：怪物虚弱后玩家的对白")]
    [SerializeField] [TextArea] private string[] goodPlayerLines =
    {
        "你：您怎么了？！",
        "你：无论现在是什么情况，请先和我回去疗伤！"
    };

    [Header("好结局：黑屏后的长文案")]
    [SerializeField] [TextArea] private string[] goodNarrationLines =
    {
        "：108年3月7日。",
        "：在那之后，我带着这位怪物到了一处废弃的小屋里疗养。",
        "：令人意外的是，纵使语言不通，它也能理解一些基本的图画。",
        "：于是我试着用图画与Ta交流，再把我的理解写在书上。",
        "：慢慢地，我与Ta能够进行基本的沟通了。",
        "：Ta开始与我讲起Ta们的往事。",
        "",
        "：曾经，祂们是这里的第一批有智文明，以体内原生的魔力站在了生态的巅峰。",
        "：随着能力与魔力科学的发展，祂们中的野心家开始研发更加大胆的东西——无尽魔力源、自造生命体、遗传改造……",
        "：大家滥用着这源于魔力的一切，无节制地享受着用魔力统领世界的快感。",
        "：直到有一天，被滥用的魔力源开始迅速衰竭，怪物体内维持生命的魔力也遭到了影响。",
        "：祂们倾尽所有的手段都无法挽救魔力的衰亡。",
        "：最终，祂们只好离开这片土地，去其他地方寻找可能存在的新魔力源。",
        "",
        "：………",
        "：很显然，祂们失败了。",
        "：而他们返程后发现，曾经的土地上，建立起了新的城邦———",
        "：野心家的造物不小心跑了出来，通过自我演化和这片土地上残余的魔力，成为了全新的种族。",
        "：尽管科学家在自己的造物中植入了“造物主至高无上”的思想，但造物们已经完全忘记了造物主的模样。",
        "",
        "：而祂们完全无法与人类沟通。",
        "",
        "：教义上没有祂们的位置，教会政府也无法忍受另一批会使用魔力的生物来抢占他们的资源。",
        "：于是，怪物们被冠以了怪物的名号，被编造了生性嗜杀的谎言，被民众们百般唾骂。",
        "",
        "：而怪物们也不明白为什么人类攻击自己，为了种族的生命安全，祂们只好聚众反击。",
        "",
        "：而现在，这位身形硕大的怪物，一众怪物里最后的一位科学家，体内藏着怪物们仅剩的赖以生存的魔力源。",
        "",
        "：人类的魔力归根结底是来自于祂们的，这就是为什么用魔力凝成的【书】可以与祂们沟通…",
        "",
        "：以及为什么，我们必须救祂。",
        "：如果祂消失了，我们的魔力也会一起消失。",
        "",
        "：翻译了这么多词，相信人类已经能听懂很多怪物的语言了。",
        "：那么这次，靠我来换得和平吧。",
        "",
        "：108年5月17日",
        "：好麻烦……花了我不少功夫啊啊啊。",
        "：向一路来的民众解释这个并不难，大多数民众看见“怪物”能说书上的词汇和使用魔力机器，基本上就都信了。",
        "：额，我自己的名声也占很大一部分原因吧，哈哈。",
        "：不过和教会硬碰硬还是挺难的，还必须要解释清楚这家伙和我们之间的利益关系。",
        "：为了防止教会搞什么幺蛾子把神明关起来排除异己啥的，我这一路上跟民众解释神明事宜的时侯特意绕开了教会势力，现在大家都知道怪物们是神了，教会想瞒也瞒不住了哈哈。",
        "：我真聪明，噢耶。",
        "：现在迫于压力，教会已经答应帮助神明一族入住城邦啦。神明祂们也答应自己会建立自治区，尽量不干扰我们的生活。",
        "：终于不用再看见无谓的牺牲喽。",
        "：好了好了，忙完这些我得去拜访一个人……",
        "",
        "：我听神明科学家说，那具山洞中的骸骨就是瑞秋前辈的。",
        "：当时她受了很严重的伤，神明把她带进山洞静养。",
        "：她当时也发现了神明懂得基本的图像，于是拼尽全力想把自己与神明交谈后得到的讯息留给后来的人。",
        "：但她的魔力不足以翻译语言，她只能在墙上留下那样的壁画。魔法能让图像保存得比纸张更久，久到足以等到将来的某个人将真相带回城邦。",
        "",
        "：很不幸，前辈还是去世了。",
        "：我得再回一趟洞穴，把她的骸骨带回故乡。",
        "",
        "：您想要的和平来了哦，瑞秋前辈。"
    };

    // 黑块：一个汉字一个
    private const string k_block = "■";

    // 书上全部 15 个词条，好 / 坏结局的分支就看它们是不是都显示出来了
    private static readonly string[] k_allWords =
    {
        "shen", "moli", "renlei", "xiaoshi", "meiyou",
        "zhandou", "huifu", "shu", "fangshi", "tanxianzhe",
        "guaiwu", "goutong", "chouhen", "heping", "kewang"
    };

    // 这段交互是否正在进行，防止按 E 连开
    private bool busy;

    private PlayerController player;

    private void Awake()
    {
        if (paintingAnimator == null)
        {
            paintingAnimator = GetComponent<Animator>();
        }

        if (paintingInput == null)
        {
            paintingInput = GetComponent<PaintingInput>();
        }
    }

    public void TriggerAction()
    {
        // 已经在结局 / 已经有对白在播 / 正在这段交互里，都不响应
        if (busy) return;
        if (EndingManager.instance == null || EndingManager.instance.IsEnding) return;
        if (TalkController.instance != null && TalkController.instance.IsTalking) return;

        StartCoroutine(AskCo());
    }

    // 观察对白 -> 最后一句停住 -> 显示 是 / 否
    private IEnumerator AskCo()
    {
        busy = true;

        // 最后一句打完后停住不结束，点击也不会推进，等玩家点按钮
        if (!TalkController.PlayTalkHold(paintingLines))
        {
            busy = false;
            yield break;
        }

        while (TalkController.instance != null && !TalkController.instance.IsHolding)
        {
            yield return null;
        }

        // 保持暂停，按钮会自己提到最上层
        Time.timeScale = 0f;
        EndingManager.instance.SetPlayerInput(false);
        EndingManager.instance.ShowYesNo(OnChoice);
    }

    private void OnChoice(bool isYes)
    {
        // 选否：等对话框渐隐完，恢复游戏，允许再次触发
        if (!isYes)
        {
            StartCoroutine(ResumeAfterTalkCo());
            return;
        }

        StartCoroutine(LightUpCo());
    }

    private IEnumerator ResumeAfterTalkCo()
    {
        while (TalkController.instance != null && TalkController.instance.IsTalking)
        {
            yield return null;
        }

        EndingManager.instance.SetPlayerInput(true);
        Time.timeScale = 1f;
        busy = false;
    }

    // 点亮壁画
    private IEnumerator LightUpCo()
    {
        // 先等停住的对话框渐隐完，再开始点亮动画
        while (TalkController.instance != null && TalkController.instance.IsTalking)
        {
            yield return null;
        }

        // 点亮动画要正常播放：时间保持流动，但玩家仍然不能操作
        Time.timeScale = 1f;
        EndingManager.instance.SetPlayerInput(false);

        bool allJudged = AreAllWordsShown();

        // 动画参数：先 isAll（成功/失败），再 Yes（开始点亮）
        paintingAnimator.SetBool("isAll", allJudged);
        paintingAnimator.SetBool("Yes", true);

        // 全部词条判定成功 -> 好结局
        if (allJudged)
        {
            yield return GoodEndingCo();
            yield break;
        }

        // 等点亮失败动画播完
        yield return new WaitForSecondsRealtime(lightAnimationWait);

        yield return PlayTalkAndWait(failLines);

        // 怪物出场
        Transform monsterTransform = ShowMonster();
        PlayFx(monsterEnterClip);

        if (monsterTransform != null)
        {
            FacePlayerTo(monsterTransform);
        }

        // 怪物入场动画要能播，时间流动；玩家依然锁着
        Time.timeScale = 1f;
        EndingManager.instance.SetPlayerInput(false);

        yield return new WaitForSecondsRealtime(monsterEntryWait);

        // 怪物台词：书上显示了的词正常显示，没显示的用黑块
        yield return PlayTalkAndWait(BuildMonsterLines());

        yield return PlayTalkAndWait(playerAfterMonsterLines);

        // 怪物死亡动画：先让时间流动，动画才能播
        Time.timeScale = 1f;
        EndingManager.instance.SetPlayerInput(false);

        if (monster != null)
        {
            // 这个场景的 Boss 上没有 BossAnimator 组件，直接给 Animator 传参数
            Animator monsterAnimator = monster.GetComponentInChildren<Animator>(true);
            if (monsterAnimator != null)
            {
                monsterAnimator.SetBool("isDead", true);
            }
        }

        yield return new WaitForSecondsRealtime(deathAnimationWait);

        yield return PlayTalkAndWait(playerAfterDeathLines);

        // 地震 + 黑屏 + 对白 + 3 秒 -> 结算书
        EndingManager.instance.StartCollapse(badEndingLines);
    }

    // 好结局：点亮成功动画 -> 两句对白 -> 等玩家填"是 / 创造"
    private IEnumerator GoodEndingCo()
    {
        // 先等点亮成功动画播完（壁画和两个子物体文本亮起来）
        yield return new WaitForSecondsRealtime(paintingSuccessWait);

        // 两个文本在场景里默认是隐藏的，这里直接显示出来
        if (paintingInput != null) paintingInput.ShowTexts();

        yield return PlayTalkAndWait(goodStartLines);

        // 对白播完后让角色恢复行动，玩家可以边走动边填
        Time.timeScale = 1f;
        EndingManager.instance.SetPlayerInput(true);

        if (paintingInput == null)
        {
            Debug.LogWarning("[CavePainting] 没找到 PaintingInput，好结局卡住了", this);
            yield break;
        }

        Debug.Log("[CavePainting] 好结局：开始让玩家填壁画上的两个空", this);
        paintingInput.Begin(OnPaintingWordsSolved);
    }

    private void OnPaintingWordsSolved()
    {
        StartCoroutine(GoodStoryCo());
    }

    // 两个空填对之后：怪物出场 -> 好结局台词 -> 虚弱 -> 黑屏长文案
    private IEnumerator GoodStoryCo()
    {
        yield return PlayTalkAndWait(goodAfterInputLines);

        // 怪物出场
        Transform monsterTransform = ShowMonster();
        PlayFx(monsterEnterClip);

        if (monsterTransform != null)
        {
            FacePlayerTo(monsterTransform);
        }

        // 登场动画要能播，时间流动；玩家仍然锁着
        Time.timeScale = 1f;
        EndingManager.instance.SetPlayerInput(false);

        yield return new WaitForSecondsRealtime(monsterEntryWait);

        // 怪物台词（是 / 创造 已经填对，全部显示）
        yield return PlayTalkAndWait(goodMonsterLines);

        // 虚弱动画：Animator 里的参数叫 goodEnd（对应 WeakLayer 的 Weak 状态）
        Time.timeScale = 1f;
        EndingManager.instance.SetPlayerInput(false);

        if (monster != null)
        {
            Animator monsterAnimator = monster.GetComponentInChildren<Animator>(true);
            if (monsterAnimator != null)
            {
                monsterAnimator.SetBool("goodEnd", true);
            }
        }

        yield return new WaitForSecondsRealtime(weakAnimationWait);

        // 玩家最后两句
        yield return PlayTalkAndWait(goodPlayerLines);

        // 渐显黑屏 + Falling Leaves + 6 秒 + 长文案
        EndingManager.instance.StartGoodEnding(goodNarrationLines, bgmAudioEvent, fallingLeavesClip);
    }

    // 15 个词条是不是都已经显示在书上
    private bool AreAllWordsShown()
    {
        for (int i = 0; i < k_allWords.Length; i++)
        {
            if (!DramaInputManager.IsWordShown(k_allWords[i]))
            {
                return false;
            }
        }

        return true;
    }

    // 播一段对白并等它播完；播完接着保持暂停
    private IEnumerator PlayTalkAndWait(string[] lines)
    {
        if (lines == null || lines.Length == 0) yield break;

        if (!TalkController.PlayTalk(lines)) yield break;

        while (TalkController.instance != null && TalkController.instance.IsTalking)
        {
            yield return null;
        }

        Time.timeScale = 0f;
        EndingManager.instance.SetPlayerInput(false);
    }

    // 显示怪物：关掉它的战斗 AI，只留 Animator 演出
    private Transform ShowMonster()
    {
        if (monster == null) return null;

        BossController controller = monster.GetComponentInChildren<BossController>(true);
        if (controller != null)
        {
            controller.enabled = false;
        }

        monster.SetActive(true);

        // 出场朝向反了，翻一下 x
        Vector3 scale = monster.transform.localScale;
        monster.transform.localScale = new Vector3(-scale.x, scale.y, scale.z);

        Rigidbody2D body = monster.GetComponent<Rigidbody2D>();
        if (body != null)
        {
            // 别让它自己往下掉，位置交给演出控制
            body.velocity = Vector2.zero;
            body.simulated = false;
        }

        return monster.transform;
    }

    // 玩家转向怪物（玩家朝向靠 localScale.x 的正负）
    private void FacePlayerTo(Transform target)
    {
        PlayerController playerController = GetPlayer();
        if (playerController == null || target == null) return;

        Transform playerTransform = playerController.transform;
        float direction = target.position.x >= playerTransform.position.x ? 1f : -1f;

        Vector3 scale = playerTransform.localScale;
        playerTransform.localScale = new Vector3(direction * Mathf.Abs(scale.x), scale.y, scale.z);
    }

    private PlayerController GetPlayer()
    {
        if (player == null)
        {
            player = FindAnyObjectByType<PlayerController>();
        }

        return player;
    }

    private void PlayFx(AudioClip clip)
    {
        if (fxAudioEventSO != null && clip != null)
        {
            fxAudioEventSO.RaiseEvent(clip);
        }
    }

    // 把台词模板里的 {拼音|中文} 换成实际文字：书上显示过 -> 中文，否则 -> 黑块
    private string[] BuildMonsterLines()
    {
        string[] result = new string[monsterTemplateLines.Length];

        for (int i = 0; i < monsterTemplateLines.Length; i++)
        {
            result[i] = BuildLine(monsterTemplateLines[i]);
        }

        return result;
    }

    private string BuildLine(string template)
    {
        string result = "";
        int start = 0;

        while (true)
        {
            int open = template.IndexOf('{', start);

            if (open < 0)
            {
                result += template.Substring(start);
                break;
            }

            result += template.Substring(start, open - start);

            int close = template.IndexOf('}', open);
            if (close < 0)
            {
                result += template.Substring(open);
                break;
            }

            string token = template.Substring(open + 1, close - open - 1);
            string[] parts = token.Split('|');
            string pinyin = parts[0];
            string chinese = parts[1];

            if (DramaInputManager.IsWordShown(pinyin))
            {
                result += chinese;
            }
            else
            {
                result += new string(k_block[0], chinese.Length);
            }

            start = close + 1;
        }

        return result;
    }
}
