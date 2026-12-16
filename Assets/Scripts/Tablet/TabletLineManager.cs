using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using MyGame.UI;

// 一个技能的答案：技能名 + 需要连出来的边
[Serializable]
public class TabletAnswer
{
    [Tooltip("技能名，比如 飞行、攻击、防卫、加血")]
    public string skillName;

    [Tooltip("需要连出来的边，每条写成 名字-名字，比如 Tabletsmall-Tabletbig")]
    public string[] edges;
}

public class TabletLineManager : MonoBehaviour, ISaveable
{
    // 全场景只有一份，石碑通过它找到管理器
    public static TabletLineManager instance;

    [Header("引用")]
    [Tooltip("玩家身上的 Lightpoint，线的最后一端")]
    public Transform playerLight;

    [Tooltip("玩家身上的 PlayerController，留空会自动找。解锁防卫/加血时要改它上面的开关")]
    public PlayerController playerCtrl;

    [Header("答案（可以在这里继续加新技能）")]
    [Tooltip("每个技能一组答案，判定时按顺序找第一个完全符合的")]
    public List<TabletAnswer> answers = new List<TabletAnswer>()
    {
        new TabletAnswer()
        {
            skillName = "飞行",
            edges = new string[]
            {
                "Tabletsmall-Tabletbig",
                "Tabletbig-Tablettiny",
                "Tablettiny-Tabletsmall"
            }
        },
        new TabletAnswer()
        {
            skillName = "攻击",
            edges = new string[]
            {
                "Tabletsmall-Tabletbig",
                "Tabletbig-Tablettiny",
                "Tablettiny-Tabletsmall",
                "Tablettiny-Tabletbig1",
                "Tabletbig1-Tablettiny1",
                "Tablettiny1-Tabletsmall1"
            }
        }
    };

    [Header("UI 提示（把文本拖进来，留空就不显示）")]
    public TMP_Text successText;
    public TMP_Text failText;
    public TMP_Text repeatText;

    [Tooltip("词条解锁提示 TextWords，和上面几个用同一套淡入淡出")]
    public TMP_Text wordsText;

    [Tooltip("瑞秋隐藏解锁时显示的文本；留空就用 wordsText")]
    public TMP_Text secretText;

    [Tooltip("瑞秋隐藏解锁时显示的内容")]
    public string secretMessage = "*似乎有什么地方被打开了……*";

    [Tooltip("提示文字停留多少秒后开始淡出")]
    public float tipShowTime = 2f;

    [Tooltip("淡入淡出各花多少秒")]
    public float fadeTime = 0.3f;

    // 技能名在 UI 里显示的颜色（青色 #53CEE7）
    private const string k_skillNameColor = "53CEE7";

    // 三个提示的原始模板文字。Awake 里从 TMP_Text.text 读出来存着，
    // 每次显示都从模板出发替换 wordsPoint，避免上一次替换后的富文本残留
    // 重要：template 只在 Awake 写一次，HandleSceneLoaded 里只"用模板重置 text"，
    // 绝不反向 "text → template"，防止富文本污染模板
    private string successTemplate;
    private string failTemplate;
    private string repeatTemplate;
    private string wordsTemplate;

    // 当前正在跑的那个淡入淡出协程。同时只应该有一个提示在显示
    private Coroutine currentFadeCo;

    // 词条提示的队列：同一刻解锁多个词条时排队，一个一个放，不叠在一起
    private Queue<string> wordTipQueue = new Queue<string>();

    // 正在跑"词条提示连播"的那个协程，空表示现在没在放
    private Coroutine wordTipsCo;

    [Header("线的样子")]
    public float lineWidth = 0.08f;

    [Tooltip("线的排序层，默认 bottom")]
    public string lineSortingLayer = "bottom";

    [Tooltip("同一层里的顺序，数字越大越靠前")]
    public int lineSortingOrder = 1;

    [Tooltip("线的材质。留空会自动用 2D 精灵默认材质")]
    public Material lineMaterial;

    // 已经按过的石碑，按按下的顺序存
    private List<TabletTouch> pressedTablets = new List<TabletTouch>();

