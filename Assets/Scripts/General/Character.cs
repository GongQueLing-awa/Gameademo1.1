using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Events;
public class Character : MonoBehaviour,ISaveable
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

    // 开新游戏：血量回满。
    // 玩家在菜单里是隐藏状态，收不到 NewGame 事件，所以留一个公开入口给 SceneLoader 调用
    public void ResetHealthForNewGame()
    {
        currentHealth = maxHealth;
        wudiIf = false;
        OnHealthChange?.Invoke(this);
    }
    private void OnEnable()
    {
        newGameEventSO.OnEventRaised += NewGame;
        ISaveable saveable = this;
        saveable.RegisterSaveData();
    }
    private void OnDisable()
    {
        newGameEventSO.OnEventRaised -= NewGame;
        ISaveable saveable = this;
        saveable.UnRegisterSaveData();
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

    public DataDefination GetDataID()
    {
        return GetComponent<DataDefination>();
    }

    public void GetSaveData(Data data)
    {
       DataDefination def = GetDataID();

       // 没有 DataDefination 的角色（比如洞穴里的观赏怪）不参与存档
       if(def == null) return;

       string id = def.ID;

       // 只有玩家身上才有 PlayerController，敌人身上没有；
       // 拿不到就说明不是玩家，不存能量
       PlayerController player = GetComponent<PlayerController>();

       if(data.characterPosDict.ContainsKey(id)){

           data.characterPosDict[id] = transform.position;
           data.floatSaveData[id+"Health"] = this.currentHealth;

           if(player != null){
               data.floatSaveData[id+"Energy"] = player.energy;
           }
       }else{
           data.characterPosDict.Add(id,transform.position);
           data.floatSaveData.Add(id+"Health",this.currentHealth);

           if(player != null){
               data.floatSaveData.Add(id+"Energy",player.energy);
           }
       }
    }

    public void LoadData(Data data)
    {
        DataDefination def = GetDataID();

        // 和存档一样：没有存档身份的角色直接跳过
        if(def == null) return;

        string id = def.ID;

        if(data.characterPosDict.ContainsKey(id)){
            transform.position = data.characterPosDict[id];
            this.currentHealth = data.floatSaveData[id+"Health"];
            OnHealthChange?.Invoke(this);

            // 能量也只还给玩家
            PlayerController player = GetComponent<PlayerController>();
            if(player != null){
                player.energy = data.floatSaveData[id+"Energy"];
            }
        }

    }
}
