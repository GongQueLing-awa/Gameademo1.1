using UnityEngine;

/// <summary>
/// Boss动画脚本：只负责给Animator传参数
/// BossController管所有逻辑，这个只管动画
/// 挂在场景里名为Boss的物体根节点上（和BossController一起挂）
/// </summary>
public class BossAnimator : MonoBehaviour
{
    private Animator anim;

    private void Awake()
    {
        anim = GetComponent<Animator>();
    }

    // ================== Setter ==================

    public void SetBeginFight(bool v)    => anim.SetBool("beginFight", v);
    public void SetDead(bool v)          => anim.SetBool("isDead", v);
    public void SetGround(bool v)        => anim.SetBool("isGround", v);
    public void SetPlainAttack(bool v)   => anim.SetBool("plainAttack", v);
    public void SetAboveAttack(bool v)   => anim.SetBool("aboveAttack", v);
    public void SetJumpAttack(bool v)    => anim.SetBool("jumpAttack", v);

    /// <summary>
    /// 播放受击动画（Animator里hurt是Trigger参数）
    /// </summary>
    public void SetHurt()                => anim.SetTrigger("hurt");

    // ================== Getter ==================

    public bool GetPlainAttack()  => anim.GetBool("plainAttack");
    public bool GetAboveAttack()  => anim.GetBool("aboveAttack");
    public bool GetJumpAttack()   => anim.GetBool("jumpAttack");

    // ================== 状态查询 ==================

    /// <summary>
    /// 检查当前是不是在idle状态
    /// </summary>
    public bool IsInIdleState()
    {
        return anim.GetCurrentAnimatorStateInfo(0).IsName("idle");
    }

    /// <summary>
    /// 检查attack2/attackup/attack1动画有没有播完
    /// </summary>
    public bool IsAttackAnimFinished()
    {
        AnimatorStateInfo cur = anim.GetCurrentAnimatorStateInfo(0);
        bool isAttackState = cur.IsName("attack2") || cur.IsName("attackup") || cur.IsName("attack1");
        // 不在攻击状态了（说明已经转走了），或者在攻击状态里但已播完
        return !isAttackState || cur.normalizedTime >= 1f;
    }
}
