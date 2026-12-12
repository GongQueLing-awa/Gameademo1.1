using JetBrains.Annotations;
using UnityEngine;
using UnityEngine.Audio;
public class AudioManager : MonoBehaviour
{
    // 全局唯一，结局流程要直接叫停 BGM / 音效
    public static AudioManager instance;

    [Header("事件监听")]
    public PlayAudioEventSO BGMAudioEvent;
    public PlayAudioEventSO FxAudioEvent;

    public FloatEventSO volumeEventForBGM;
    public FloatEventSO volumeEventForFX;

    [Header("奇妙小组件")]
    public AudioSource BGMSource;
    public AudioSource FXSource;
    public AudioMixer mixer;
    

    // 用 Awake 订阅（早于所有 OnEnable）：
    // 保证场景里 playOnEnable 的 AudioDefination 抛事件时，这里已经在监听
    private void Awake()
    {
        instance = this;

        // 先减再加：关闭域重载时 SO 上可能残留上次的委托，避免重复订阅
        if (BGMAudioEvent != null)
        {
            BGMAudioEvent.OnEventRaised -= PlayBGM;
            BGMAudioEvent.OnEventRaised += PlayBGM;
        }

        if (FxAudioEvent != null)
        {
            FxAudioEvent.OnEventRaised -= PlayFX;
            FxAudioEvent.OnEventRaised += PlayFX;
        }

        if (volumeEventForFX != null)
        {
            volumeEventForFX.OnEventRaised -= SetFXVolume;
            volumeEventForFX.OnEventRaised += SetFXVolume;
        }
        if (volumeEventForBGM != null)
        {
            volumeEventForBGM.OnEventRaised -= SetBGMVolume;
            volumeEventForBGM.OnEventRaised += SetBGMVolume;
        }
    }

    // SO 是资产，不会随场景销毁：不退订就会一直握着已销毁的 AudioManager，形成僵尸订阅
    private void OnDestroy()
    {
        if (BGMAudioEvent != null)
        {
            BGMAudioEvent.OnEventRaised -= PlayBGM;
        }

        if (FxAudioEvent != null)
        {
            FxAudioEvent.OnEventRaised -= PlayFX;
        }

        if (volumeEventForFX != null)
        {
            volumeEventForFX.OnEventRaised -= SetFXVolume;
        }
        if (volumeEventForBGM != null)
        {
            volumeEventForBGM.OnEventRaised -= SetBGMVolume;
        }

        
    }

    // 播放 BGM：同一首正在播时不打断，换曲时切 clip 并保持循环
    private void PlayBGM(AudioClip audioClip)
    {
        if (audioClip == null || BGMSource == null)
        {
            return;
        }

        if (BGMSource.clip == audioClip && BGMSource.isPlaying)
        {
            return;
        }

        BGMSource.clip = audioClip;
        BGMSource.loop = true;
        BGMSource.Play();
    }

    // 播放 FX：一次性叠加，不打断其他音效
    private void PlayFX(AudioClip audioClip)
    {
        if (audioClip == null || FXSource == null)
        {
            return;
        }

        FXSource.PlayOneShot(audioClip);
    }

    // 立即停掉当前 BGM（结局在点击传送的瞬间调用）
    public void StopBGM()
    {
        if (BGMSource != null)
        {
            BGMSource.Stop();
        }
    }

    // 立即停掉所有正在播的 FX（开始显示大书时用来关地震音效）
    public void StopFX()
    {
        if (FXSource != null)
        {
            FXSource.Stop();
        }
    }

    // 设置音量：根据事件参数调整音效
    private void SetFXVolume(float amount)
    {
        if (mixer == null)
        {
            return;
        }

        mixer.SetFloat("FXVolume", amount*100-80);
    }


     private void SetBGMVolume(float amount)
    {
        if (mixer == null)
        {
            return;
        }

        mixer.SetFloat("BGMVolume", amount*100-80);
    }
}



   
