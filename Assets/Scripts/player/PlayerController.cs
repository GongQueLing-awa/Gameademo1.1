using JetBrains.Annotations;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Scripting.APIUpdating;
using MyGame.UI;
using System;


public class PlayerController : MonoBehaviour
{
    public PlayerInputControl inputControl;
    public Vector2 inputDirection;
    public float speed;
    public float jumpForce;//More More Jump!
    public Rigidbody2D rb;
    public PhysicalCheck physicalCheck;
    public float hurtForce;
    public bool isHurt=false;
    public bool isDead;
    public AudioClip jumpAudio;
    public PlayAudioEventSO fxAudioEvent;

    [Header("飞行技能")]
    [Tooltip("飞行时每秒向上移动的速度")]
    public float flyUpSpeed = 3f;

    [Tooltip("飞行时左右移动速度的倍率，0.6 就是只有平时的 60%")]
    public float flyMoveSlow = 0.6f;

    [Tooltip("能量上限，100 格")]
    public float maxEnergy = 100f;

    [Tooltip("当前能量，开局满格")]
    public float energy = 100f;

    [Tooltip("每秒消耗或恢复多少格能量")]
    public float energyCostPerSecond = 10f;

    [Tooltip("子物体 FlyAnimation 上的 SpriteRenderer，拖进来")]
    public SpriteRenderer flySprite;

    [Tooltip("子物体 FlyAnimation 上的 Animator，拖进来")]
    public Animator flyAnimator;

    [Tooltip("能量变化的广播事件，把 PowerChangeSO 拖进来")]
    public FloatEventSO powerEvent;

    // 石碑解锁飞行后这里变 true，和攻击的 attackUnlocked 是同一个思路
    public static bool flyUnlocked = false;

    // 开局记下 Inspector 上勾的防御/加血初始值，开新游戏时照它还原
    private bool defendUnlockedStart;
    private bool addBloodUnlockedStart;

    [Header("防御技能")]
    [Tooltip("勾上就当作石碑已经解锁了防御，方便现在直接测试；不想解锁就取消勾选")]
    public bool defendUnlocked = false;

    [Tooltip("一次防御能坚持多少秒")]
    public float defendTime = 15f;

    [Tooltip("防御结束后，要等多少秒才能再次开启")]
    public float defendCoolDown = 5f;

    [Tooltip("子物体 ShieldAnimation 上的 Animator，拖进来")]
    public Animator shieldAnimator;

    // 当前是不是正在防御。子物体 ShieldAnimation 上的脚本也会读它
    public bool isDefend;

    [Header("加血技能")]
    [Tooltip("勾上就当作石碑已经解锁了加血，方便现在直接测试；不想解锁就取消勾选")]
    public bool addBloodUnlocked = false;

    [Tooltip("按一次 Q 回多少格血")]
    public float addBloodAmount = 30f;

    [Tooltip("加完血后要等多少秒才能再次按 Q")]
    public float addBloodCoolDown = 10f;

    [Tooltip("子物体 AddBloodAnimation 上的 Animator，拖进来")]
    public Animator addBloodAnimator;
    [Header("游戏结束监听")]
    public VoidEventSO loadDataEvent;
    public VoidEventSO backToMenuEvent;

    // 当前这一帧到底在不在飞
    private bool isFlying;

    // 上一帧的飞行状态，用来判断"要不要更新动画"
    private bool lastFlying;

    // 能量刚耗尽时锁一下，必须松开 W 再按才能重新飞，避免闪烁
    private bool flyLockedByEmpty;

    // 防御还剩多少秒
    private float defendCounter;

    // 冷却还剩多少秒，大于 0 时不能开盾
    private float coolDownCounter;

    // 加血冷却还剩多少秒，大于 0 时按 Q 没反应
    private float healCoolDownCounter;

    // 玩家自己的 Character，防御时用它来改受伤倍率
    private Character character;

    // 记录被禁用（切场景/隐藏玩家）之前是不是正在防御
    private bool wasDefending;

