using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;


public class UIManager : MonoBehaviour
{
    public PlayerStatBar playerStatBar;
    public PlayerStatBar bossStatBar;
    public PlayerStatBar powerStatBar;
    [Header("事件监听")]
    public CharacterEventSO healthEvent;
    public CharacterEventSO bossHealthEvent;
    public FloatEventSO powerEvent;
    [Header("Boss 战 UI")]
    public GameObject bookIcon;   // 右上角书本图标，开战后隐藏

    private void Awake()
    {
        // 未开战时隐藏 Boss 血条
        if (bossStatBar != null) bossStatBar.gameObject.SetActive(false);
    }

    private void OnEnable()
    {
        healthEvent.OnEventRaised+=OnHealthEvent;

        // Boss 用独立的 SO，避免和玩家血条互相串数据
        if (bossHealthEvent != null)
            bossHealthEvent.OnEventRaised += OnBossHealthEvent;

        // 飞行能量也用独立 SO，和血条一个套路
        if (powerEvent != null)
            powerEvent.OnEventRaised += OnPowerEvent;
    }

    private void OnDisable()
    {
        healthEvent.OnEventRaised -= OnHealthEvent;

        if (bossHealthEvent != null)
            bossHealthEvent.OnEventRaised -= OnBossHealthEvent;

        if (powerEvent != null)
            powerEvent.OnEventRaised -= OnPowerEvent;
    }

    private void OnHealthEvent(Character character)
    {
        if (playerStatBar == null || character == null) return;
        var persentage = character.currentHealth / character.maxHealth;
        playerStatBar.OnHealthChange(persentage);
    }

    // 玩家控制器广播出来的能量百分比，直接填到能量条上
    private void OnPowerEvent(float persentage)
    {
        if (powerStatBar == null) return;
        powerStatBar.OnHealthChange(persentage);
    }

    private void OnBossHealthEvent(Character character)
    {
        if (bossStatBar == null || character == null) return;
        var persentage = character.currentHealth / character.maxHealth;
        bossStatBar.OnHealthChange(persentage);

        // Boss 死亡：隐藏血条，恢复书本图标
        if (character.currentHealth <= 0)
        {
            bossStatBar.gameObject.SetActive(false);
            if (bookIcon != null) bookIcon.SetActive(true);
            return;
        }

        // 血量掉了 = 已经开战：显示血条，同时收起书本图标
        bool inFight = character.currentHealth < character.maxHealth;
        bossStatBar.gameObject.SetActive(inFight);
        if (inFight && bookIcon != null) bookIcon.SetActive(false);
    }
}
