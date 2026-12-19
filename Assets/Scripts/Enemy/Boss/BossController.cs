using MyGame.UI;
using UnityEngine;

// Boss 状态机 + 反应动画。挂在 Boss 根物体上。
// 全程用 transform.position（Boss 身体中心，pivot 已调正）。
// 攻击"播完"由动画事件通知：attack2 最后一帧调 OnPlainEnd，attackup 调 OnHeadEnd，attack1 调 OnJumpAtkEnd。
public class BossController : MonoBehaviour, ISaveable
{
    // ---- 组件（Awake 里自动找，不用手动拖）----
    private Animator anim;
    private Rigidbody2D rb;
    private Character hp;
    private Transform player;
    private PlayerController playerCtrl; // 用来判断玩家死没死
    private AttactController playerAtk;  // 玩家的攻击状态（是否正在挥砍）
    private Collider2D playerHitbox;     // 玩家攻击判定：只有它开着才算真的挥到了
    private CapsuleCollider2D bodyCol;   // 身体胶囊：始终是 Trigger，接触伤害走 Attack
    private BoxCollider2D feetCol;       // 脚底碰撞体：跳劈期间临时关闭，避免被小岛挡住
    private Attack bossAttack;           // Boss 的接触伤害数据
    private int playerBodyLayerMask;     // 玩家身体所在层的 bit，用于被动期碰撞排除

    // ---- 状态标记 ----
    // 这局里 Boss 有没有被真正打死过（结局判定用，重开/回档重新进场景会重置）
    public static bool hasDiedThisRun;

    private bool fighting;    // 是否已开战
    private bool dead;        // 是否死亡
    private bool busy;        // 是否正在播攻击动画（锁）
    private float busyTimer;  // busy 已经卡了多久，超时强制解锁防止动画事件没触发
    private int jumpPhase;    // 跳劈阶段：0空闲 1上升 2悬停攻击 3下落
    private float lastHp;     // 上一帧血量，用来检测"这次受击"

    // ---- 冷却倒计时（都是"还剩几秒"）----
    private float openCd;     // 开场保护
    private float atkCd;      // 平地/跳劈共用冷却
    private float headCd;     // 头顶冷却

    // 读档相关：刚恢复完血量的那一帧，不要把"血量变少"当成受击
    private bool justLoaded;
    private bool needShowBossBar;   // 读档恢复成开战后，等 Start 再补显示血条

    // 出场位置。回退存档点时如果存档里 Boss 还活着，就按这个位置把它刷回来
    private Vector3 spawnPos;

    // ---- 跳劈临时记录 ----
    private float groundY;    // 起跳点高度
    private float targetY;    // 起跳瞬间玩家的高度

    // ---- Inspector 数值字段 ----
    [Header("移动")]
    [SerializeField] float spd = 3.375f;        // 追击速度（原 4.5 的 0.75 倍）
    [SerializeField] float stopGap = 1f;        // 贴脸停止距离

    [Header("判定距离/高度")]
    [SerializeField] float atkRange = 3.5f;   // 平地攻击距离 = 小怪打枪距离 distanceNear
    [SerializeField] float overHeadX = 3.5f;  // 头顶攻击的水平范围（与平地一致，垂直距离才起决定作用）
    [SerializeField] float headOffset = 0f;   // dy = 玩家 y - Boss 根节点 y（两者脚底都在地面上，直接比较即可）
    [SerializeField] float upMin = 0.1f;      // 头顶攻击垂直下限：玩家离 Boss 0.1~7 之间都算头顶
    [SerializeField] float upMax = 7f;        // 头顶攻击垂直上限，超过就改放跳劈
    [SerializeField] float plainMax = 2f;     // 平地攻击高度上限
    [SerializeField] float jumpRange = 6f;    // 跳劈水平范围

    [Header("冷却(秒)")]
    [SerializeField] float openGap = 3f;    // 开场保护
    [SerializeField] float atkGap = 4.5f;   // 平地/跳劈共用
    [SerializeField] float headGap = 8f;    // 头顶

