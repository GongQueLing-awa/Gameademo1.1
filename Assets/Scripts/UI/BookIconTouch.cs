using MyGame.UI;
using UnityEngine;

public class BookIconTouch : MonoBehaviour, IInteractable
{
    public AudioDefination audioDefination;

    // 整个游戏只捡一次书，捡过就再也不触发
    public static bool bookPicked;

    private void Start()
    {
        // 如果之前已经捡过了，这个起点就不该再出现
        if (bookPicked)
        {
            gameObject.SetActive(false);
        }
    }

    public void TriggerAction()
    {
        // 捡过了就直接忽略
        if (bookPicked) return;

        bookPicked = true;
        Debug.Log("打开’没有‘的书");
        gameObject.SetActive(false);             // 自己消失
        audioDefination.PlayAudioClip();         // 播捡书音效
        BookController.instance.ShowBookIcon();  // 把 UI 里的书本图标放出来

        // 捡到书 = 解锁"书"这个词条，并弹出 TextWords 提示
        DramaInputManager.UnlockWord("shu");
    }
}