    // 已经连出来的边，比如 "Tabletsmall-Tabletbig"
    private List<string> drawnEdges = new List<string>();

    private LineRenderer beam;

    // 已经解锁过的技能。静态的，切换场景也不会丢
    public static List<string> unlockedSkills = new List<string>();

    public static bool IsSkillUnlocked(string skillName)
    {
        return unlockedSkills.Contains(skillName);
    }

    [Header("调试用：手动解锁（Play Mode 下改了立即生效）")]
    [Tooltip("勾上 = 飞行已解锁；取消 = 飞行锁住")]
    public bool flyUnlocked;

    [Tooltip("勾上 = 攻击已解锁；取消 = 攻击锁住")]
    public bool attackUnlocked;

    // OnValidate：你在 Inspector 里改任何字段都会自动调这里，
    // 不管是在 Editor 里改还是 Play Mode 里改。Unity 自带的魔法方法
    private void OnValidate()
    {
        SyncManualUnlocks();
    }

    // 把 Inspector 上的两个 bool 同步到真正的解锁状态（static 列表 + AttactController）
    private void SyncManualUnlocks()
    {
        // 把 Inspector 上的勾选同步给玩家的飞行开关
        PlayerController.flyUnlocked = flyUnlocked;

        if (flyUnlocked)
        {
            if (!unlockedSkills.Contains("飞行")) unlockedSkills.Add("飞行");
            if (!unlockedSkills.Contains("飞翔")) unlockedSkills.Add("飞翔"); // 兼容旧名
        }
        else
        {
            unlockedSkills.Remove("飞行");
            unlockedSkills.Remove("飞翔");
        }

        if (attackUnlocked)
        {
            if (!unlockedSkills.Contains("攻击")) unlockedSkills.Add("攻击");
            AttactController.attackUnlocked = true;
        }
        else
        {
            unlockedSkills.Remove("攻击");
            AttactController.attackUnlocked = false;
        }
    }

    // 开新游戏时由 SceneLoader 调用：解锁记录全清，飞行/攻击重新锁上。
    // 如果你在 Inspector 上勾了调试解锁，就按勾选来（SyncManualUnlocks 会照勾选同步）
    public void ResetSkillsForNewGame()
    {
        unlockedSkills.Clear();
        PlayerController.flyUnlocked = false;
        AttactController.attackUnlocked = false;

        SyncManualUnlocks();
    }

    private void Awake()
    {
        // 切场景时偶尔会出现"新 Manager 先 Awake，旧 Manager 还没 OnDestroy"的顺序，
        // 旧 instance 还指向自己。先把可能没清干净的旧 instance 干掉，避免双实例
        if (instance != null && instance != this)
        {
            instance.ForceCleanupNow();
        }

        instance = this;

        // 订阅场景切换事件。Player 是 DontDestroyOnLoad 时，OnDestroy 不会在切场景时调，
        // 只能靠 sceneLoaded 来兜底清理残留的协程和半透明 text
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;

        // 没拖玩家就自动找玩家，再用它找 Lightpoint
        if (playerCtrl == null)
        {
            playerCtrl = FindAnyObjectByType<PlayerController>();
        }

        if (playerLight == null && playerCtrl != null)
        {
            playerLight = playerCtrl.transform.Find("Lightpoint");
        }

        if (playerLight == null)
        {
            Debug.LogError("没找到玩家 Lightpoint，请把玩家身上的 Lightpoint 拖到 playerLight 上", this);
        }

        CreateBeam();

        // 把 Inspector 里填好的原文案存成模板，以后每次替换都从模板出发
        // 这样即使上一次替换后的富文本残留在 tip.text 里，也不会污染下一次
        successTemplate = successText != null ? successText.text : "";
        failTemplate = failText != null ? failText.text : "";
        repeatTemplate = repeatText != null ? repeatText.text : "";
        wordsTemplate = wordsText != null ? wordsText.text : "";

        // 兼容旧存档：老版本解锁过的 "飞翔" 统一改叫 "飞行"
        if (unlockedSkills.Remove("飞翔"))
        {
            unlockedSkills.Add("飞行");
        }

        // 开局把 Inspector 上两个调试勾选框同步到 static 状态
        // 这样勾上 flyUnlocked 进场就直接有飞行，取消就是锁着
        SyncManualUnlocks();

        // 开局先把提示文字藏起来（同时重置 alpha，免得下次淡入时继承上一次的透明度）
        HideAllTips();

        // 如果瑞秋在这一轮游戏里解锁过，而当前场景已经加载好了，
        // 这里补一次应用（防止管理器是在场景加载之后才创建的）
        if (IsSkillUnlocked("瑞秋"))
        {
            ApplyRachelSceneChange(false);
        }
    }

