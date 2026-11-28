using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BookTouch : MonoBehaviour, IInteractable
{
    public void TriggerAction()
    {
        Debug.Log("打开’没有‘的书");
    }
}