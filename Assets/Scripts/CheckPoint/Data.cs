using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Data 
{
    public string sceneToSave;

    public Dictionary<string, Vector3> characterPosDict = new Dictionary<string, Vector3>();

    // 血量、能量这类单个数字的存档，key 用 “ID + 名字” 区分
    public Dictionary<string, float> floatSaveData = new Dictionary<string, float>();

    // 各种开关：敌人唤醒/死亡、Boss 战、书籍拾取、按钮/词条显隐
    public Dictionary<string, bool> boolSaveData = new Dictionary<string, bool>();

    // 玩家填错的文字，key 是 “页面/按钮名”
    public Dictionary<string, string> textSaveData = new Dictionary<string, string>();

    // 已解锁的技能名
    public List<string> skillList = new List<string>();

    public void SaveGameScene(GameSceneSO savedScene)
    {
        sceneToSave =JsonUtility.ToJson(savedScene);
        Debug.Log(sceneToSave);
    }
    public GameSceneSO GetSavedScene()
    {
        var newScene=ScriptableObject.CreateInstance<GameSceneSO>();
        JsonUtility.FromJsonOverwrite(sceneToSave,newScene);
        return newScene;
    }

    // 读一个开关；没存过就当 false，省得每个地方都写 ContainsKey
    public bool GetBool(string key)
    {
        if (boolSaveData.ContainsKey(key)) return boolSaveData[key];
        return false;
    }

    // 给场景里的物体生成存档钥匙：
    // 有 DataDefination 就用它的 ID，没有就用“场景名/物体名”
    public static string GetObjectKey(MonoBehaviour behaviour)
    {
        DataDefination def = behaviour.GetComponentInParent<DataDefination>();

        if (def != null && !string.IsNullOrEmpty(def.ID)) return def.ID;

        return behaviour.gameObject.scene.name + "/" + behaviour.gameObject.name;
    }
}
