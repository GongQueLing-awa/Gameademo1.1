using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;
using UnityEngine.UI;

public class FadeCanvas : MonoBehaviour
{
    [Header("事件监听")]
    public FadeEventSO fadeEventSO;
    public Image fadeImage;
    private void OnEnable(){
        fadeEventSO.onEventRaised += OnFadeEvent;
    }
    private void OnDisable(){
        fadeEventSO.onEventRaised -= OnFadeEvent;
    }
    
   private void OnFadeEvent(Color target,float duration,bool fadeIn){
        fadeImage.DOBlendableColor(target, duration);
   }
}
