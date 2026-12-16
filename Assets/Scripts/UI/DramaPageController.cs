using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MyGame.UI
{
    /// <summary>
    /// 剧情翻页控制器：挂在 DramaPages 物体上。
    /// 点 Left / Right 按钮切换 Dramapage1~8 和对应的 Text 1~8。
    /// </summary>
    public class DramaPageController : MonoBehaviour
    {
        // 剧情一共 8 页
        private const int pageCount = 8;

        // 结局模式下多出第 9 页（显示 TextBE1 / TextBE2）
        private const int endingPageCount = 9;

        [Tooltip("上一页按钮，留空会自动找子物体 Left")]
        [SerializeField] private Button leftButton;

        [Tooltip("下一页按钮，留空会自动找子物体 Right")]
        [SerializeField] private Button rightButton;

        // 每一页对应的图片和文字组（数组下标 0 就是第 1 页）
        private GameObject[] pages = new GameObject[pageCount];
        private GameObject[] textGroups = new GameObject[pageCount];

        // 结局模式第 9 页显示的文本（TextOfficials 下的 TextBE1 / TextBE2）
        private GameObject[] endingTexts;

        // 当前是不是结局结算模式
        public bool IsEndingMode { get; private set; }

        // 当前是第几页，0 表示第 1 页
        private int currentPage = 0;

        // 翻页事件：翻到某一页时通知外面（参数是页码，0 基）
        public event Action<int> pageChanged;

        // 外部判断"能不能翻到目标页"：返回 false 就不翻。
        // 教程对白用它实现"这一页的对白没看完不许翻页"
        public Func<int, bool> canGoToPage;

        // 翻页被拦下时通知外面（参数是当前页）
        public event Action<int> pageTurnBlocked;

        // 当前页码（0 基），只读给外面看
        public int CurrentPage => currentPage;

        // 最后一页的页码（结局模式是第 9 页 = 8），给结局界面判断"是不是翻到底了"
        public int LastPageIndex => MaxPageIndex;

        // 开新游戏：页码回到第 1 页，并退出结局模式。
        // 这里只改页码不立刻刷画面，等下次打开书，OnEnable 里的 ShowPage 会自己刷
        public static void ResetPageForNewGame()
        {
            DramaPageController controller = FindAnyObjectByType<DramaPageController>(FindObjectsInactive.Include);
            if (controller == null) return;

            controller.IsEndingMode = false;
            controller.currentPage = 0;
        }

        private void Awake()
        {
            FindPagesAndTexts();
            FindEndingTexts();
            FindButtons();
            MoveArrowsToFront();// 保险咱把箭头放到最后，保证能点到
        }

        // 进入结局结算：允许翻到第 9 页，翻页不再受教程限制
        public void BeginEndingMode()
        {
            IsEndingMode = true;
            ShowPage(0);
        }

        // 离开结局结算（回菜单/重启时），恢复成普通状态
        public void EndEndingMode()
        {
            IsEndingMode = false;

            if (endingTexts != null)
            {
                for (int i = 0; i < endingTexts.Length; i++)
                {
                    if (endingTexts[i] != null) endingTexts[i].SetActive(false);
                }
            }

            ShowPage(0);
        }

        private void OnEnable()
        {
            // 打开书本或切回剧情页签时，重新显示当前页
            AddButtonEvents();
            ShowPage(currentPage);
        }

        private void OnDisable()
        {
            RemoveButtonEvents();
        }

        // 按名字找到 8 页的图片和文字组
        private void FindPagesAndTexts()
        {
            Transform textRoot = transform.Find("TextOfficials");

            for (int i = 0; i < pageCount; i++)
            {
                Transform page = transform.Find("Dramapage" + (i + 1));
                Transform text = null;

                if (textRoot != null)
                {
                    text = textRoot.Find("Text " + (i + 1));
                }

                if (page == null || text == null)
                {
                    Debug.LogError("第 " + (i + 1) + " 页没找到 Dramapage 或 Text，请检查名字");
                    continue;
                }

                pages[i] = page.gameObject;
                textGroups[i] = text.gameObject;
            }
        }

        // 没在 Inspector 里拖按钮时，自动按名字找 Left 和 Right
        private void FindButtons()
        {
            if (leftButton == null)
            {
                Transform left = transform.Find("Left");
                if (left != null) leftButton = left.GetComponent<Button>();
            }

            if (rightButton == null)
            {
                Transform right = transform.Find("Right");
                if (right != null) rightButton = right.GetComponent<Button>();
            }
        }

        // 找第 9 页的文本：TextOfficials 下名字以 TextBE 开头的物体
        private void FindEndingTexts()
        {
            Transform textRoot = transform.Find("TextOfficials");
            if (textRoot == null) return;

            List<GameObject> result = new List<GameObject>();

            for (int i = 0; i < textRoot.childCount; i++)
            {
                Transform child = textRoot.GetChild(i);

                if (child.name.StartsWith("TextBE"))
                {
                    result.Add(child.gameObject);
                }
            }

            endingTexts = result.ToArray();
        }

        // 页面图片比箭头大，会挡住点击，所以把箭头放到最后，保证能点到
        private void MoveArrowsToFront()
        {
            if (leftButton != null)
            {
                leftButton.transform.SetAsLastSibling();
            }

            if (rightButton != null)
            {
                rightButton.transform.SetAsLastSibling();
            }
        }

        private void AddButtonEvents()
        {
            if (leftButton != null)
            {
                leftButton.onClick.AddListener(ShowPreviousPage);
            }

            if (rightButton != null)
            {
                rightButton.onClick.AddListener(ShowNextPage);
            }
        }

        private void RemoveButtonEvents()
        {
            if (leftButton != null)
            {
                leftButton.onClick.RemoveListener(ShowPreviousPage);
            }

            if (rightButton != null)
            {
                rightButton.onClick.RemoveListener(ShowNextPage);
            }
        }

        private void ShowPreviousPage()
        {
            int target = Mathf.Clamp(currentPage - 1, 0, MaxPageIndex);
            if (!CanGoToPage(target)) return;
            ShowPage(target);
        }

        private void ShowNextPage()
        {
            int target = Mathf.Clamp(currentPage + 1, 0, MaxPageIndex);
            if (!CanGoToPage(target)) return;
            ShowPage(target);
        }

        // 结局模式可以翻到第 9 页，平时最多到第 8 页
        private int MaxPageIndex => IsEndingMode ? endingPageCount - 1 : pageCount - 1;

        // 询问外部能不能翻页；被拦下就广播一下，让教程播提示
        private bool CanGoToPage(int targetPage)
        {
            // 结局结算时不再受教程的翻页限制
            if (IsEndingMode) return true;

            if (canGoToPage != null && !canGoToPage(targetPage))
            {
                pageTurnBlocked?.Invoke(currentPage);
                return false;
            }
            return true;
        }

        // 只显示指定页的图片和文字，其他页全部隐藏
        private void ShowPage(int pageIndex)
        {
            currentPage = Mathf.Clamp(pageIndex, 0, MaxPageIndex);

            for (int i = 0; i < pageCount; i++)
            {
                bool isCurrent = (i == currentPage);

                if (pages[i] != null)
                {
                    bool showImage = isCurrent;

                    // 结局模式：只有带 BE 装饰的页才显示整页图片，其余页面只保留文字
                    if (IsEndingMode && isCurrent && !HasBEDecoration(i))
                    {
                        showImage = false;
                    }

                    pages[i].SetActive(showImage);

                    // BE 装饰平时关着，结局显示这一页时才打开
                    SetBEDecoration(i, IsEndingMode && showImage);
                }

                if (textGroups[i] != null) textGroups[i].SetActive(isCurrent);
            }

            // 结局模式第 9 页：显示 TextBE1 / TextBE2
            bool isEndingTextPage = IsEndingMode && currentPage == pageCount;

            if (endingTexts != null)
            {
                for (int i = 0; i < endingTexts.Length; i++)
                {
                    if (endingTexts[i] != null) endingTexts[i].SetActive(isEndingTextPage);
                }
            }

            // 第 1 页不能往左翻，最后一页不能往右翻
            if (leftButton != null) leftButton.interactable = (currentPage > 0);
            if (rightButton != null) rightButton.interactable = (currentPage < MaxPageIndex);

            // 通知外面：现在翻到第 currentPage 页了
            pageChanged?.Invoke(currentPage);
        }

        // 这一页下面有没有 BE 装饰子物体
        private bool HasBEDecoration(int index)
        {
            if (pages[index] == null) return false;

            foreach (Transform child in pages[index].transform)
            {
                if (child.name.StartsWith("BE")) return true;
            }

            return false;
        }

        // 打开 / 关闭某一页的 BE 装饰子物体
        private void SetBEDecoration(int index, bool isOn)
        {
            if (pages[index] == null) return;

            foreach (Transform child in pages[index].transform)
            {
                if (child.name.StartsWith("BE"))
                {
                    child.gameObject.SetActive(isOn);
                }
            }
        }
    }
}
