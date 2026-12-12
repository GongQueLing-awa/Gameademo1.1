using System;
using MyGame.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 好结局壁画上的两个填空：怪物__神（答案是"是"）、怪物____人类（答案是"创造"）。
/// 挂在 CavePaintingTrigger 上（和 CavePaintingInteractable 一起）。
/// 玩法和大书的输入一样：点空位 -> 弹出输入框 -> 回车判定。
/// 不同的是：判定成功后被输入的字本身变成青蓝色 269DA1，不显示隐藏词条；
/// 鼠标悬停也不会弹 tooltip（这里根本没有用 DramaInputButton）。
/// </summary>
public class PaintingInput : MonoBehaviour
{
    [Header("壁画上的两个文本（不拖就按名字自动找）")]
    [SerializeField] private TMP_Text firstText;   // "Text"：怪物__神
    [SerializeField] private TMP_Text secondText;  // "Text (1)"：怪物____人类

    [Header("答案")]
    [SerializeField] private string firstAnswer = "是";
    [SerializeField] private string secondAnswer = "创造";

    [Header("颜色")]
    [SerializeField] private Color successColor = new Color32(0x26, 0x9D, 0xA1, 0xFF);
    [SerializeField] private Color failColor = new Color32(0x84, 0x4A, 0x47, 0xFF);

    [Header("音效（走 SO，和大书判定成功同一个）")]
    [SerializeField] private PlayAudioEventSO fxAudioEvent;
    [SerializeField] private AudioClip correctSound;

    // 记录解锁情况（本局有效）。好结局的怪物台词靠它们显示"是 / 创造"。
    public static bool isShiSolved;
    public static bool isChuangzaoSolved;

    // 现在是不是在等玩家点壁画上的空位
    private bool isActive;

    private bool firstSolved;
    private bool secondSolved;

    // 两个空位的点击区域（按钮本身在 3D 物体下，没有 Canvas，靠 2D 碰撞体检测点击）
    private BoxCollider2D firstClickArea;
    private BoxCollider2D secondClickArea;

    // 从大书那边克隆出来的输入框
    private TMP_InputField inputBox;

    // 当前正在给哪个文本输入
    private TMP_Text currentText;
    private string currentAnswer;

    // 文本原始样子（带下划线），每次重新点击时恢复
    private string firstBase;
    private string secondBase;

    // 两个都填对后通知外面
    private Action onAllSolved;

    private void Awake()
    {
        if (firstText == null) firstText = FindText("Text");
        if (secondText == null) secondText = FindText("Text (1)");
    }

    private TMP_Text FindText(string childName)
    {
        Transform child = transform.Find(childName);
        if (child == null) return null;
        return child.GetComponent<TMP_Text>();
    }

    // 把壁画上的两个文本显示出来（它们在场景里默认是未激活的）
    public void ShowTexts()
    {
        // 动画（CaveIdle / CaveLightSucceed 等）里有 m_IsActive 轨道，每帧强制隐藏这两个文本，
        // 手动激活会被覆盖。点亮动画这时已经播完，直接关掉 Animator 再显示。
        Animator animator = GetComponent<Animator>();
        if (animator != null)
        {
            animator.enabled = false;
        }

        ShowText(firstText);
        ShowText(secondText);
    }

    private void ShowText(TMP_Text text)
    {
        if (text == null) return;

        text.gameObject.SetActive(true);

        // 文字和墙都在 z=0，往相机方向（z=-0.5）挪一点并提高排序，确保画在墙前面
        RectTransform rect = text.rectTransform;
        Vector3 position = rect.anchoredPosition3D;
        position.z = -0.5f;
        rect.anchoredPosition3D = position;

        MeshRenderer textRenderer = text.GetComponent<MeshRenderer>();
        if (textRenderer != null)
        {
            textRenderer.sortingOrder = 100;
        }

        Debug.Log($"[PaintingInput] 显示文本 {text.name}，位置 {text.transform.position}，渲染器 {textRenderer != null}", this);
    }

