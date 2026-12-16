using System.Collections.Generic;
using UnityEngine;

// 敌人开枪控制器：管玩家引用、管开枪时机、管活着的子弹列表
public class ShootController : MonoBehaviour
{
    private EnemyController enemyScript;
    private PlayerController playerControl;  // 用来判断玩家死没死
    private Attack attackComp;              // ⭐ 敌人身上的 Attack 组件，子弹要用来扣血

    [Header("设置")]
    public GameObject bulletObj;    // ⭐ 拖子弹预制体到这里
    public float bulletSpeed = 5f;
    public Transform gunTip;        // 枪口位置，自动找Enemy身上的"shoot"子物体

    [Header("子弹活动范围 (超出就销毁)")]
    [Tooltip("留空会自动读取场景里 Tag 为 Bounds 的物体")]
    public float minX = -45f;
    public float maxX = 45f;
    public float minY = -5f;
    public float maxY = 5f;

    [Header("玩家引用")]
    public Transform player;

    // 记录所有还在飞的子弹，敌人死了要全部销毁
    private List<Bullet> aliveBullets = new List<Bullet>();

    private void Awake()
    {
        enemyScript = GetComponent<EnemyController>();

        // ⭐ 缓存敌人身上的 Attack 组件——子弹要用它扣血
        attackComp = GetComponent<Attack>();
        if (attackComp == null)
        {
            Debug.LogWarning($"{gameObject.name} 身上没挂 Attack 组件！子弹扣血会报错");
        }

        // 自动找枪口（Enemy身上的 shoot 子物体）
        if (gunTip == null) gunTip = transform.Find("shoot");

        // 试着找玩家
        if (player == null) FindPlayer();

        // ⭐ 自动从场景里的 Bounds 物体读地图范围
        ReadBoundsFromScene();
    }

    private void OnEnable()
    {
        SceneLoader loader = FindObjectOfType<SceneLoader>();
        if (loader != null && loader.unloadedSceneEvent != null)
        {
            loader.unloadedSceneEvent.OnSceneLoaded += SceneLoadedCallback;
        }
    }

    private void OnDisable()
    {
        SceneLoader loader = FindObjectOfType<SceneLoader>();
        if (loader != null && loader.unloadedSceneEvent != null)
        {
            loader.unloadedSceneEvent.OnSceneLoaded -= SceneLoadedCallback;
        }
    }

    private void SceneLoadedCallback()
    {
        FindPlayer();
        // 场景换了，Bounds物体也跟着变了，重新读一遍地图范围
        ReadBoundsFromScene();
    }

    // ⭐ 从场景里 Tag 为 Bounds 的物体读取地图范围
    // 原理：Bounds物体有个Collider2D（比如BoxCollider2D），它的 bounds 就是地图的长方体边界
    private void ReadBoundsFromScene()
    {
        GameObject boundsObj = GameObject.FindGameObjectWithTag("Bounds");
        if (boundsObj == null)
        {
            Debug.LogWarning($"{gameObject.name} 没找到 Bounds Tag，使用默认范围 minX={minX} maxX={maxX}");
            return;
        }

        Collider2D boundsCollider = boundsObj.GetComponent<Collider2D>();
        if (boundsCollider == null)
        {
            Debug.LogWarning($"{gameObject.name} 找到 Bounds 物体但上面没挂 Collider2D，使用默认范围");
            return;
        }

        // 从 Collider2D.bounds 读边界——这是Unity内置的，自动算好的长方体范围
        Bounds b = boundsCollider.bounds;
        minX = b.min.x;
        maxX = b.max.x;
        minY = b.min.y;
        maxY = b.max.y;
    }

    // 在整个场景里找叫"player"的物体
    private void FindPlayer()
    {
        GameObject p = GameObject.Find("player");
        if (p != null)
        {
            player = p.transform;
            playerControl = null;  // 清掉缓存，下次用到时重新GetComponent
        }
    }

    // EnemyController 会调这个来判断玩家死没死
    public bool PlayerIsDead()
    {
        if (player == null) return false;

        if (playerControl == null)
        {
            playerControl = player.GetComponent<PlayerController>();
        }
        if (playerControl == null) return false;

        return playerControl.isDead;
    }

    // EnemyDead() 会调这个——敌人死了，把飞在半空的子弹全部销毁
    public void HideBullet()
    {
        // 遍历列表，把所有还在飞的子弹Destroy掉
        for (int i = aliveBullets.Count - 1; i >= 0; i--)
        {
            if (aliveBullets[i] != null)
            {
                Destroy(aliveBullets[i].gameObject);
            }
        }
        aliveBullets.Clear();
    }

    // 子弹自己销毁前会调这个，告诉我们"我没了"
    public void RemoveBullet(Bullet b)
    {
        if (aliveBullets.Contains(b))
        {
            aliveBullets.Remove(b);
        }
    }

    // —— 这是动画事件调的开枪方法，EnemyFight.anim 里 1.33 秒时自动触发 ——
    public void ShootFire()
    {
        // 玩家死了就不开枪
        if (PlayerIsDead())
        {
            return;
        }

        // 敌人自己死了也不开枪
        if (enemyScript != null && enemyScript.enemyAnimation.isDead)
        {
            return;
        }

        // 没拖子弹预制体 = 不能开枪
        if (bulletObj == null)
        {
            Debug.LogError($"{gameObject.name} 没拖 bulletObj！");
            return;
        }

        // 决定子弹方向：敌人在 FacePlayer 里故意把 localScale.x 取反了
        // 面朝右时 localScale.x < 0 → dir=1（向右飞）
        // 面朝左时 localScale.x > 0 → dir=-1（向左飞）
        int dir = transform.localScale.x > 0f ? -1 : 1;

        // 枪口位置
        Vector3 startPos = gunTip != null ? gunTip.position : transform.position;

        // ⭐ Instantiate 一个全新的子弹实例
        GameObject newBullet = Instantiate(bulletObj, startPos, Quaternion.identity);

        // 给子弹传参数
        Bullet bullet = newBullet.GetComponent<Bullet>();
        if (bullet != null)
        {
            bullet.Setup(dir, bulletSpeed, minX, maxX, minY, maxY, this, attackComp);
            aliveBullets.Add(bullet);
        }
        else
        {
            Debug.LogWarning($"子弹预制体 {bulletObj.name} 上没挂 Bullet.cs！");
        }
    }
}
