using MyGame.UI;
using UnityEngine;

/// <summary>
/// 挂在场景里的海报上（比如 "Book chouhen"）。
/// 玩家靠近按 E 时播一段对白；播到指定那一句时自动解锁一个词条。
/// 和书本一样，需要物体带 interactable 标签 + 触发器碰撞体。
/// </summary>
public class PosterTouch : MonoBehaviour, IInteractable
{
    [Header("按 E 后播的对白")]
    [Tooltip("一句一行，格式：说话人：话语。说话人留空（直接以冒号开头）就只显示话语")]
    public string[] lines =
    {
        "：（似乎是一张宣传海报。）",
        "：教会政府远征军需要你！光荣入伍，消灭不洁者，为和平而战！"
    };

    [Header("词条解锁")]
    [Tooltip("第几句开始播放时解锁词条。从 0 开始数，1 就是第二句")]
    public int unlockAtLineIndex = 1;

    [Tooltip("要解锁的词条拼音，跟词条物体名字去掉 Button 后转小写的结果一致")]
    public string unlockPinyin = "chouhen";

    // 自己这段对白是不是正在播（订阅事件期间为 true）
    private bool m_isListening;

    public void TriggerAction()
    {
        // 自己这段还没播完，别重复触发又订一遍事件
        if (m_isListening) return;

        // 先订上事件再播放。PlayTalk 开始后会先渐显，第一句打字前不会漏掉
        TalkController.LineStarted += HandleLineStarted;
        TalkController.TalkFinished += HandleTalkFinished;
        m_isListening = true;

        // 没播起来（没找到对话框 / 已经有一段对白在播）：把刚订的事件撤掉
        if (!TalkController.PlayTalk(lines))
        {
            StopListening();
        }
    }

    private void OnDisable()
    {
        // 物体半路被关掉时也要撤订阅，不然事件会一直挂着
        StopListening();
    }

    private void HandleLineStarted(int lineIndex)
    {
        // 不是指定那一句就不管
        if (lineIndex != unlockAtLineIndex) return;

        // 解锁"仇恨"词条（按拼音解锁，和词条物体名对应）
        DramaInputManager.UnlockWord(unlockPinyin);
    }

    private void HandleTalkFinished()
    {
        // 这段对白播完了，不再需要听事件
        StopListening();
    }

    private void StopListening()
    {
        if (!m_isListening) return;

        m_isListening = false;
        TalkController.LineStarted -= HandleLineStarted;
        TalkController.TalkFinished -= HandleTalkFinished;
    }
}
