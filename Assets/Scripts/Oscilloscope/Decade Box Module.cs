using System;
using TMPro;
using Unity.VRTemplate;
using UnityEngine;


public class DecadeBoxModule : MonoBehaviour
{
    public enum BoxType { Resistor, Inductor, Capacitor }

    [Header("Тип магазина и связь с решателем")]
    [SerializeField] private BoxType boxType = BoxType.Resistor;
    [SerializeField] private ACCircuitSolver solver;

    [Header("Энкодер (XRI XRKnob) и кнопка смены шага (опционально)")]
    [SerializeField] private XRKnob valueKnob;

    [SerializeField] private VRButtonGrip toggleStepButton;

    [Header("Экран прибора")]
    [SerializeField] private TextMeshProUGUI valueDisplayText;
    [SerializeField] private TextMeshProUGUI stepHintText;

    [Header("Диапазон и шаг (R в Ом, L в мГн, C в мкФ)")]
    [SerializeField] private float minValue = 1f;
    [SerializeField] private float maxValue = 1000f;
    [SerializeField] private float initialValue = 50f;
    [SerializeField] private float fineStep = 1f;
    [SerializeField] private float coarseStep = 10f;
    [SerializeField] private int decimalPlaces = 0;

    [Header("Чувствительность энкодера")]
    [Tooltip("Сколько единиц value нужно повернуть для 1 шага (0.08 ≈ 15° при стандартном диапазоне 180°)")]
    [SerializeField] private float knobValuePerStep = 0.08f;

    public float CurrentValue { get; private set; }

    private bool _isCoarseStep = false;
    private float _lastKnobValue = 0f;
    private float _accumulatedDelta = 0f;

    private float ActiveStep => _isCoarseStep ? coarseStep : fineStep;

    private void Start()
    {
        CurrentValue = Mathf.Clamp((float)Math.Round(initialValue, decimalPlaces), minValue, maxValue);

        if (valueKnob != null)
        {
            valueKnob.clampedMotion = false;
            _lastKnobValue = valueKnob.value;
            valueKnob.onValueChange.AddListener(OnKnobValueChanged);
        }

        if (toggleStepButton != null)
            toggleStepButton.onClick.AddListener(ToggleStepMultiplier);

        ApplyValueToSolver();
        RefreshDisplay();
    }

    private void OnKnobValueChanged(float newValue)
    {
        float delta = newValue - _lastKnobValue;
        _lastKnobValue = newValue;

        _accumulatedDelta += delta;

        if (Mathf.Abs(_accumulatedDelta) >= knobValuePerStep)
        {
            int steps = _accumulatedDelta > 0
                ? Mathf.FloorToInt(_accumulatedDelta / knobValuePerStep)
                : Mathf.CeilToInt(_accumulatedDelta / knobValuePerStep);

            _accumulatedDelta -= steps * knobValuePerStep;

            float raw = CurrentValue + steps * ActiveStep;
            CurrentValue = Mathf.Clamp((float)Math.Round(raw, decimalPlaces), minValue, maxValue);

            ApplyValueToSolver();
            RefreshDisplay();
        }
    }

    public void ToggleStepMultiplier()
    {
        _isCoarseStep = !_isCoarseStep;
        _accumulatedDelta = 0f;
        RefreshDisplay();
    }

    private void ApplyValueToSolver()
    {
        if (solver == null) return;

        switch (boxType)
        {
            case BoxType.Resistor:
                solver.resistanceR = CurrentValue;
                break;

            case BoxType.Inductor:
                // Переводим мГн в Гн для формул решателя
                solver.inductanceL = CurrentValue * 1e-3f;
                break;

            case BoxType.Capacitor:
                // Переводим мкФ в Ф для формул решателя
                solver.capacitanceC = CurrentValue * 1e-6f;
                break;
        }
    }

    private void RefreshDisplay()
    {
        string format = $"F{decimalPlaces}";

        if (valueDisplayText != null)
        {
            switch (boxType)
            {
                case BoxType.Resistor:
                    valueDisplayText.text = $"R = {CurrentValue.ToString(format)} Ом";
                    break;

                case BoxType.Inductor:
                    float rl = solver != null ? solver.coilResistanceRL : 11f;
                    valueDisplayText.text = $"L = {CurrentValue.ToString(format)} мГн\n(RL = {rl:F0} Ом)";
                    break;

                case BoxType.Capacitor:
                    valueDisplayText.text = $"C = {CurrentValue.ToString(format)} мкФ";
                    break;
            }
        }

        if (stepHintText != null)
        {
            string unit = boxType switch
            {
                BoxType.Resistor => "Ом",
                BoxType.Inductor => "мГн",
                BoxType.Capacitor => "мкФ",
                _ => ""
            };
            stepHintText.text = $"Шаг: {ActiveStep.ToString(format)} {unit}";
        }
    }

    private void OnDestroy()
    {
        if (valueKnob != null)
            valueKnob.onValueChange.RemoveListener(OnKnobValueChanged);

        if (toggleStepButton != null)
            toggleStepButton.onClick.RemoveListener(ToggleStepMultiplier);
    }
}