    // 开始让玩家填这两个空
    public void Begin(Action onSolved)
    {
        if (firstText == null || secondText == null)
        {
            Debug.LogWarning("PaintingInput 没找到壁画上的两个文本，跳过填空", this);
            onSolved?.Invoke();
            return;
        }

        ShowTexts();

        onAllSolved = onSolved;
        firstBase = firstText.text;
        secondBase = secondText.text;

        firstClickArea = AddClickArea(firstText);
        secondClickArea = AddClickArea(secondText);

        CreateInputBox();

        // 没有输入框就没法让玩家填，直接补上两个空继续剧情，避免卡死
        if (inputBox == null)
        {
            Debug.LogError("PaintingInput 没有可用的输入框，自动补上两个空继续", this);
            SolveBoth();
            return;
        }

        isActive = true;
        Debug.Log($"[PaintingInput] 开始填空，点击区：{firstClickArea != null} / {secondClickArea != null}", this);

        if (EventSystem.current == null)
        {
            Debug.LogWarning("PaintingInput：场景里没有 EventSystem，输入框收不到键盘", this);
        }

        if (Camera.main == null)
        {
            Debug.LogWarning("PaintingInput：找不到 MainCamera 标签的相机，点不到壁画", this);
        }
    }

    private void Update()
    {
        if (!isActive) return;
        if (inputBox != null && inputBox.gameObject.activeSelf) return;
        if (Mouse.current == null) return;

        // 鼠标左键点下去才处理
        if (!Mouse.current.leftButton.wasPressedThisFrame) return;

        Camera cam = Camera.main;
        if (cam == null) return;

        Vector2 screenPoint = Mouse.current.position.ReadValue();
        Vector2 worldPoint = cam.ScreenToWorldPoint(screenPoint);

        if (firstClickArea != null && firstClickArea.OverlapPoint(worldPoint))
        {
            Debug.Log("[PaintingInput] 点到第一个空（是）", this);
            OpenInput(firstText, firstAnswer, true);
        }
        else if (secondClickArea != null && secondClickArea.OverlapPoint(worldPoint))
        {
            Debug.Log("[PaintingInput] 点到第二个空（创造）", this);
            OpenInput(secondText, secondAnswer, false);
        }
    }

    // 给文本下面的按钮加一个 2D 点击区（这些按钮不在 Canvas 下，UI 点击是收不到的）
    private BoxCollider2D AddClickArea(TMP_Text text)
    {
        Button button = text.GetComponentInChildren<Button>(true);
        if (button == null) return null;

        BoxCollider2D area = button.GetComponent<BoxCollider2D>();
        if (area == null) area = button.gameObject.AddComponent<BoxCollider2D>();

        RectTransform rect = button.GetComponent<RectTransform>();
        if (rect != null)
        {
            Vector3 scale = rect.lossyScale;
            area.size = new Vector2(
                Mathf.Abs(rect.rect.width * scale.x),
                Mathf.Abs(rect.rect.height * scale.y));
        }
        else
        {
            // 这个按钮挂在普通 Transform 下，没有矩形尺寸，给一个差不多大的点击范围
            area.size = new Vector2(3f, 3f);
        }

        area.offset = Vector2.zero;

        // 只用它的位置来点，关掉 UI Button 避免以后加了 Canvas 时重复触发
        button.enabled = false;
        return area;
    }

    // 克隆大书里的输入框，摆在屏幕下方，样式和书里一致
    private void CreateInputBox()
    {
        DramaInputManager manager = FindAnyObjectByType<DramaInputManager>(FindObjectsInactive.Include);
        if (manager == null || manager.inputBox == null)
        {
            Debug.LogWarning("PaintingInput 找不到大书里的输入框，没法输入", this);
            return;
        }

        Canvas canvas = manager.inputBox.GetComponentInParent<Canvas>(true);
        if (canvas == null)
        {
            Debug.LogWarning("PaintingInput 找不到输入框所在的 Canvas", this);
            return;
        }

        inputBox = Instantiate(manager.inputBox, canvas.transform, false);
        inputBox.onSubmit.AddListener(Submit);

        RectTransform rect = inputBox.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, -220f);
        rect.localScale = Vector3.one;

