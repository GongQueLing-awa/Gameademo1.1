using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Events;

public class EnemyController : MonoBehaviour
{
    Rigidbody2D rb;
    public Transform playerTransform;
    public EnemyAnimation enemyAnimation;
    public bool coolover;
    public UnityEvent Shoot;
    [Header("基本参数")]
    public float normalSpeed;
    public float detectionRange = 8f;
    public float distanceNear = 3.5f;
    private float lastAttackTime = 0f;
    public float attackCooldown;
    ShootController shootScript; // 同一个敌人身上的开枪脚本

    private void Awake()
    {
        // 先把自己身上的组件缓存好，这个不管场景切不切都不会变
        enemyAnimation = GetComponent<EnemyAnimation>();
        rb = GetComponent<Rigidbody2D>();
        shootScript = GetComponent<ShootController>();

        // Awake时试着找一次玩家
        // 如果游戏是"没切换过场景直接在一个场景里玩"，这一次就够了
        TryFindPlayer();
    }

    // 订阅场景加载完成事件——场景切换时靠这个拿到玩家
    private void OnEnable()
    {
        SceneLoader loader = FindObjectOfType<SceneLoader>();
        if (loader != null && loader.loadEventSO != null)
        {
            loader.loadEventSO.OnSceneLoaded += HandleSceneLoaded;
        }
    }

    private void OnDisable()
    {
        SceneLoader loader = FindObjectOfType<SceneLoader>();
        if (loader != null && loader.loadEventSO != null)
        {
            loader.loadEventSO.OnSceneLoaded -= HandleSceneLoaded;
        }
    }

    // 场景加载完的回调——玩家已经SetActive(true)了，这时Find一定能找到
    private void HandleSceneLoaded()
    {
        TryFindPlayer();
    }

    // 专门负责找玩家的小函数
    private void TryFindPlayer()
    {
        GameObject playerObj = GameObject.Find("player");
        if (playerObj != null)
        {
            playerTransform = playerObj.transform;
        }
    }

    private void Update()
    {
        // 玩家正在传送时先不检测距离，不然会因为玩家还停在旧场景的坐标上被提前唤醒
        if (SceneLoader.isTeleporting) return;

        // 还没拿到玩家？那等事件吧，这帧先不动
        // （不会像之前那样逐帧Find了，只有收到场景加载完成事件才会再试）
        if (playerTransform == null) return;

        // 玩家死了，敌人就不再追人、不再攻击
        if (shootScript != null && shootScript.PlayerIsDead())
        {
            enemyAnimation.FinishNear();
            return;
        }

        float distance = Vector2.Distance(playerTransform.position, transform.position);
        if (distance < detectionRange && !enemyAnimation.isAwake)
        {
            enemyAnimation.PlayerNearMe();

        }
        if (enemyAnimation.isAwake)
        {

            float timeSinceLastAttack = Time.time - lastAttackTime;
            if (distance < distanceNear && timeSinceLastAttack > attackCooldown)
            {
                enemyAnimation.BeNear();
                lastAttackTime = Time.time;
                coolover = true;
            }
            else if (!enemyAnimation.isNear && !enemyAnimation.isDead/*&&timeSinceLastAttack<attackCooldown*/)//刚刚改了这里
            {
                MoveToPlayer();
            }
            if (timeSinceLastAttack < attackCooldown)
            {
                coolover = false;
            }


        }
    }
    public void EnemyDead()
    {
        enemyAnimation.BeDead();

        // 敌人一死，马上把飞在空中的子弹藏起来
        // 不然敌人的物体被关掉后子弹会停在半路，还留着碰撞体能碰到玩家
        if (shootScript != null)
        {
            shootScript.HideBullet();
        }

    }
    public void MoveToPlayer()
    {
        FacePlayer();
        Vector2 direction = (playerTransform.position - transform.position).normalized;
        transform.position = Vector2.MoveTowards(transform.position, playerTransform.position, normalSpeed * Time.deltaTime);
    }
    public void FacePlayer()
    {
        float testDistance = playerTransform.position.x - transform.position.x;
        int faceDir = (int)transform.localScale.x;//临时设立一个初始化变量，用来翻转角色
        if (testDistance > 0)
        {
            faceDir = 1;

        }
         if (testDistance < 0)
         {
            faceDir = -1;
         }

            transform.localScale = new Vector3(-faceDir, 1, 1);//应用这个翻转
        
    }
}
