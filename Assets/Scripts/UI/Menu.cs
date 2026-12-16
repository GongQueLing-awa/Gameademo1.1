using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

public class Menu : MonoBehaviour
{
    public GameObject RestartButton;
   private void OnEnable()
   {
       EventSystem.current.SetSelectedGameObject(RestartButton);
   }

public void QuitGame()
{
    // 退出前把内存里的存档再写一遍硬盘，下次启动点“继续”就能接着玩
    if (DataManager.instance != null)
    {
        DataManager.instance.WriteToFile();
    }

    Debug.Log("退出游戏");
    Application.Quit();
}


}