    // 标记"这一帧需要重置防御"，等 Animator 完全启用后再执行
    private bool needResetDefend;

    private CapsuleCollider2D coll;
   

    [Header("物理参数")]
    public PhysicsMaterial2D normal;
    public PhysicsMaterial2D wall;
    private void Awake()
    {
        physicalCheck = GetComponent<PhysicalCheck>();
        coll = GetComponent<CapsuleCollider2D>();
        character = GetComponent<Character>();
        inputControl = new PlayerInputControl();
        inputControl.Gameplay.Jump.started += Jump;
        inputControl.Gameplay.Defend.started += Defend;
        inputControl.Gameplay.AddBlood.started += AddBlood;

        // 开局把飞行图标和飞行动画都关掉
        if (flySprite != null)
        {
            flySprite.enabled = false;
        }

        if (flyAnimator != null)
        {
            flyAnimator.SetBool("isFlying", false);
        }

        // 开局也把护盾动画机设成"没在防御"
        if (shieldAnimator != null)
        {
            // 切场景时玩家会被隐藏，默认会把 Animator 重置到默认状态，
            // 导致盾牌停在防御动画的最后一帧。这个开关让 Animator 保留状态，
            // 重新显示后才能正常播完 DefendBreak。
            shieldAnimator.keepAnimatorStateOnDisable = true;
            shieldAnimator.SetBool("isDefend", false);
        }

        isDefend = false;

        // 把 Inspector 里的初始解锁状态记下来，后面开新游戏要用
        defendUnlockedStart = defendUnlocked;
        addBloodUnlockedStart = addBloodUnlocked;
    }

    // 开新游戏时由 SceneLoader 调用：技能回到初始状态，能量回满
    public void ResetSkillsForNewGame()
    {
        flyUnlocked = false;
        defendUnlocked = defendUnlockedStart;
        addBloodUnlocked = addBloodUnlockedStart;

        // 能量回满，并刷新能量条
        energy = maxEnergy;
        if (powerEvent != null)
        {
            powerEvent.RaiseEvent(energy / maxEnergy);
        }

        // 血量也回满：玩家在菜单里是隐藏的，收不到 NewGame 事件，这里补一次
        if (character != null)
        {
            character.ResetHealthForNewGame();
        }
    }

    private void OnEnable()
    {
        inputControl.Enable();

        // 切场景时玩家会先被隐藏再打开。
        // 如果隐藏前还在防御，重新打开后直接把防御重置掉：
        // 不再防御、伤害倍率恢复正常、冷却归零，并让收盾动画把盾收掉。
        if (wasDefending)
        {
            needResetDefend = true;
            wasDefending = false;
        }
        loadDataEvent.OnEventRaised += OnLoadDataEvent;
        backToMenuEvent.OnEventRaised += OnLoadDataEvent;
    }

   
    private void OnDisable()
    {
        wasDefending = isDefend;
        inputControl.Disable();
        loadDataEvent.OnEventRaised -= OnLoadDataEvent;
        backToMenuEvent.OnEventRaised -= OnLoadDataEvent;
    }

    
    private void OnDestroy()
    {
        // 退订并释放自己创建输入实例，避免残留订阅和原生资源
        if (inputControl == null)
        {
            return;
        }

        inputControl.Gameplay.Jump.started -= Jump;
        inputControl.Gameplay.Defend.started -= Defend;
        inputControl.Gameplay.AddBlood.started -= AddBlood;
        inputControl.Dispose();
    }

    private void OnLoadDataEvent()
    {
        isDead = false;

        // 死亡不只是一个 isDead：PlayerDead() 当时把移动输入也关掉了，
        // 光把 isDead 改回来，人是站起来了但按方向键没反应，看着就像"没活"
        inputControl.Gameplay.Enable();

        // 如果是在受伤动画里被打死的，isHurt 可能还挂着，顺便清掉
        isHurt = false;

        // 死亡瞬间残留的速度也清掉，避免一复活就往外滑
        rb.velocity = Vector2.zero;
    }

