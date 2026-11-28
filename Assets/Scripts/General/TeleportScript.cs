using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class TeleportScript : MonoBehaviour,IInteractable
{
   public SceneLoadEventSO loadEventSO;
   public GameSceneSO sceneToGo;
   public Vector3 positionToGo;
   public void TriggerAction()
   {
       //transform.position = positionToGo;
       Debug.Log("你给卢达哟！！！（一阵激烈的传送音效）" );
       loadEventSO.RaiseEvent(sceneToGo,positionToGo,true);

   }
}