    private void OnEnable()
    {
        ISaveable saveable = this;
        saveable.RegisterSaveData();
    }

    private void OnDisable()
    {
        ISaveable saveable = this;
        saveable.UnRegisterSaveData();
    }

    private void OnDestroy()
    {
        // 停止监听场景切换
        SceneManager.sceneLoaded -= HandleSceneLoaded;

        // 切场景时强制停协程 + 把所有 text 藏干净，
        // 不然 FadeTipCo 跑到一半被 Unity 强杀，text 会留着 SetActive(true) 半透明卡死
        ForceCleanupNow();

        // 切场景销毁管理器时清掉静态引用，避免指向已经消失的对象
        if (instance == this)
        {
            instance = null;
        }
    }

    // 新场景加载完毕时：
    // 1. 停协程 + 强制隐藏所有 text（包括重置内容回模板，防止富文本残留）
    // 2. 绝不反向覆盖 template！template 只在 Awake 写一次，永远保持干净
    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ForceCleanupNow();

        // 把所有 text 的内容强制重置回干净模板
        // 因为旧场景的 text 可能还残留在被替换过的富文本状态里
        ResetTextToTemplate(successText, successTemplate);
        ResetTextToTemplate(failText, failTemplate);
        ResetTextToTemplate(repeatText, repeatTemplate);
        ResetTextToTemplate(wordsText, wordsTemplate);
        ResetTextToTemplate(secretText, secretMessage);