    //以下是角色移动与翻转
    private void Update()
    {
        // 切场景后等 Animator 启用完成，再重置防御
        if (needResetDefend)
        {
            needResetDefend = false;
            ResetDefend();
        }

        inputDirection = inputControl.Gameplay.Move.ReadValue<Vector2>();
        CheckFly();
        CheckDefend();
        CheckAddBlood();
        CheckState();

    }
   
private void FixedUpdate()
    {
        if (!isHurt/*&&attactController.isAttack!=true*/)   
        {
            Move();
        }
    }
    private void Move()
    {
        // 水平速度沿用原来的写法，飞行时再乘一个"变慢"的倍率
        float horizontal = inputDirection.x * speed * Time.deltaTime;

        if (isFlying)
        {
            // 飞行：水平方向变慢，垂直方向直接定成匀速向上
            rb.velocity = new Vector2(horizontal * flyMoveSlow, flyUpSpeed);
        }
        else
        {
            rb.velocity = new Vector2(horizontal, rb.velocity.y);
        }

        int faceDir = (int)transform.localScale.x;
        if (inputDirection.x > 0)
        {
            faceDir = 2;
        }
        if (inputDirection.x < 0)
        {
            faceDir = -2;
        }

        transform.localScale = new Vector3(faceDir, 2, 2);
    }
    private void Jump(InputAction.CallbackContext obj)
    {
        if (physicalCheck.isGround)
        {

            rb.AddForce(transform.up * jumpForce, ForceMode2D.Impulse);

            // 统一走 FX 事件通道，由 AudioManager 负责真正播放
            if (fxAudioEvent != null && jumpAudio != null)
            {
                fxAudioEvent.RaiseEvent(jumpAudio);
            }

        }
        
    }
    public void GetHurt(Transform attacker)
    {
        isHurt = true;
        rb.velocity = Vector2.zero;
        Vector2 dir = new Vector2((transform.position.x - attacker.position.x), 0);

        rb.AddForce(dir * hurtForce, ForceMode2D.Impulse);
    }
    public void PlayerDead()
    {
        isDead=true;

        // 死的时候如果还在防御，先把护盾收掉，免得盾一直挂在尸体上
        if (isDefend)
        {
            EndDefend();
        }

        inputControl.Gameplay.Disable();
    }
    private void CheckState()
    {
        coll.sharedMaterial = physicalCheck.isGround?normal:wall;
    }

    // 飞行和能量的核心逻辑，每帧在 Update 里跑一次
    private void CheckFly()
    {
        // W 键有没有按住。Input Actions 里 Fly 这个动作绑的就是 W
        bool wHeld = inputControl.Gameplay.Fly.IsPressed();

        // 松开 W 之后，才允许"能量耗尽后重新起飞"
        if (!wHeld)
        {
            flyLockedByEmpty = false;
        }

        // 能飞的条件：已解锁 + 没受伤 + 没死 + 没在书里打字 + 还有能量 + 不是刚耗尽的情况
        bool canFly = flyUnlocked && !isHurt && !isDead && !DramaInputManager.isTyping
            && energy > 0f && !flyLockedByEmpty;
        isFlying = wHeld && canFly;

        if (isFlying)
        {
            // 一边飞一边掉能量
            energy -= energyCostPerSecond * Time.deltaTime;

            // 能量见底：停飞，并且就算还按着 W 也不给飞，必须松开再按
            if (energy <= 0f)
            {
                energy = 0f;
                isFlying = false;
                flyLockedByEmpty = true;
            }
        }
        else if (energy < maxEnergy)
        {
            // 没在飞就按同样的速度回能量，回满就停
            energy += energyCostPerSecond * Time.deltaTime;

            if (energy > maxEnergy)
            {
                energy = maxEnergy;
            }
        }

        // 只有飞行状态真的变了，才去改动画，少做没用的重复设置
        if (isFlying != lastFlying)
        {
            lastFlying = isFlying;

            // 子物体 FlyAnimation 的图只在飞的时候显示
            if (flySprite != null)
            {
                flySprite.enabled = isFlying;
            }

            // FlyAnimation 上的 Animator，用 isFlying 参数切换飞行/待机
            if (flyAnimator != null)
            {
                flyAnimator.SetBool("isFlying", isFlying);
            }

            // 停飞时把向上的速度清掉，不然松开 W 还会惯性往上飘一下
            if (!isFlying)
            {
                rb.velocity = new Vector2(rb.velocity.x, 0f);
            }
        }

        // 把当前能量百分比广播出去，和血量条一样由 UI Manager 接收
        if (powerEvent != null)
        {
            powerEvent.RaiseEvent(energy / maxEnergy);
        }
    }

