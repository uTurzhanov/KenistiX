using TMPro;
using Unity.VRTemplate;
using UnityEngine;


public enum MultimeterMode
{
    Current20mA = 0,   // Предел 20 мА (амперметр)
    Current200mA = 1,  // Предел 200 мА
    Voltage2V = 2,     // Предел 2 В (вольтметр)
    Voltage20V = 3     // Предел 20 В
}

public class LabMultimeter : MonoBehaviour
{
    [Header("Связь со схемой")]
    [SerializeField] private ACCircuitSolver solver;
    [SerializeField] private CircuitGraphManager graphManager;

    [Header("Собственные клеммы этого мультиметра")]
    [SerializeField] private CircuitTerminal terminal1;
    [SerializeField] private CircuitTerminal terminal2;

    [Header("Элементы управления модели")]
    [SerializeField] private VRButtonGrip powerButton;
    [SerializeField] private Transform powerRockerVisual;
    [SerializeField] private XRKnob modeKnob;

    [Header("Экран (World Space Canvas)")]
    [SerializeField] private GameObject displayRoot;
    [SerializeField] private TextMeshProUGUI valueText;
    [SerializeField] private TextMeshProUGUI unitText;
    [SerializeField] private TextMeshProUGUI rangeHintText;

    public CircuitTerminal Terminal1 => terminal1;
    public CircuitTerminal Terminal2 => terminal2;

    public bool IsPowered { get; private set; } = false;
    public MultimeterMode CurrentMode { get; private set; } = MultimeterMode.Current20mA;

    public bool IsAmmeterMode => CurrentMode == MultimeterMode.Current20mA || CurrentMode == MultimeterMode.Current200mA;

    private void Start()
    {
        if (graphManager == null)
            graphManager = CircuitGraphManager.Instance;

        if (graphManager != null)
            graphManager.RegisterMultimeter(this);

        if (powerButton != null)
            powerButton.onClick.AddListener(TogglePower);

        if (modeKnob != null)
        {
            modeKnob.clampedMotion = true;
            modeKnob.onValueChange.AddListener(OnKnobChanged);
            OnKnobChanged(modeKnob.value);
        }

        RefreshPowerVisual();
    }

    private void TogglePower()
    {
        IsPowered = !IsPowered;
        RefreshPowerVisual();
    }

    private void RefreshPowerVisual()
    {
        if (displayRoot != null)
            displayRoot.SetActive(IsPowered);

        if (powerRockerVisual != null)
            powerRockerVisual.localRotation = Quaternion.Euler(IsPowered ? -15f : 15f, 0f, 0f);
    }

    private void OnKnobChanged(float normalizedValue)
    {
        int index = Mathf.Clamp(Mathf.FloorToInt(normalizedValue * 4f), 0, 3);
        var newMode = (MultimeterMode)index;

        if (newMode != CurrentMode)
        {
            CurrentMode = newMode;
            // При переключении между током и напряжением пересчитываем топологию схемы
            if (graphManager != null)
                graphManager.EvaluateTopology();
        }
    }

    private void Update()
    {
        if (solver == null) return;

        switch (CurrentMode)
        {
            case MultimeterMode.Current20mA:
                DisplayCurrent(20f, "20 mA");
                break;

            case MultimeterMode.Current200mA:
                DisplayCurrent(200f, "200 mA");
                break;

            case MultimeterMode.Voltage2V:
                DisplayVoltage(2f, "2 V");
                break;

            case MultimeterMode.Voltage20V:
                DisplayVoltage(20f, "20 V");
                break;
        }
    }

    private void DisplayCurrent(float maxLimitMa, string rangeLabel)
    {
        if (unitText != null) unitText.text = "mA ~";
        if (rangeHintText != null) rangeHintText.text = $"RANGE: {rangeLabel}";

        if (valueText == null) return;

        // Если этот прибор поставили в режим mA параллельно цепи/источнику — перегрузка (КЗ)
        if (graphManager != null && graphManager.IsAmmeterShorted(this))
        {
            valueText.text = "OL";
            return;
        }

        // Если прибор не стоит последовательно в цепи (например, в воздухе) — показывает 0
        if (graphManager == null || graphManager.ActiveAmmeter != this)
        {
            valueText.text = "0.00";
            return;
        }

        float currentMa = solver.CurrentRms * 1000f;
        valueText.text = currentMa > maxLimitMa ? "OL" : currentMa.ToString("F2");
    }

    private void DisplayVoltage(float maxLimitV, string rangeLabel)
    {
        if (unitText != null) unitText.text = "V ~";
        if (rangeHintText != null) rangeHintText.text = $"RANGE: {rangeLabel}";

        if (valueText == null) return;

        float voltageV = graphManager != null
            ? graphManager.GetVoltageBetweenTerminals(terminal1, terminal2)
            : 0f;

        valueText.text = voltageV > maxLimitV ? "OL" : voltageV.ToString("F3");
    }

    private void OnDestroy()
    {
        if (graphManager != null)
            graphManager.UnregisterMultimeter(this);

        if (powerButton != null)
            powerButton.onClick.RemoveListener(TogglePower);

        if (modeKnob != null)
            modeKnob.onValueChange.RemoveListener(OnKnobChanged);
    }
}