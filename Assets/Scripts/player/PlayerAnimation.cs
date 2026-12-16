using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerAnimation : MonoBehaviour
{
    private Animator anim;
    private Rigidbody2D rb;
    private PhysicalCheck PhysicalCheck;
    private PlayerController playController;
    private void Awake()
    {
        anim= GetComponent<Animator>();
        rb= GetComponent<Rigidbody2D>();
        PhysicalCheck = GetComponent<PhysicalCheck>();
        playController= GetComponent<PlayerController>();
    }
    private void OnEnable()
    {
        // 切场景/复活时玩家会被先藏起来再显示，动画机会从头开始。
        // 先把死亡标记清掉，不然一显示出来又会把死亡动画再播一遍
        anim.SetBool("isDead", false);
    }
    void Update()
    {
        SetAnimation();
    }
    private void SetAnimation()
    {
        anim.SetFloat("velocityx", Mathf.Abs(rb.velocity.x));
        anim.SetFloat("velocityy", Mathf.Abs(rb.velocity.y));
        anim.SetBool("isGround", PhysicalCheck.isGround);
        anim.SetBool("isDead", playController.isDead);
    }
    public void PlayHurt()
    {
        Debug.Log($"🎬 PlayHurt 被调了！准备 SetTrigger Hurt", this);
        anim.SetTrigger("Hurt");
    }
}
