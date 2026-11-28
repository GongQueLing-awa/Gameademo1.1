using UnityEngine;


public class ShootController : MonoBehaviour
{

    private EnemyController enemyController;
    private PlayerController playerScript; // 玩家身上的脚本，用它来判断玩家死没死

    [Header("发射设置")]
    public Transform shootOrigin; // 拖拽子物体 shootClone 到这里
    public float moveSpeed = 5f;  
    private bool alreadyHit;
    public Animator anim;
    private Vector3 direction;

   [Header("活动范围设置 (X轴和Y轴的最大最小值)")]
    public float minX=-45f ;     
    public float maxX=45f  ;      
    public float minY=-5f ;      
    public float maxY=5f;       

    [Header("引用")]
    public Transform player;      

    private bool isRunning = false; 

    // 判断玩家是不是已经死了
    // 返回 true 就表示玩家死了，敌人应该停手
    public bool PlayerIsDead()
    {
        if (player == null) return false;

        // 第一次调用时去玩家身上拿 PlayerController 脚本
        if (playerScript == null)
        {
            playerScript = player.GetComponent<PlayerController>();
        }

        // 没有这个脚本就当玩家还活着，避免报错
        if (playerScript == null) return false;

        return playerScript.isDead;
    }

   void Awake()
    {
        enemyController = GetComponent<EnemyController>();
        
        // 如果 Inspector 中没有分配 player，尝试自动查找
        if (player == null)
        {
            GameObject playerObj = GameObject.Find("player");
            if (playerObj != null)
            {
                player = playerObj.transform;
            }
        }
    }
    
    public void ShootFire()
    {
        alreadyHit = false;

        // 玩家已经死了，敌人就不开枪了
        if (PlayerIsDead()) return;

        // 敌人自己已经死了，也不要再开枪
        // （防止死亡动画还没播完时，动画事件又让子弹跑出来）
        if (enemyController != null && enemyController.enemyAnimation.isDead) return;

        // 检查关键引用
        if (shootOrigin == null)
        {
            Debug.LogError($"[ShootController] 错误: {gameObject.name} 的 shootOrigin 未分配！");
            return;
        }
        
        if (player == null)
        {
            // 再次尝试查找，以防 Awake 时没找到
            GameObject playerObj = GameObject.Find("player");
            if (playerObj != null) player = playerObj.transform;
            
            if (player == null)
            {
                Debug.LogError($"[ShootController] 错误: 找不到名为 'player' 的物体！");
                return;
            }
        }

        // 查找枪口位置
        Transform muzzle = transform.Find("shoot");
        if (muzzle != null) 
        { 
            shootOrigin.position = muzzle.position;
        }
        else
        {
            Debug.LogWarning($"[ShootController] 警告: 在 {gameObject.name} 下找不到名为 'shoot' 的子物体！");
        }

        shootOrigin.localScale = new Vector3(transform.localScale.x > 0f ? -1f : 1f, Mathf.Abs(shootOrigin.localScale.y), Mathf.Abs(shootOrigin.localScale.z));
       
        shootOrigin.gameObject.SetActive(true);



      
        
        isRunning = true;
        direction = new Vector3(transform.localScale.x>0f?-1f:1f,0f,0f);
        int dir = transform.localScale.x > 0f ? -1 : 1;
    }

    void Update()
    {
        if (!isRunning) return;

        // 玩家死了，就把还在飞的子弹藏起来，别让它卡在半空中还能打人
        if (PlayerIsDead())
        {
            HideBullet();
            return;
        }

        Moveto();
        CheckRange();
    }

    // 让子弹停下来并藏起来
    // 物体被 SetActive(false) 后，它身上的碰撞体也会一起失效，玩家就碰不到了
    public void HideBullet()
    {
        isRunning = false;

        if (shootOrigin != null)
        {
            shootOrigin.gameObject.SetActive(false);
        }
    }

   
    void Moveto()
    {
       
        float moveX = direction.x * moveSpeed * Time.deltaTime;
        shootOrigin.position += new Vector3(moveX, 0, 0);
    }

    
    void CheckRange()
    {
        Vector3 currentPos = shootOrigin.position;

        
        if (currentPos.x < minX || currentPos.x > maxX ||
            currentPos.y < minY || currentPos.y > maxY)
        {
            HideBullet();
            ResetBulletToMuzzle();
        }
    }

    // 把藏起来的子弹挪回枪口，等下一次开枪时再用
    private void ResetBulletToMuzzle()
    {
        Transform muzzle = transform.Find("shoot");
        if (muzzle != null)
        {
            shootOrigin.position = muzzle.position;
        }
    }


    public void imTrying(Collider2D other)
    {
        if (alreadyHit) return;

        // 碰到玩家（玩家在 layer 7）
        if (other.gameObject.layer == 7)
        {
            alreadyHit = true;

            other.GetComponent<Character>()?.TakeDamage(GetComponent<Attack>());

            HideBullet();
            ResetBulletToMuzzle();
        }
    }
}