    [Header("跳劈")]
    [SerializeField] float jumpUpSpeed = 15f;      // 向上速度
    [SerializeField] float jumpFwdSpeed = 5f;      // 朝玩家的水平速度
    [SerializeField] float jumpApexOffset = 2f;    // 最高点在玩家 y 之上再抬高多少
    [SerializeField] float jumpKeepGap = 1f;       // 跳劈时与玩家至少保留的横向距离（格）

    [Header("音效")]
    public AudioDefination attackAudio;   // 攻击音效（平地 attack2 / 头顶 attackup）
    public AudioDefination hurtAudio;     // 受击音效
    public AudioDefination jumpAudio;     // 起跳音效

    [Header("地面检测")]
    [SerializeField] float groundDist = 0.3f;  // 脚下往下打射线的长度
    [SerializeField] LayerMask groundLayer;    // 地面层（选 Ground）

    void Awake()
    {
        anim = GetComponent<Animator>();
        rb = GetComponent<Rigidbody2D>();
        hp = GetComponent<Character>();
        // 初始朝向：取场景当前朝向的镜像。
        // 用 localScale 镜像而不是 SpriteRenderer.flipX，
        // 这样挂在 Boss 下面的子物体碰撞盒（HitBox）会跟着图片一起翻。
        Vector3 initScale = transform.localScale;
        initScale.x = -Mathf.Abs(initScale.x);
        transform.localScale = initScale;
        bodyCol = GetComponent<CapsuleCollider2D>();
        feetCol = GetComponent<BoxCollider2D>();
        bossAttack = GetComponent<Attack>();
        // 开战前：身体是 Trigger（玩家可穿过），Boss 不造成接触伤害，也不受普通碰撞伤害
        if (bodyCol != null) bodyCol.isTrigger = true;
        if (bossAttack != null) bossAttack.enabled = false;
        if (hp != null) hp.canTakeDamage = false;
        lastHp = hp.currentHealth;   // 记下初始血量，用来比对受击
        spawnPos = transform.position;   // 记下出场位置，回档复活时用

        TryFindPlayer();  // 试找一次玩家；场景切换后靠 OnSceneLoaded 再找
    }

    // 复用项目现成的"场景加载完成"通知（SmallEnemy 也这么干），不是自己造事件
    void OnEnable()
    {
        ISaveable saveable = this;
        saveable.RegisterSaveData();

        SceneLoader loader = FindObjectOfType<SceneLoader>();
        if (loader != null && loader.unloadedSceneEvent != null)
            loader.unloadedSceneEvent.OnSceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        ISaveable saveable = this;
        saveable.UnRegisterSaveData();

        SceneLoader loader = FindObjectOfType<SceneLoader>();
        if (loader != null && loader.unloadedSceneEvent != null)
            loader.unloadedSceneEvent.OnSceneLoaded -= OnSceneLoaded;
    }

    // 场景加载完（玩家已 SetActive）再找玩家
    void OnSceneLoaded()
    {
        TryFindPlayer();
    }

    // 找玩家，顺便缓存 PlayerController（判断死没死用）
    void TryFindPlayer()
    {
        GameObject p = GameObject.Find("player");
        if (p != null)
        {
            player = p.transform;
            playerCtrl = p.GetComponent<PlayerController>();
            // AttactController 挂在玩家的 AttackAnimation 子物体上，所以用 GetComponentInChildren
            playerAtk = p.GetComponentInChildren<AttactController>(true);
            // 攻击判定 Hitbox 也在 AttackAnimation 上，拿到它的碰撞体用于“是否真的挥到”判断
            AttackHitboxController hitboxCtrl = p.GetComponentInChildren<AttackHitboxController>(true);
            if (hitboxCtrl != null) playerHitbox = hitboxCtrl.hitbox;

            // 被动期：把玩家身体所在层从 Boss 胶囊的碰撞里排除，
            // 玩家身体碰到 Boss 完全不产生碰撞/触发回调（绝对无伤、可穿过）。
            // 玩家 J 的攻击判定在 AttackAnimation 子物体（层 0）上，不受这条排除影响。
            playerBodyLayerMask = 1 << p.layer;
            if (!fighting && bodyCol != null)
            {
                bodyCol.excludeLayers = bodyCol.excludeLayers.value | playerBodyLayerMask;
            }
        }
    }

