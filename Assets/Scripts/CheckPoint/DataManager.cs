using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class DataManager : MonoBehaviour
{
    public static DataManager instance;
    private List<ISaveable> saveabList = new List<ISaveable>();
    private Data saveData;

    // 正在读档：这段时间里新生成的对象要立刻把存档套到自己身上
    public bool isLoadingSave;
    
    [Header("事件监听")]
    public VoidEventSO saveDataEvent;
    public VoidEventSO loadDataEvent;
    private void Awake()
    {
        if (instance == null)
        {
            instance = this;
        }else{
            Destroy(gameObject);
           
        }
        saveData = new Data();
    }
    private void Update(){
       
        if(Keyboard.current.lKey.wasPressedThisFrame){
            Load();
        }
    }
    private void OnEnable()
    {
        saveDataEvent.OnEventRaised += Save;
       // loadDataEvent.OnEventRaised += Load;
    }
    private void OnDisable()
    {
        saveDataEvent.OnEventRaised -= Save;
       // loadDataEvent.OnEventRaised -= Load;
    }
    public void RegisterSaveData(ISaveable saveable)
    {
        if(!saveabList.Contains(saveable)){
            saveabList.Add(saveable);

            // 读档过程中新生成的对象（比如重新加载场景后的敌人、Boss）
            // 注册时立刻恢复一次，不然它们会一直是场景初始状态
            if (isLoadingSave){
                saveable.LoadData(saveData);
            }
        }
    }
    public void UnRegisterSaveData(ISaveable saveable)
    {
       
            saveabList.Remove(saveable);
        
    }
   public void Save(){
        // 先拷一份再遍历：存档过程中可能有人注册/注销，直接遍历原列表会报“集合被修改”
        List<ISaveable> copyList = new List<ISaveable>(saveabList);
        foreach(var saveable in copyList){
            saveable.GetSaveData(saveData);
        }
       
       foreach(var item in saveData.characterPosDict){
            Debug.Log(item.Key + " " + item.Value);
       }
   }

   public void Load(){
        // 同上：读档会切场景、藏玩家，随即触发 OnDisable 注销，原列表会被改动
        List<ISaveable> copyList = new List<ISaveable>(saveabList);
        foreach(var loadable in copyList){
            loadable.LoadData(saveData);
        }
   }

   // 场景加载完成后调用，结束“正在读档”状态
   public void FinishLoading(){
        isLoadingSave = false;
   }

   // 新的一局：把上一局的存档清空
   public void ClearSaveData(){
        saveData = new Data();
        isLoadingSave = false;
   }
}
