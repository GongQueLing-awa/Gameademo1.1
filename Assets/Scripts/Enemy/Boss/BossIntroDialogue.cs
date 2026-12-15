using MyGame.UI;
using UnityEngine;

/// <summary>
/// Boss 战前的"怪物独白"。
/// 玩家和怪物横向距离小于设定值（默认 7）时自动播一次，之后这局不再播
/// （重开游戏或回档重新进场景会重新算，所以这里就用普通 bool，不写存档）。
///
/// 挂在 BossScene 的 Boss 物体上。
///
/// 对白里的词条会检查"是否已经显示在大书上"：
/// 显示过的原样显示，没显示过的用黑色方块遮住。
/// 「是」「创造」不在书上，直接写死成方块，永远不显示。
/// </summary>
public class BossIntroDialogue : MonoBehaviour
{
    [Tooltip("触发对话的横向距离：玩家和怪物的 x 坐标差小于它就开始播")]
    [SerializeField] private float triggerDistanceX =6f;

    // 黑色方块：一个汉字一个。字体里没有这个字符的话改这里
    private const string block = "■";

    // 对白模板。{拼音|中文} 会在播放前替换：
    //   书上看得到 -> 换成中文；看不到 -> 换成一个字一个方块
    private static readonly string[] lines =
    {
        "怪物：{tanxianzhe|探险者}……",
        "你：……你在说什么？", 
        "怪物：{guaiwu|怪物}……{meiyou|没有}{fangshi|方式}……{goutong|沟通}。",
        "怪物：{guaiwu|怪物}……{meiyou|没有}{chouhen|仇恨}……{renlei|人类}。",
        "怪物：{guaiwu|怪物}……{meiyou|没有}{kewang|渴望}……{zhandou|战斗}。",
        "怪物：{guaiwu|怪物}……" + block + "……{shen|神}……",
        "怪物：{guaiwu|怪物}……" + block + block + "……{renlei|人类}。",
        "怪物：{guaiwu|怪物}……{moli|魔力}……{xiaoshi|消失}…",
        "怪物：{guaiwu|怪物}……{kewang|渴望}……{huifu|恢复}。",
        "怪物：{guaiwu|怪物}…{kewang|渴望}……{heping|和平}。",
    };

    private Transform player;
    private bool hasPlayed;

    private void Update()
    {
        // 这局已经播过了，不再检测
        if (hasPlayed) return;  

        // 传送过程中玩家坐标还没落位，先不判断
        if (SceneLoader.isTeleporting) return;

        // 游戏被暂停时（比如书开着、别的对白正在播）先不触发
        if (Time.timeScale == 0f) return;

        // 玩家还没出现（或者还没激活）就等下帧
        if (player == null)
        {
            GameObject playerObject = GameObject.Find("player");
            if (playerObject == null) return;

            player = playerObject.transform;
        }

        // 只看横向距离：怪物刚进视野没多久就触发
        float distanceX = Mathf.Abs(player.position.x - transform.position.x);
        if (distanceX >= triggerDistanceX) return;

        // 开始播；如果已经有别的对白在播，PlayTalk 会返回 false，下帧再试
        if (!TalkController.PlayTalk(BuildLines())) return;

        hasPlayed = true;
    }

    // 把模板逐句替换成实际要播的句子
    private string[] BuildLines()
    {
        string[] result = new string[lines.Length];

        for (int i = 0; i < lines.Length; i++)
        {
            result[i] = BuildLine(lines[i]);
        }

        return result;
    }

    // 一句模板的替换：{拼音|中文} -> 中文 或 方块
    private string BuildLine(string template)
    {
        string result = "";
        int start = 0;

        while (true)
        {
            int open = template.IndexOf('{', start);

            // 没有更多词条了，把剩下的普通文字接上
            if (open < 0)
            {
                result += template.Substring(start);
                break;
            }

            // 先接上 { 前面的普通文字（比如 "怪物："）
            result += template.Substring(start, open - start);

            int close = template.IndexOf('}', open);
            if (close < 0)
            {
                // 模板写错了（少了右括号），原样保留，别崩
                result += template.Substring(open);
                break;
            }

            // token 形如 "guaiwu|怪物"
            string token = template.Substring(open + 1, close - open - 1);
            string[] parts = token.Split('|');
            string pinyin = parts[0];
            string chinese = parts[1];

            // 书上已经显示 = 通过过判定，显示原词；否则一个字一个方块
            if (DramaInputManager.IsWordShown(pinyin))
            {
                result += chinese;
            }
            else
            {
                result += new string(block[0], chinese.Length);
            }

            start = close + 1;
        }

        return result;
    }
}
