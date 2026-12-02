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
    Debug.Log("退出游戏");
    Application.Quit();
}


}
