using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Checkpoint : MonoBehaviour,IInteractable
{
    public bool isDone = false;
    public Animator animator;
    public void TriggerAction()
    {
        isDone = true;
        Debug.Log("触发检查点");
        isDone=false;
    }
}
