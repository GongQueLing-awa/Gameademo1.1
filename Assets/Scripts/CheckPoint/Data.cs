using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Data 
{
    // 存档所在场景的 GUID（场景资源的身份编号），以及它是菜单还是游戏场景。
    // 这里只记字符串和枚举，不记 GameSceneSO 对象本身，
    // 因为对象里那个 Addressables 加载凭证是没法写进文件、也没法复制出来的
    public string sceneGuid = "";
    public SceneType sceneType = SceneType.Menu;

    public Dictionary<string, Vector3> characterPosDict = new Dictionary<string, Vector3>();

    // 血量、能量这类单个数字的存档，key 用 “ID + 名字” 区分
    public Dictionary<string, float> floatSaveData = new Dictionary<string, float>();

    // 各种开关：敌人唤醒/死亡、Boss 战、书籍拾取、按钮/词条显隐
    public Dictionary<string, bool> boolSaveData = new Dictionary<string, bool>();

    // 玩家填错的文字，key 是 “页面/按钮名”
    public Dictionary<string, string> textSaveData = new Dictionary<string, string>();

    // 已解锁的技能名
    public List<string> skillList = new List<string>();

    // 存场景：只记 GUID 和类型
    public void SaveGameScene(string guid, SceneType type)
    {
        sceneGuid = guid;
        sceneType = type;
    }

    public string GetSavedSceneGuid()
    {
        return sceneGuid;
    }

    public SceneType GetSavedSceneType()
    {
        return sceneType;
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

// 真正写到硬盘上的“存盘文件”。
// JsonUtility 不支持 Dictionary，所以把每个字典拆成
// “键列表 + 值列表”两个平行列表，读回来时按下标一一配对还原
[System.Serializable]
public class SaveFile
{
    public string sceneGuid = "";
    public SceneType sceneType = SceneType.Menu;

    public List<string> posKeys = new List<string>();
    public List<Vector3> posValues = new List<Vector3>();

    public List<string> floatKeys = new List<string>();
    public List<float> floatValues = new List<float>();

    public List<string> boolKeys = new List<string>();
    public List<bool> boolValues = new List<bool>();

    public List<string> textKeys = new List<string>();
    public List<string> textValues = new List<string>();

    public List<string> skills = new List<string>();

    // 内存 -> 文件：把 Data 里的东西摊平装进来
    public void CopyFrom(Data data)
    {
        sceneGuid = data.sceneGuid;
        sceneType = data.sceneType;

        posKeys.Clear();
        posValues.Clear();
        foreach (var pair in data.characterPosDict)
        {
            posKeys.Add(pair.Key);
            posValues.Add(pair.Value);
        }

        floatKeys.Clear();
        floatValues.Clear();
        foreach (var pair in data.floatSaveData)
        {
            floatKeys.Add(pair.Key);
            floatValues.Add(pair.Value);
        }

        boolKeys.Clear();
        boolValues.Clear();
        foreach (var pair in data.boolSaveData)
        {
            boolKeys.Add(pair.Key);
            boolValues.Add(pair.Value);
        }

        textKeys.Clear();
        textValues.Clear();
        foreach (var pair in data.textSaveData)
        {
            textKeys.Add(pair.Key);
            textValues.Add(pair.Value);
        }

        skills.Clear();
        skills.AddRange(data.skillList);
    }

    // 文件 -> 内存：把摊平的内容按下标配回去
    public void CopyTo(Data data)
    {
        data.sceneGuid = sceneGuid;
        data.sceneType = sceneType;

        data.characterPosDict.Clear();
        for (int i = 0; i < posKeys.Count; i++)
        {
            data.characterPosDict[posKeys[i]] = posValues[i];
        }

        data.floatSaveData.Clear();
        for (int i = 0; i < floatKeys.Count; i++)
        {
            data.floatSaveData[floatKeys[i]] = floatValues[i];
        }

        data.boolSaveData.Clear();
        for (int i = 0; i < boolKeys.Count; i++)
        {
            data.boolSaveData[boolKeys[i]] = boolValues[i];
        }

        data.textSaveData.Clear();
        for (int i = 0; i < textKeys.Count; i++)
        {
            data.textSaveData[textKeys[i]] = textValues[i];
        }

        data.skillList.Clear();
        data.skillList.AddRange(skills);
    }
}
