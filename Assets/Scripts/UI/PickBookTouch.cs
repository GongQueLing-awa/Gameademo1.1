using MyGame.UI;
using UnityEngine;

/// <summary>
/// 挂在场景里的书本（名字必须是 "Book XXX"）上。
/// 玩家靠近按 E 时：书消失 → 显示对应纸张 → 解锁书名后缀对应的词条。
/// </summary>
public class PickBookTouch : MonoBehaviour, IInteractable
{
    public void TriggerAction()
    {
        // 书名形如 "Book meiyou"，去掉前面的 "Book " 就是这张纸的后缀
        string suffix = GetBookSuffix();

        if (string.IsNullOrEmpty(suffix))
        {
            Debug.LogWarning($"[{name}] 名字不是 \"Book XXX\" 格式，没法找到对应的纸", this);
            return;
        }

        // 书被捡走：先从场景里消失，避免再按一次
        gameObject.SetActive(false);

        // 显示对应纸张（暂停游戏、藏血条等都在 PaperController 里处理）
        PaperController.ShowPaper(suffix);

        // 同时解锁后缀对应的词条。
        // 后缀可能是 "goutong fangshi" 这种两个词，所以按空格拆开，一个一个解锁。
        string[] words = suffix.Split(' ');
        foreach (string word in words)
        {
            // 词条判定用的是小写拼音，所以这里也转成小写
            DramaInputManager.UnlockWord(word.ToLower());
        }
    }

    private string GetBookSuffix()
    {
        // "Book " 正好是 5 个字符（B o o k 空格）
        if (name.StartsWith("Book "))
        {
            return name.Substring(5);
        }

        return name;
    }
}
