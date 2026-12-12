using System.Collections;
using System.Collections.Generic;
using MyGame.UI;
using UnityEngine;

public class TeleportScript : MonoBehaviour,IInteractable
{
   public SceneLoadEventSO loadEventSO;
   public GameSceneSO sceneToGo;
   public Vector3 positionToGo;
   public void TriggerAction()
   {
       // Boss 死后所有传送都被结局锁住，改为播坏结局 1
       if (EndingManager.instance != null && EndingManager.instance.BlockTeleportIfBadEnding())
       {
           return;
       }

       //transform.position = positionToGo;
       Debug.Log("你给卢达哟！！！（一阵激烈的传送音效）" );
       loadEventSO.RaiseEvent(sceneToGo,positionToGo,true);

   }
}