    void Update()
    {
        if (dead) return;
        if (SceneLoader.isTeleporting) return;   // 传送时先不动，避免玩家还在旧坐标
        if (player == null) return;   // 还没找到玩家，这帧跳过
        if (hp == null) return;

        // 刚读档：先把 lastHp 对齐到恢复后的血量，避免被当成"受击"
        if (justLoaded)
        {
            lastHp = hp.currentHealth;
            justLoaded = false;
        }

        // 只有玩家“确实挥出了攻击判定”时 Boss 才能受伤：
        // isAttack 只代表按了键，真正有判定要看 Hitbox 碰撞体是否被动画打开。
        // 这样按下攻击键却没碰到 Boss，之后穿过身体也不会扣血/开战。
        bool hitboxOn = playerHitbox == null || playerHitbox.enabled;
        hp.canTakeDamage = playerAtk == null || (playerAtk.isAttack && hitboxOn);

        // 受击检测：血量比上一帧少 = 这次被打，立即播受击动画
        if (hp.currentHealth < lastHp)
        {
            // 直接强制在受击层播放，不等当前动画播完，避免排队延后
            anim.Play("hit", 1, 0f);
            if (hurtAudio != null) hurtAudio.PlayAudioClip();   // 受击音效
            CancelAttack();   // 打断正在播的攻击，避免 busy 卡死
            CancelJump();     // 跳劈被打断也要落地收尾，别卡在半空
        }
        lastHp = hp.currentHealth;

        // 开战：血量一掉就开战（最可靠）
        if (!fighting && hp.currentHealth < hp.maxHealth)
            StartFight();

        // 没开战就老实待机，不追不打
        if (!fighting) { Stop(); return; }

        // 玩家死了，Boss 就不再追、不再攻击
        if (playerCtrl != null && playerCtrl.isDead) { Stop(); return; }

        // 死亡：血量归零
        if (hp.currentHealth <= 0f)
        {
            Die();
            return;
        }

        // 三份冷却往下走
        if (openCd > 0) openCd -= Time.deltaTime;
        if (atkCd > 0) atkCd -= Time.deltaTime;
        if (headCd > 0) headCd -= Time.deltaTime;

        // 每帧把落地状态喂给 Animator
        // 跳劈期间强制视为“未落地”，否则 AnyState→jump 会被 isGround 反复触发，
        // 把 jump 动画一直重置到第 0 帧（看起来像卡住不动）
        anim.SetBool("isGround", jumpPhase == 0 && OnGround());

        // 跳劈流程优先推进
        if (jumpPhase != 0) { UpdateJump(); return; }

        // 正在播攻击动画，等动画事件 OnPlainEnd/OnHeadEnd 来解锁
        // 但如果动画事件没触发（比如用户忘了加），最多卡 6 秒强制解锁
        if (busy)
        {
            busyTimer += Time.deltaTime;
            if (busyTimer > 6f)
            {
                Debug.LogWarning("Boss busy timeout! Forcing unlock. Did you add animation events?", this);
                CancelAttack();
            }
            else return;
        }
        else busyTimer = 0f;

        // 算和玩家的相对位置（用真实坐标）
        float dx = player.position.x - transform.position.x;
        float adx = dx < 0 ? -dx : dx;
        float dy = player.position.y - (transform.position.y + headOffset);

        // 优先级判定，命中就 return，一帧只做一个动作
        if (openCd > 0) { Face(); Chase(); return; }                       // 开场只追
        if (atkCd > 0 || headCd > 0) { Stop(); return; }                   // 冷却原地不动
        if (dy > upMax && adx <= jumpRange) { StartJump(); return; }       // 跳劈
        if (adx <= overHeadX && dy >= upMin && dy <= upMax) { StartHead(); return; } // 头顶
        if (adx <= atkRange && dy < plainMax) { StartPlain(); return; }    // 平地

        // 都不满足就追；够近就停
        if (adx > stopGap) { Face(); Chase(); }
        else Stop();
    }

