using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class HuishanSalesSummaryWindow : MonoBehaviour
{
    [SerializeField] private HuishanModalMotion motion;
    [SerializeField] private GameObject card;
    [SerializeField] private TMP_Text heading;
    [SerializeField] private TMP_Text date;
    [SerializeField] private TMP_Text period;
    [SerializeField] private TMP_Text sold;
    [SerializeField] private TMP_Text revenue;
    [SerializeField] private TMP_Text dayTotal;
    [SerializeField] private TMP_Text balance;
    [SerializeField] private TMP_Text status;
    [SerializeField] private Button retryButton;

    internal bool IsOpen => motion.IsVisible;
    internal event Action Dismissed;
    internal event Action RetryRequested;

    private void Awake()
    {
        motion.DismissRequested += () => Dismissed?.Invoke();
        retryButton.onClick.AddListener(() =>
        {
            if (motion.IsReady(card))
                RetryRequested?.Invoke();
        });
    }

    internal void Show(string title, int day, int units, int income, int stock, int cash, string salesPeriod,
        string aggregate, string message, bool saved)
    {
        heading.text = title;
        date.text = $"第 {day} 天";
        period.text = salesPeriod;
        sold.text = $"{units} 件";
        revenue.text = $"{income} 元";
        dayTotal.text = aggregate;
        dayTotal.gameObject.SetActive(!string.IsNullOrEmpty(aggregate));
        balance.text = $"剩余库存 {stock} 件    ·    余额 {cash} 元";
        status.text = message;
        retryButton.gameObject.SetActive(!saved);
        motion.Show(card);
    }

    internal void Close() => motion.Close();
    internal void CloseImmediately() => motion.CloseImmediately();
}