        // 书里的输入框可能是隐藏状态克隆出来的，强制打开显示
        CanvasGroup group = inputBox.GetComponent<CanvasGroup>();
        if (group == null) group = inputBox.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 1f;
        group.interactable = true;
        group.blocksRaycasts = true;

        inputBox.gameObject.SetActive(false);
        rect.SetAsLastSibling();

        Debug.Log($"[PaintingInput] 输入框已创建，父物体：{canvas.name}", this);
    }

    // 点空位：恢复下划线原样，打开输入框
    private void OpenInput(TMP_Text text, string answer, bool isFirst)
    {
        if (inputBox == null) return;

        currentText = text;
        currentAnswer = answer;
        text.text = isFirst ? firstBase : secondBase;

        // 输入时先暂停，避免打字的时候角色还在动
        Time.timeScale = 0f;
        if (EndingManager.instance != null) EndingManager.instance.SetPlayerInput(false);

        inputBox.gameObject.SetActive(true);
        inputBox.text = "";
        inputBox.ActivateInputField();

        DramaInputManager.isTyping = true;

        Debug.Log($"[PaintingInput] 输入框打开，输入答案：{answer}", this);
    }

    // 两个都直接补上（输入框故障时用，只为了不卡死）
    private void SolveBoth()
    {
        firstText.text = FillBlank(firstBase, firstAnswer, successColor);
        secondText.text = FillBlank(secondBase, secondAnswer, successColor);
        isShiSolved = true;
        isChuangzaoSolved = true;

        Action callback = onAllSolved;
        onAllSolved = null;
        callback?.Invoke();
    }

    // 回车判定
    private void Submit(string input)
    {
        if (currentText == null) return;

        string answer = input.Trim();

        if (answer == currentAnswer)
        {
            // 成功：被输入的字变成青蓝色
            currentText.text = FillBlank(currentText.text, answer, successColor);

            if (fxAudioEvent != null && correctSound != null)
            {
                fxAudioEvent.RaiseEvent(correctSound);
            }

            if (currentText == firstText)
            {
                firstSolved = true;
                isShiSolved = true;
            }
            else
            {
                secondSolved = true;
                isChuangzaoSolved = true;
            }

            // 弹一次词条解锁提示（复用大书那套 TextWords）
            if (TabletLineManager.instance != null)
            {
                TabletLineManager.instance.ShowWordsTip(answer);
            }

            CloseInput();

            if (firstSolved && secondSolved)
            {
                isActive = false;

                if (inputBox != null)
                {
                    Destroy(inputBox.gameObject);
                    inputBox = null;
                }

                Action callback = onAllSolved;
                onAllSolved = null;
                callback?.Invoke();
            }

            return;
        }

        // 失败：把错的字用红色填进空位，下次点击会恢复成下划线重来
        currentText.text = FillBlank(currentText.text, answer, failColor);
        CloseInput();
    }

    private void CloseInput()
    {
        currentText = null;
        DramaInputManager.isTyping = false;

        if (inputBox != null)
        {
            inputBox.gameObject.SetActive(false);
        }

        // 输入框关掉后恢复行动，玩家可以继续走动
        Time.timeScale = 1f;
        if (EndingManager.instance != null) EndingManager.instance.SetPlayerInput(true);
    }

    // 把文本里的第一段连续下划线替换成带颜色的词
    private string FillBlank(string text, string word, Color color)
    {
        int start = text.IndexOf('_');
        if (start < 0) return word;

        int end = start;
        while (end < text.Length && text[end] == '_')
        {
            end++;
        }

        string hex = ColorUtility.ToHtmlStringRGB(color);
        return text.Substring(0, start) + $"<color=#{hex}>{word}</color>" + text.Substring(end);
    }
}