    // ===== 开战 / 死亡 =====
    void StartFight()
    {
        fighting = true;
        anim.SetBool("beginFight", true);  // 战斗总开关（作标记用）
        openCd = openGap;

        // 正式开战：解除对玩家身体层的排除，开启接触伤害（胶囊始终保持 Trigger）
        if (bodyCol != null)
            bodyCol.excludeLayers = bodyCol.excludeLayers.value & ~playerBodyLayerMask;
        if (bossAttack != null) bossAttack.enabled = true;
    }

    void Die()
    {
        dead = true;
        hasDiedThisRun = true;

        // 告诉结局管理器：Boss 死了，之后所有传送都要被坏结局拦下
        if (EndingManager.instance != null)
        {
            EndingManager.instance.NotifyBossKilled();
        }

        anim.SetBool("isDead", true);

        // 关掉所有碰撞体，让玩家能穿过尸体
        Collider2D[] cols = GetComponentsInChildren<Collider2D>();
        for (int i = 0; i < cols.Length; i++) cols[i].enabled = false;

        // 停住不再动
        rb.velocity = Vector2.zero;
        rb.simulated = false;
    }

    // 读档恢复成"已开战"：不播提示，只把状态补上
    void RestoreFight()
    {
        fighting = true;
        openCd = openGap;
        anim.SetBool("beginFight", true);

        if (bodyCol != null)
            bodyCol.excludeLayers = bodyCol.excludeLayers.value & ~playerBodyLayerMask;
        if (bossAttack != null) bossAttack.enabled = true;
        if (hp != null) hp.canTakeDamage = true;

        // 血条等 Start 里再补显示，避免被血量事件覆盖
        needShowBossBar = true;
    }

    // 读档恢复成"已死亡"：不通知结局，只保持死亡状态
    void RestoreDead()
    {
        dead = true;
        anim.SetBool("isDead", true);

        Collider2D[] cols = GetComponentsInChildren<Collider2D>();
        for (int i = 0; i < cols.Length; i++) cols[i].enabled = false;

        if (rb != null)
        {
            rb.velocity = Vector2.zero;
            rb.simulated = false;
        }
    }

    // 回退存档点用：存档里 Boss 还活着，但当前场景里它已经死了（同场景回档不会重载场景），
    // 就把它恢复成场景刚加载时的样子：站在出场位置、没开战、能被打
    void ReviveBoss()
    {
        dead = false;
        fighting = false;
        busy = false;
        busyTimer = 0;
        jumpPhase = 0;
        openCd = 0;
        atkCd = 0;
        headCd = 0;

        // 回到出场位置，物理重新打开
        transform.position = spawnPos;

        if (rb != null)
        {
            rb.velocity = Vector2.zero;
            rb.simulated = true;
        }

        // 死亡时把所有碰撞体关掉了，这里全部打开，再恢复成"开战前"的规则：
        // 身体是 Trigger、不造成接触伤害、也不吃普通伤害
        Collider2D[] cols = GetComponentsInChildren<Collider2D>();
        for (int i = 0; i < cols.Length; i++) cols[i].enabled = true;

        if (bodyCol != null) bodyCol.isTrigger = true;
        if (bossAttack != null) bossAttack.enabled = false;

        if (hp != null)
        {
            hp.canTakeDamage = false;
            hp.wudiIf = false;

            // 存档里血量可能是满的也可能是打到一半的，这里只在"血空了"时兜一下，
            // 具体数值交给 Character.LoadData 按存档还原
            if (hp.currentHealth <= 0f) hp.currentHealth = hp.maxHealth;

            lastHp = hp.currentHealth;
            hp.OnHealthChange?.Invoke(hp);
        }

        if (anim != null)
        {
            anim.SetBool("isDead", false);
            anim.SetBool("beginFight", false);
        }

        // 血条跟着收起来，等真正开战再显示
        needShowBossBar = false;
        UIManager ui = FindAnyObjectByType<UIManager>(FindObjectsInactive.Include);
        if (ui != null) ui.SetBossBarVisible(false);
    }

