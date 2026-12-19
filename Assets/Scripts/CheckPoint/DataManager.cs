using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

// 让 DataManager 的 Awake / OnEnable 排在其他脚本前面。
// 玩家、SceneLoader 等都在 OnEnable 里调用 DataManager.instance 注册自己，
// 如果 DataManager 的 Awake 还没跑，instance 就是 null，会直接空引用
[DefaultExecutionOrder(-1000)]
public class DataManager : MonoBehaviour
{
    public static DataManager instance;
    private List<ISaveable> saveabList = new List<ISaveable>();
    private Data saveData;

    // 存档文件放在 persistentDataPath 里，退出游戏、重启电脑都不会丢
    private string SaveFilePath
    {
        get { return Application.persistentDataPath + "/save.json"; }
    }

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

        // 开局先看一眼硬盘上有没有上次留下的存档，有就读回内存，
        // 这样菜单里的“继续”按钮一按就有东西可读
        LoadFromFile();
    }
    private void Update(){
       
        if(Keyboard.current.lKey.wasPressedThisFrame){
            Load();
        }
    }
    private void OnEnable()
    {
        saveDataEvent.OnEventRaised += Save;
        loadDataEvent.OnEventRaised += Load;
    }
    private void OnDisable()
    {
        saveDataEvent.OnEventRaised -= Save;
        loadDataEvent.OnEventRaised -= Load;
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

        // 收集完立刻写到硬盘，存档点按一次 E 就落一次盘
        WriteToFile();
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

   // 把内存里现有的存档原样写到硬盘。退出游戏时用它做双保险：
   // 存档点在最后一次按 E 的时候已经写过了，这里只是再确认一遍文件是最新的
   public void WriteToFile()
   {
        // 还没存过任何存档点（场景 GUID 是空的）就不写，免得写出一个空档案
        if (string.IsNullOrEmpty(saveData.sceneGuid)) return;

        SaveFile file = new SaveFile();
        file.CopyFrom(saveData);
        File.WriteAllText(SaveFilePath, JsonUtility.ToJson(file));
   }

   // 从硬盘读存档回内存；没有文件就什么都不做
   private void LoadFromFile()
   {
        if (!File.Exists(SaveFilePath)) return;

        SaveFile file = JsonUtility.FromJson<SaveFile>(File.ReadAllText(SaveFilePath));
        if (file == null) return;

        file.CopyTo(saveData);
   }

   // 关掉游戏窗口时也写一次盘（点 Quit 按钮退出和直接叉掉窗口都会走到这里）
   private void OnApplicationQuit()
   {
        WriteToFile();
   }

   // 新的一局：把上一局的存档清空，硬盘上的文件也删掉
   public void ClearSaveData(){
        saveData = new Data();
        isLoadingSave = false;

        if (File.Exists(SaveFilePath))
        {
            File.Delete(SaveFilePath);
        }
   }
}