        // 瑞秋是永久解锁：每次新场景加载后都重新应用一次
        // 这样离开再回来，HideCover 仍然是藏起来的、TeleportR 仍然是显示的
        if (IsSkillUnlocked("瑞秋"))
        {
            ApplyRachelSceneChange(false);
        }
    }

    // 强制把所有 text 藏干净 + 重置内容回模板 + 重置 alpha
    // 比 HideAllTips 更狠：就算协程被半路强杀，状态也能清干净
    private void ForceCleanupNow()
    {
        // 停掉所有正在跑的协程
        // 协程被强杀时会停在半路，比如 alpha=0.3 就停了，text 物体还 SetActive(true)
        if (currentFadeCo != null)
        {
            StopCoroutine(currentFadeCo);
            currentFadeCo = null;
        }

        if (wordTipsCo != null)
        {
            StopCoroutine(wordTipsCo);
            wordTipsCo = null;
        }

        // 强制把所有 text 藏干净 + 重置内容回模板
        ForceHideText(successText, successTemplate);
        ForceHideText(failText, failTemplate);
        ForceHideText(repeatText, repeatTemplate);
        ForceHideText(wordsText, wordsTemplate);
        ForceHideText(secretText, secretMessage);

        // 清线和内部状态
        if (beam != null)
        {
            beam.positionCount = 0;
            beam.enabled = false;
        }

        pressedTablets.Clear();
        drawnEdges.Clear();
        wordTipQueue.Clear();
    }

    // 强制隐藏一个 TMP_Text：SetActive(false) + alpha=1 + 内容重置回模板
    // 保证下次 ShowTip 时，text 在一个完全干净的状态里
    private void ForceHideText(TMP_Text tip, string template)
    {
        if (tip == null || !tip.gameObject) return;

        tip.text = template; // 把富文本残留清掉，下次从干净模板出发
        Color c = tip.color;
        c.a = 1f;
        tip.color = c;
        tip.gameObject.SetActive(false);
    }

    // 把 text 内容强制重置成 template（不改 active 状态）
    // 给 HandleSceneLoaded 用，它先 ForceCleanupNow，这里再补一次 reset 保险
    private void ResetTextToTemplate(TMP_Text tip, string template)
    {
        if (tip == null || !tip.gameObject) return;
        tip.text = template;
    }

    private void CreateBeam()
    {
        // 新建一个空物体专门放线。
        // 不挂在玩家下面，因为玩家会被翻转/缩放，线会跟着变形。
        GameObject beamObject = new GameObject("TabletBeam");

        beam = beamObject.AddComponent<LineRenderer>();
        beam.positionCount = 0;
        beam.useWorldSpace = true;
        beam.startWidth = lineWidth;
        beam.endWidth = lineWidth;
        beam.startColor = Color.white;
        beam.endColor = Color.white;
        beam.sortingLayerName = lineSortingLayer;
        beam.sortingOrder = lineSortingOrder;

        // 有拖材质就用拖的，没有就用 2D 精灵默认材质
        if (lineMaterial != null)
        {
            beam.material = lineMaterial;
        }
        else
        {
            beam.material = new Material(Shader.Find("Sprites/Default"));
        }

        beam.enabled = false;
    }

    private void Update()
    {
        if (pressedTablets.Count > 0)
        {
            RefreshBeam();
        }

        // 回车判定。用新输入系统的 Keyboard.current 直接读，不用改输入资源
        if (Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame)
        {
            Judge();
        }
    }

    // 石碑被按 E 激活时，TabletTouch 会调用这里
    public void TabletPressed(TabletTouch tablet)
    {
        if (tablet == null) return;

        if (string.IsNullOrEmpty(tablet.tabletName))
        {
            Debug.LogWarning("这块石碑没填 tabletName，先跳过", tablet);
            return;
        }

        // 同一块石碑连续按两次就忽略，避免画出长度 0 的边。
        // 这里按名字判断，父物体和子物体都挂了 TabletTouch 也能去重。
        if (pressedTablets.Count > 0)
        {
            TabletTouch lastTablet = pressedTablets[pressedTablets.Count - 1];

            if (lastTablet.tabletName == tablet.tabletName)
            {
                return;
            }
        }

        bool isFirstOne = pressedTablets.Count == 0;

        // 如果这块碑上一轮成功过，先关掉 HaveAcceed，才能重新点亮
        tablet.WakeUp();

        if (isFirstOne)
        {
            // 只有第一块碑 isFirst 为真
            tablet.SetFirst(true);
        }
        else
        {
            tablet.SetFirst(false);

            // 把上一块碑和这块碑连成一条边
            TabletTouch lastTablet = pressedTablets[pressedTablets.Count - 1];
            drawnEdges.Add(MakeEdgeName(lastTablet.tabletName, tablet.tabletName));
        }

        pressedTablets.Add(tablet);
        RefreshBeam();
    }

    // 刷新线：所有已按石碑 + 玩家，最后一个点永远是玩家
    private void RefreshBeam()
    {
        if (playerLight == null) return;

        beam.enabled = true;
        beam.positionCount = pressedTablets.Count + 1;

        for (int i = 0; i < pressedTablets.Count; i++)
        {
            beam.SetPosition(i, GetTabletLightPos(pressedTablets[i]));
        }

        // 最后一段：当前石碑 -> 玩家，每帧跟着玩家动
        beam.SetPosition(pressedTablets.Count, playerLight.position);
    }

    private Vector3 GetTabletLightPos(TabletTouch tablet)
    {
        // 没拖 Light 就用石碑自己的位置，至少不会报错
        if (tablet.lightPoint != null)
        {
            return tablet.lightPoint.position;
        }

        return tablet.transform.position;
    }

    // 把两个名字整理成一条边，保证 大-小 和 小-大 是同一个字符串
    private string MakeEdgeName(string a, string b)
    {
        a = a.Trim();
        b = b.Trim();

        if (string.CompareOrdinal(a, b) > 0)
        {
            return b + "-" + a;
        }

        return a + "-" + b;
    }

    private void Judge()
    {
        // 还没连线就不判定
        if (drawnEdges.Count == 0) return;

        // 找第一个和连线完全一样的答案
        TabletAnswer matched = null;

        foreach (TabletAnswer answer in answers)
        {
            if (IsSameAsAnswer(answer))
            {
                matched = answer;
                break;
            }
        }

        // 没对上任何答案：失败
        if (matched == null)
        {
            PlayResultOnAll(false);
            ShowTip(failText, null); // 失败提示里没技能名，传 null 就保留原文案
            ClearLine();
            return;
        }

        // 对上了，但这个技能以前已经解锁过：也算失败
        if (IsSkillUnlocked(matched.skillName))
        {
            PlayResultOnAll(false);
            ShowTip(repeatText, matched.skillName);
            ClearLine();
            return;
        }

        // 第一次解锁
        PlayResultOnAll(true);
        unlockedSkills.Add(matched.skillName);
        UnlockSkill(matched.skillName);

        if (matched.skillName == "瑞秋")
        {
            // 瑞秋不是技能，不显示普通技能解锁提示，改成隐藏剧情提示
            ShowSecretTip();
        }
        else
        {
            ShowTip(successText, matched.skillName);
        }

        ClearLine();
    }

    private bool IsSameAsAnswer(TabletAnswer answer)
    {
        if (answer.edges == null) return false;
        if (answer.edges.Length != drawnEdges.Count) return false;

        foreach (string need in answer.edges)
        {
            string[] names = need.Split('-');

            if (names.Length != 2)
            {
                Debug.LogWarning($"答案里的边写错了：{need}，应该写成 名字-名字", this);
                return false;
            }

            string fixedEdge = MakeEdgeName(names[0], names[1]);

            if (!drawnEdges.Contains(fixedEdge))
            {
                return false;
            }
        }

        return true;
    }

    // 让所有连过的石碑播结果动画。闭合三角时第一块碑会出现两次，这里去重
    private void PlayResultOnAll(bool success)
    {
        List<TabletTouch> done = new List<TabletTouch>();

        foreach (TabletTouch tablet in pressedTablets)
        {
            if (done.Contains(tablet)) continue;
            done.Add(tablet);

            if (success)
            {
                tablet.PlaySuccess();
            }
            else
            {
                tablet.PlayFail();
            }
        }
    }

    private void ClearLine()
    {
        foreach (TabletTouch tablet in pressedTablets)
        {
            tablet.ClearFirst();
        }

        pressedTablets.Clear();
        drawnEdges.Clear();
        beam.positionCount = 0;
        beam.enabled = false;
    }

    private void UnlockSkill(string skillName)
    {
        if (skillName == "飞行" || skillName == "飞翔")
        {
            // 打开玩家身上的飞行开关（PlayerController 里的静态变量）
            PlayerController.flyUnlocked = true;
        }
        else if (skillName == "攻击")
        {
            // 攻击已经写好了，把开关打开就行
            AttactController.attackUnlocked = true;

            // 解锁战斗技能的同时，解锁书里的"战斗"词条
            MyGame.UI.DramaInputManager.UnlockWord("zhandou");
        }
        else if (skillName == "防卫" || skillName == "防御" || skillName == "防护")
        {
            // 打开 PlayerController 里的防御开关（defendUnlocked），按防御键才有效
            if (playerCtrl != null)
            {
                playerCtrl.defendUnlocked = true;
            }
            else
            {
                Debug.LogWarning("解锁防卫失败：没找到 PlayerController，请把玩家拖到 playerCtrl 上", this);
            }
        }
        else if (skillName == "加血")
        {
            // 打开 PlayerController 里的加血开关，按 Q 才有效
            if (playerCtrl != null)
            {
                playerCtrl.addBloodUnlocked = true;
            }
            else
            {
                Debug.LogWarning("解锁加血失败：没找到 PlayerController，请把玩家拖到 playerCtrl 上", this);
            }

            // 加血解锁的同时，解锁书里的"恢复"词条
            MyGame.UI.DramaInputManager.UnlockWord("huifu");
        }
        else if (skillName == "瑞秋")
        {
            // 瑞秋不是技能，是隐藏场景开关：
            // 藏掉当前场景的 HideCover，把 TeleportR 显示出来
            ApplyRachelSceneChange(true);
        }
    }

    // 词条解锁提示：给 DramaInputManager 调的公开入口。
    // 同一刻来多个就排队，前一个淡入淡出播完，才播下一个
    public void ShowWordsTip(string wordName)
    {
        if (wordsText == null) return;

        wordTipQueue.Enqueue(wordName);

        if (wordTipsCo == null)
        {
            wordTipsCo = StartCoroutine(ShowWordTipsCo());
        }
    }

    // 依次播队列里的词条提示
    private IEnumerator ShowWordTipsCo()
    {
        while (wordTipQueue.Count > 0)
        {
            string wordName = wordTipQueue.Dequeue();

            // 把模板里的 wordsPoint 换成带颜色 #53CEE7 的中文词条名
            wordsText.text = wordsTemplate.Replace(
                "wordsPoint",
                $"<color=#{k_skillNameColor}>{wordName}</color>");

            // 播一次完整的淡入淡出；yield return 另一个协程 = 等它跑完再往下走
            yield return FadeTipCo(wordsText);
        }

        wordTipsCo = null;
    }

    // skillName 为 null = 失败提示，直接用原文案；
    // 否则把原文案里的 wordsPoint 替换成带青色的技能名（TMP 富文本）
    private void ShowTip(TMP_Text tip, string skillName)
    {
        if (tip == null) return;

        string template = GetTemplateFor(tip);
        string display = template;

        if (!string.IsNullOrEmpty(skillName))
        {
            display = display.Replace(
                "wordsPoint",
                $"<color=#{k_skillNameColor}>{skillName}</color>");
        }

        tip.text = display;

        // 上一个提示还没淡出完的话先停掉，免得重叠
        if (currentFadeCo != null) StopCoroutine(currentFadeCo);
        currentFadeCo = StartCoroutine(FadeTipCo(tip));
    }

    private string GetTemplateFor(TMP_Text tip)
    {
        if (tip == successText) return successTemplate;
        if (tip == failText) return failTemplate;
        if (tip == repeatText) return repeatTemplate;
        if (tip == wordsText) return wordsTemplate;
        if (tip == secretText) return secretMessage;
        return tip.text;
    }

    // 瑞秋专用：不走 wordsPoint 模板，直接显示一句固定的话
    // 没拖 secretText 就退回到 wordsText，保证不会什么都不显示
    private void ShowSecretTip()
    {
        TMP_Text tip = secretText != null ? secretText : wordsText;

        if (tip == null)
        {
            Debug.LogWarning("瑞秋已解锁，但 secretText 和 wordsText 都没拖", this);
            return;
        }

        // 瑞秋不显示常规技能提示：先把可能还在播的成功/失败/重复提示停掉藏起来
        if (currentFadeCo != null)
        {
            StopCoroutine(currentFadeCo);
            currentFadeCo = null;
        }

        SetTipInvisible(successText);
        SetTipInvisible(failText);
        SetTipInvisible(repeatText);

        // 如果退回到 wordsText，还要把词条队列停掉，免得两句字叠在一起
        if (tip == wordsText)
        {
            if (wordTipsCo != null)
            {
                StopCoroutine(wordTipsCo);
                wordTipsCo = null;
            }

            wordTipQueue.Clear();
        }

        tip.text = secretMessage;
        currentFadeCo = StartCoroutine(FadeTipCo(tip));
    }

    // 协程：先淡入 → 停留 → 淡出，然后自动隐藏
    // 一句话理解协程：就是一个能"暂停"的函数，yield return null 等下一帧再跑
    private IEnumerator FadeTipCo(TMP_Text tip)
    {
        SetAlpha(tip, 0f);
        tip.gameObject.SetActive(true);

        // 淡入：从 0 跑到 1
        // 用 unscaledDeltaTime / WaitForSecondsRealtime，开书暂停 (timeScale = 0) 时提示也能正常播
        float t = 0f;
        while (t < fadeTime)
        {
            t += Time.unscaledDeltaTime;
            SetAlpha(tip, Mathf.Clamp01(t / fadeTime));
            yield return null; // 等下一帧
        }

        // 停留不动（同样用真实时间，暂停时也会计时）
        yield return new WaitForSecondsRealtime(tipShowTime);

        // 淡出：从 1 跑到 0
        t = 0f;
        while (t < fadeTime)
        {
            t += Time.unscaledDeltaTime;
            SetAlpha(tip, 1f - Mathf.Clamp01(t / fadeTime));
            yield return null;
        }

        tip.gameObject.SetActive(false);
        SetAlpha(tip, 1f); // 重置 alpha，下次淡入从 0 覆盖就行

        // 正常播完后也把 text 内容重置回干净模板。
        // 否则富文本（<color=...>词</color>）会残留在 text 里，
        // HandleSceneLoaded 或下次 ForceHideText 虽然会清，
        // 但最稳妥是自己播完自己清
        tip.text = GetTemplateFor(tip);

        // 这里不要清 currentFadeCo：
        // 词条提示是嵌套在 wordTipsCo 里跑的，清掉会把同时播放的技能提示句柄也弄丢
        // 留着一个"已经跑完的协程"是无害的，下一次 StopCoroutine 也不会报错
    }

    private void SetAlpha(TMP_Text tip, float a)
    {
        Color c = tip.color;
        c.a = a;
        tip.color = c;
    }

    // 瑞秋解锁后的场景变化：藏掉 HideCover，显示 TeleportR
    // warnIfMissing 只在真正解锁那一刻传 true；切场景自动重应用时传 false，避免刷警告
    private void ApplyRachelSceneChange(bool warnIfMissing)
    {
        GameObject hideCover = FindInLoadedScenes("HideCover");
        GameObject teleportR = FindInLoadedScenes("TeleportR");

        if (hideCover != null) hideCover.SetActive(false);
        if (teleportR != null) teleportR.SetActive(true);

        if (warnIfMissing && (hideCover == null || teleportR == null))
        {
            Debug.LogWarning("瑞秋已解锁，但当前场景没同时找到 HideCover 和 TeleportR", this);
        }
    }

    // 在所有已加载场景里按名字找物体（true = 连未激活的也找）
    // 不能直接用 GameObject.Find，因为它找不到未激活的 TeleportR
    private GameObject FindInLoadedScenes(string objectName)
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded) continue;

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                Transform[] allChildren = root.GetComponentsInChildren<Transform>(true);

                foreach (Transform child in allChildren)
                {
                    if (child.name == objectName)
                    {
                        return child.gameObject;
                    }
                }
            }
        }

        return null;
    }

    public DataDefination GetDataID()
    {
        return GetComponent<DataDefination>();
    }

    public void GetSaveData(Data data)
    {
        // 已解锁的技能是一整份列表，直接拷进存档
        data.skillList.Clear();
        data.skillList.AddRange(unlockedSkills);

        // 防御 / 加血是 PlayerController 上的实例开关，单独存
        data.boolSaveData["defendUnlocked"] = playerCtrl != null && playerCtrl.defendUnlocked;
        data.boolSaveData["addBloodUnlocked"] = playerCtrl != null && playerCtrl.addBloodUnlocked;
    }

    public void LoadData(Data data)
    {
        unlockedSkills.Clear();
        unlockedSkills.AddRange(data.skillList);

        // 把列表里的技能重新写回各个开关
        PlayerController.flyUnlocked = unlockedSkills.Contains("飞行");
        AttactController.attackUnlocked = unlockedSkills.Contains("攻击");

        if (playerCtrl != null)
        {
            playerCtrl.defendUnlocked = data.GetBool("defendUnlocked");
            playerCtrl.addBloodUnlocked = data.GetBool("addBloodUnlocked");
        }

        // 瑞秋是场景开关，解锁过就立刻应用到当前场景
        if (IsSkillUnlocked("瑞秋"))
        {
            ApplyRachelSceneChange(false);
        }
    }

    private void HideAllTips()
    {
        SetTipInvisible(successText);
        SetTipInvisible(failText);
        SetTipInvisible(repeatText);
        SetTipInvisible(wordsText);
        SetTipInvisible(secretText);
    }

    private void SetTipInvisible(TMP_Text tip)
    {
        if (tip == null) return;

        Color c = tip.color;
        c.a = 1f; // 重置 alpha，避免下次 SetActive(true) 时继承透明状态
        tip.color = c;
        tip.gameObject.SetActive(false);
    }
}