    void Start()
    {
        // 读档恢复成开战后，等所有 LoadData 跑完再统一显示血条
        if (needShowBossBar && !dead)
        {
            UIManager ui = FindAnyObjectByType<UIManager>(FindObjectsInactive.Include);
            if (ui != null) ui.SetBossBarVisible(true);
        }
    }

    public DataDefination GetDataID()
    {
        return GetComponentInParent<DataDefination>();
    }

    public void GetSaveData(Data data)
    {
        string key = Data.GetObjectKey(this);

        data.boolSaveData["bossFighting_" + key] = fighting;
        data.boolSaveData["bossDead_" + key] = dead;

        // 结局拦截用的"这局打死过 Boss"也跟着存档走
        data.boolSaveData["bossDiedThisRun"] = hasDiedThisRun;
    }

    public void LoadData(Data data)
    {
        string key = Data.GetObjectKey(this);

        bool deadSaved = data.GetBool("bossDead_" + key);
        bool fightingSaved = data.GetBool("bossFighting_" + key);

        hasDiedThisRun = data.GetBool("bossDiedThisRun");
        justLoaded = true;

        if (deadSaved)
        {
            RestoreDead();
        }
        else if (fightingSaved)
        {
            RestoreFight();
        }
        else if (dead)
        {
            // 存档里 Boss 还活着（存档点是在打死它之前存的），但现在这个 Boss 已经死了。
            // 同场景回退不会重载场景，所以手动把它刷回出场状态
            ReviveBoss();
        }
    }

    // ===== 平地攻击 / 头顶攻击 =====
    void StartPlain()
    {
        Face();   // 起手前面向玩家，避免从背后/反方向攻击
        if (attackAudio != null) attackAudio.PlayAudioClip();   // 攻击音效
        busy = true;
        anim.SetBool("plainAttack", true);
        Stop();
    }

    void StartHead()
    {
        Face();   // 起手前面向玩家，避免从背后/反方向攻击
        if (attackAudio != null) attackAudio.PlayAudioClip();   // 攻击音效
        busy = true;
        anim.SetBool("aboveAttack", true);
        Stop();
    }

    // 受击打断攻击时复位，防止 busy 卡死
    void CancelAttack()
    {
        busy = false;
        anim.SetBool("plainAttack", false);
        anim.SetBool("aboveAttack", false);
    }

    // 受击打断跳劈时，直接进入下落，让重力把 Boss 拉回地面，别卡在半空
    void CancelJump()
    {
        // 没在跳劈，或者已经在自然下落了，就不用管
        if (jumpPhase == 0 || jumpPhase == 3) return;
        jumpPhase = 3;                // 进入下落阶段
        rb.gravityScale = 1f;         // 恢复重力
        rb.velocity = Vector2.zero;   // 停住，交给重力往下落
    }

    // ===== 动画事件（Animator 的 Animation Event 调用，必须是 public）=====
    // attack2 的最后一帧调用：平地攻击播完
    public void OnPlainEnd()
    {
        busy = false;
        anim.SetBool("plainAttack", false);
        atkCd = atkGap;
    }

    // attackup 的最后一帧调用：头顶攻击播完
    public void OnHeadEnd()
    {
        busy = false;
        anim.SetBool("aboveAttack", false);
        headCd = headGap;
    }

    // attack1 的最后一帧调用：跳劈的悬空攻击播完，恢复重力开始下落
    public void OnJumpAtkEnd()
    {
        if (jumpPhase == 2)
        {
            jumpPhase = 3;
            rb.gravityScale = 1f;   // 恢复重力
        }
    }

