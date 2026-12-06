using UnityEngine;

// 挂在子物体 ShieldAnimation 上：
// 在护盾的圆形范围里找敌人，根据敌人在玩家左边还是右边，把 hit 动画镜像到正确方向，然后播放
public class ShieldHitAnimation : MonoBehaviour
{
    // 敌人所在的图层名字（小怪、Boss、子弹都在 Enemy 层）
    private const string k_enemyLayerName = "Enemy";

    // 动画机里的 Trigger 和状态名字
    private const string k_hurtParam = "hurt";
    private const string k_hitStateName = "DefendHit";

    [Tooltip("两次受击动画之间至少隔多少秒，防止敌人一直贴着时每帧都重复播")]
    public float hitGap = 1f;

    private Animator shieldAnim;
    private SpriteRenderer shieldSprite;

    // 护盾上的圆形触发器，只拿来当"检测范围"，运行时会把它关掉
    private CircleCollider2D shieldArea;

    private PlayerController player;
    private int enemyLayerMask;

    // 下一次允许播放 hit 的时间
    private float nextHitTime;

    // 这一次 hit 是从左边还是右边来的
    private bool hitFromLeft;

    private void Awake()
    {
        // 这几个都在自己身上或者父物体上，不用手动拖
        shieldAnim = GetComponent<Animator>();
        shieldSprite = GetComponent<SpriteRenderer>();
        shieldArea = GetComponent<CircleCollider2D>();
        player = GetComponentInParent<PlayerController>();
        enemyLayerMask = LayerMask.GetMask(k_enemyLayerName);

        // 把护盾的触发器关掉。
        // 因为玩家身上已经有 Rigidbody，护盾的触发器会被算进玩家的复合碰撞体，
        // 进而被玩家自己的 Attack 当成攻击判定，导致"举盾隔空打人"。
        // 下面改用 Physics2D.OverlapCircle 自己查，不影响玩家正常攻击。
        if (shieldArea != null)
        {
            shieldArea.enabled = false;
        }
        else
        {
            Debug.LogWarning("ShieldAnimation 上没有 CircleCollider2D，护盾检测不到敌人", this);
        }
    }

    private void Update()
    {
        CheckShieldHit();
        UpdateHitFacing();
    }

    private void CheckShieldHit()
    {
        // 没在防御 / 没拿到检测范围 / 还在冷却 → 不查
        if (player == null || !player.isDefend || shieldArea == null)
        {
            return;
        }

        if (Time.time < nextHitTime)
        {
            return;
        }

        // 把圆形触发器的局部圆心和半径换算成世界坐标
        Vector2 center = shieldArea.transform.TransformPoint(shieldArea.offset);
        float radius = shieldArea.radius * Mathf.Abs(shieldArea.transform.lossyScale.x);

        // 在护盾圆圈里找 Enemy 层的碰撞体
        Collider2D hit = Physics2D.OverlapCircle(center, radius, enemyLayerMask);

        if (hit == null)
        {
            return;
        }

        nextHitTime = Time.time + hitGap;
        PlayHit(hit.transform.position);
    }

    private void UpdateHitFacing()
    {
        // 只在 DefendHit 动画播放期间，持续保持已经选好的朝向。
        // 这样玩家在动画中途转身，护盾也不会跟着翻面。
        bool playingHit = shieldAnim.GetCurrentAnimatorStateInfo(0).IsName(k_hitStateName)
            || shieldAnim.GetNextAnimatorStateInfo(0).IsName(k_hitStateName);

        if (!playingHit)
        {
            // 没播 hit 时，恢复成跟着玩家朝向走
            shieldSprite.flipX = false;
            return;
        }

        ApplyHitFacing(hitFromLeft);
    }

    private void PlayHit(Vector3 attackerPos)
    {
        // 攻击在玩家的左边还是右边
        hitFromLeft = attackerPos.x < player.transform.position.x;

        ApplyHitFacing(hitFromLeft);

        // 每次只选一次方向，然后整段 hit 动画都保持这个朝向
        shieldAnim.SetTrigger(k_hurtParam);
    }

    private void ApplyHitFacing(bool fromLeft)
    {
        // hit 动画默认朝左。
        // 但 ShieldAnimation 是玩家的子物体，玩家朝右时会被父物体的缩放整体镜像成朝右，
        // 所以要先算出"不翻转时实际朝哪边"，再决定要不要用 flipX 翻过来。
        bool playerFacesRight = player.transform.localScale.x > 0f;
        bool rawFacesLeft = playerFacesRight;

        shieldSprite.flipX = fromLeft != rawFacesLeft;
    }
}
