using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class Checkpoint : MonoBehaviour, IInteractable
{
    [Header("广播")]
    public VoidEventSO saveDataEvent;
    
    [Header("存档点自己的东西")]
    public Animator animator;

    [Header("提示文字的显隐时间（和书里的词条提示一样）")]
    [Tooltip("完全显示后停留多少秒，然后开始淡出")]
    public float showTime = 2f;

    [Tooltip("淡入、淡出各花多少秒")]
    public float fadeTime = 0.3f;

    // 提示文字在常驻场景 ForeverScene 里，名字必须和这里完全一致
    private const string tipName = "TipsCheckPoint";

    // 找到的提示文字
    private TMP_Text tipText;

    // 正在播放的淡入淡出协程，重复按 E 时先把上一个停掉
    private Coroutine fadeCo;

    private void Awake()
    {
        // 存档点会被做成预制体放到各个场景，而提示文字在常驻场景 ForeverScene，
        // Inspector 里跨场景拖不了，所以按名字在所有已加载场景里找
        tipText = FindTipText(tipName);

        if (tipText == null)
        {
            Debug.LogWarning($"没找到 {tipName}（或它上面没有 TextMeshPro 文字），存档点提示不会显示", this);
            return;
        }

        // 开局先藏起来
        tipText.gameObject.SetActive(false);
    }

    public void TriggerAction()
    {
        animator.SetTrigger("check");
        Debug.Log("触发检查点");
        saveDataEvent.RaiseEvent();

        if (tipText == null) return;

        // 上一轮淡入淡出还没播完就再按 E：先停掉旧的，重新从头播
        if (fadeCo != null)
        {
            StopCoroutine(fadeCo);
        }

        fadeCo = StartCoroutine(FadeTipCo());
    }

    // 渐显 -> 停留 -> 渐隐
    // 协程就是一个能“暂停”的函数：yield return null 表示等下一帧再继续往下跑
    private IEnumerator FadeTipCo()
    {
        tipText.gameObject.SetActive(true);
        SetTipAlpha(0f);

        // 淡入：透明度从 0 慢慢加到 1
        float t = 0f;
        while (t < fadeTime)
        {
            t += Time.unscaledDeltaTime;
            SetTipAlpha(Mathf.Clamp01(t / fadeTime));
            yield return null;
        }

        SetTipAlpha(1f);

        // 停留一阵（用真实时间，游戏暂停时也能正常计时）
        yield return new WaitForSecondsRealtime(showTime);

        // 淡出：透明度从 1 慢慢减到 0
        t = 0f;
        while (t < fadeTime)
        {
            t += Time.unscaledDeltaTime;
            SetTipAlpha(1f - Mathf.Clamp01(t / fadeTime));
            yield return null;
        }

        SetTipAlpha(0f);
        tipText.gameObject.SetActive(false);

        fadeCo = null;
    }

    // 只改文字颜色的透明度，其他三个通道（红绿蓝）保持不变
    private void SetTipAlpha(float a)
    {
        Color c = tipText.color;
        c.a = a;
        tipText.color = c;
    }

    // 在所有已加载场景里按名字找物体，再取它（或它子物体）上的文字
    // true = 连未激活的物体也一起找
    private TMP_Text FindTipText(string objectName)
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded) continue;

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                {
                    if (child.name != objectName) continue;
                    return child.GetComponentInChildren<TMP_Text>(true);
                }
            }
        }

        return null;
    }
}