    // ===== 跳劈 =====
    void StartJump()
    {
        jumpPhase = 1;
        anim.SetBool("jumpAttack", true);
        anim.Play("jump", 0, 0f);   // 上升阶段固定播 jump
        if (jumpAudio != null) jumpAudio.PlayAudioClip();   // 起跳音效
        groundY = transform.position.y;
        targetY = player.position.y + jumpApexOffset;   // 最高点要高过玩家，便于跳劈命中

        // 整个跳劈期间关掉脚底碰撞，穿过天空小岛；落地时再恢复。
        // 地面检测用的是独立射线，不受影响。
        if (feetCol != null) feetCol.enabled = false;

        float dir = player.position.x > transform.position.x ? 1f : -1f;
        rb.velocity = new Vector2(dir * jumpFwdSpeed, jumpUpSpeed);
        Face();
    }

    void UpdateJump()
    {
        if (jumpPhase == 1)  // 上升：到最高点就悬停
        {
            Face();   // 上升途中持续面朝玩家

            // 和玩家保留至少 jumpKeepGap 的横向距离，作为攻击空间
            float gap = Mathf.Abs(player.position.x - transform.position.x);
            if (gap > jumpKeepGap)
            {
                float dir = player.position.x > transform.position.x ? 1f : -1f;
                rb.velocity = new Vector2(dir * jumpFwdSpeed, rb.velocity.y);
            }
            else
            {
                rb.velocity = new Vector2(0f, rb.velocity.y);
            }

            if (rb.velocity.y <= 0f || transform.position.y >= targetY)
            {
                jumpPhase = 2;
                rb.gravityScale = 0f;      // 暂停重力，悬空打 attack1
                rb.velocity = Vector2.zero;
                Face();                    // 最高点再确认朝向
                anim.Play("attack1", 0, 0f);   // 到最高点立即播 attack1
            }
        }
        else if (jumpPhase == 3)  // 下落：回到起跳高度就落地
        {
            if (transform.position.y <= groundY + 0.1f)
            {
                // 先把位置拉回起跳高度，再恢复脚底碰撞体：
                // 这样碰撞体恢复的瞬间 Boss 正好在原落地位置，不会嵌进地面
                Vector3 pos = transform.position;
                pos.y = groundY;
                transform.position = pos;

                jumpPhase = 0;
                rb.velocity = Vector2.zero;
                rb.gravityScale = 1f;      // 确保重力复原
                if (feetCol != null) feetCol.enabled = true;
                anim.SetBool("jumpAttack", false);  // 复位，防止再触发跳
                atkCd = atkGap;            // 跳劈和平地共用冷却
            }
        }
        // jumpPhase==2（悬空打 attack1）时什么都不做，等动画事件 OnJumpAtkEnd
    }

    // ===== 移动 / 面向 / 停 =====
    void Chase()
    {
        anim.SetBool("isRun", true);
        Face();

        // 和 SmallEnemy 一样直接改位置，避免被地形接缝/台阶卡住导致“原地跑步”
        // 只推 x，y 仍然交给物理（重力、脚底碰撞、跳劈都不受影响）
        Vector2 pos = rb.position;
        pos.x = Mathf.MoveTowards(pos.x, player.position.x, spd * Time.deltaTime);
        rb.position = pos;
        rb.velocity = new Vector2(0f, rb.velocity.y);
    }

    void Stop()
    {
        anim.SetBool("isRun", false);
        rb.velocity = new Vector2(0f, rb.velocity.y);
    }

    void Face()
    {
        // 用整个物体的 localScale 做镜像：图片、子物体碰撞盒（HitBox）都会一起翻转。
        // 只改 SpriteRenderer.flipX 的话，子物体碰撞盒不会跟着翻，才会出现“偶尔方向对不上”。
        float dir = player.position.x < transform.position.x ? -1f : 1f;
        Vector3 s = transform.localScale;
        s.x = Mathf.Abs(s.x) * dir;
        transform.localScale = s;
    }

    // ===== 地面检测 =====
    bool OnGround()
    {
        Vector2 from = new Vector2(transform.position.x, transform.position.y - 0.5f);
        // 没在 Inspector 选 Ground 层时（value==0），用 -1 表示检测所有层，避免漏检
        int layer = groundLayer.value == 0 ? -1 : groundLayer.value;
        RaycastHit2D hit = Physics2D.Raycast(from, Vector2.down, groundDist, layer);
        return hit.collider != null;
    }
}