    // 按 S 键时进来：检查一堆条件，都满足了才开盾
    private void Defend(InputAction.CallbackContext obj)
    {
        // 没解锁 / 已经死了 / 正在受伤 / 已经在防御 / 冷却还没结束 → 都开不了
        if (!defendUnlocked || isDead || isHurt || isDefend || coolDownCounter > 0f)
        {
            return;
        }

        // 在书里打字的时候不响应技能键
        if (DramaInputManager.isTyping)
        {
            return;
        }

        isDefend = true;
        defendCounter = defendTime;

        // 防御期间所有伤害只吃四分之一
        if (character != null)
        {
            character.hurtRate = 0.25f;
        }

        // 让 ShieldAnimation 自己的动画机切进防御动画
        if (shieldAnimator != null)
        {
            shieldAnimator.SetBool("isDefend", true);
        }
    }

    // 每帧检查防御和冷却的倒计时
    private void CheckDefend()
    {
        if (isDefend)
        {
            defendCounter -= Time.deltaTime;

            // 15 秒到了就自动收盾
            if (defendCounter <= 0f)
            {
                EndDefend();
            }

            return;
        }

        // 没在防御时，冷却倒计时
        if (coolDownCounter > 0f)
        {
            coolDownCounter -= Time.deltaTime;
        }
    }

    // 结束防御：伤害倍率恢复，盾收起来，进入 5 秒冷却
    private void EndDefend()
    {
        isDefend = false;
        defendCounter = 0f;
        coolDownCounter = defendCoolDown;

        if (character != null)
        {
            character.hurtRate = 1f;
        }

        if (shieldAnimator != null)
        {
            shieldAnimator.SetBool("isDefend", false);
        }
    }

    // 切场景后强制把防御清干净：不防御、冷却归零、伤害倍率恢复
    private void ResetDefend()
    {
        isDefend = false;
        defendCounter = 0f;
        coolDownCounter = 0f;

        if (character != null)
        {
            character.hurtRate = 1f;
        }

        if (shieldAnimator != null)
        {
            shieldAnimator.SetBool("isDefend", false);
        }
    }

    // 按 Q 时进来：检查条件，都满足了才加血
    private void AddBlood(InputAction.CallbackContext obj)
    {
        // 没解锁 / 已经死了 / 冷却还没结束 → 都加不了
        if (!addBloodUnlocked || isDead || healCoolDownCounter > 0f)
        {
            return;
        }

        // 在书里打字的时候不响应技能键
        if (DramaInputManager.isTyping)
        {
            return;
        }

        // 立刻回血，Character 会顺便通知 UI 刷新血条
        if (character != null)
        {
            character.Heal(addBloodAmount);
        }

        // 触发 AddBloodAnimation 里的 addBlood 动画
        if (addBloodAnimator != null)
        {
            addBloodAnimator.SetTrigger("addBlood");
        }

        // 开始 10 秒冷却
        healCoolDownCounter = addBloodCoolDown;
    }

    // 每帧给加血冷却倒计时
    private void CheckAddBlood()
    {
        if (healCoolDownCounter > 0f)
        {
            healCoolDownCounter -= Time.deltaTime;
        }
    }

}
