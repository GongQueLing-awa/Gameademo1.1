using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Events;
public class Character : MonoBehaviour
{
    [Header("事件监听")]
    public VoidEventSO newGameEventSO; 
    [Header("基本属性")]
    public float maxHealth;
    public float currentHealth;
    [Header("无敌属性")]
    public float wudiTime;
    private float wudiCounter;
    public bool wudiIf;
    [Header("受伤属性")]
    public UnityEvent<Transform> OnTakeDamage;
    public UnityEvent OnDie;
    [Header("受伤豁免")]
    [Tooltip("关闭后完全免疫伤害；默认开启，不影响 SmallEnemy / Player")]
    public bool canTakeDamage = true;

    [Header("受伤倍率")]
    [Tooltip("1 是正常挨打，0.25 就是只吃四分之一伤害（防御时玩家会把它改成 0.25）")]
    public float hurtRate = 1f;

    
    private void NewGame()
    {
        currentHealth = maxHealth;
        OnHealthChange?.Invoke(this);
    }
    private void OnEnable()
    {
        newGameEventSO.OnEventRaised += NewGame;
    }
    private void OnDisable()
    {
        newGameEventSO.OnEventRaised -= NewGame;
    }
    public UnityEvent<Character> OnHealthChange;
    private void Update()
    {
        if (wudiIf)
        {
            wudiCounter -= Time.deltaTime;
            



            //下面执行受伤

            if (wudiCounter <= 0)
            {
                wudiIf = false;
               
            }
        }
    }
    public void TakeDamage(Attack attacker)
    {
        // 外部可以临时关闭受伤（例如 Boss 开战前免伤）；默认开启，不影响其他角色
        if (!canTakeDamage)
        {
            return;
        }
        if (wudiIf)
        {
            return;
        }
        // 把攻击力乘上受伤倍率，防御时倍率是 0.25，就只掉四分之一的血
        float realHurt = attacker.damage * hurtRate;

        if (currentHealth - realHurt > 0)
        {
            currentHealth -= realHurt;
            
            Triggerwudi();
            
            //执行受伤
            OnTakeDamage?.Invoke(attacker.transform);
        }
        else
        {
            currentHealth = 0;
            //西内！！！
            OnDie?.Invoke();
        }


        OnHealthChange?.Invoke(this);

    }
    // 加血：一次加多少由调用方决定，但最多只能回到满血
    public void Heal(float amount)
    {
        currentHealth += amount;

        if (currentHealth > maxHealth)
        {
            currentHealth = maxHealth;
        }

        // 通知 UI 刷新血条，和受伤时走的是同一个事件
        OnHealthChange?.Invoke(this);
    }
    public void Triggerwudi()
    {
        if (!wudiIf)
        {
            wudiIf= true;
            wudiCounter = wudiTime;
        }
    }
}
