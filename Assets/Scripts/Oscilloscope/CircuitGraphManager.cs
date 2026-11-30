using System.Collections.Generic;
using UnityEngine;

public class CircuitGraphManager : MonoBehaviour
{
    public static CircuitGraphManager Instance { get; private set; }

    [SerializeField] private ACCircuitSolver solver;

    [Header("Клеммы генератора и элементов цепи")]
    [SerializeField] private CircuitTerminal genTerm1;
    [SerializeField] private CircuitTerminal genTerm2;

    [SerializeField] private CircuitTerminal resTerm1;
    [SerializeField] private CircuitTerminal resTerm2;

    [SerializeField] private CircuitTerminal indTerm1;
    [SerializeField] private CircuitTerminal indTerm2;

    [SerializeField] private CircuitTerminal capTerm1;
    [SerializeField] private CircuitTerminal capTerm2;

    [Header("Все мультиметры на стенде (верхний и нижний)")]
    [SerializeField] private List<LabMultimeter> multimeters = new List<LabMultimeter>();

    public LabMultimeter ActiveAmmeter { get; private set; }

    private readonly List<CircuitPatchWire> _wires = new List<CircuitPatchWire>();
    private readonly Dictionary<CircuitTerminal, CircuitTerminal> _parent = new Dictionary<CircuitTerminal, CircuitTerminal>();
    private readonly HashSet<LabMultimeter> _shortedAmmeters = new HashSet<LabMultimeter>();

    private CircuitTerminal _currentFeedNet;
    private CircuitTerminal _currentReturnNet;

    private void Awake()
    {
        Instance = this;
    }

    public void RegisterMultimeter(LabMultimeter meter)
    {
        if (meter != null && !multimeters.Contains(meter))
        {
            multimeters.Add(meter);
            EvaluateTopology();
        }
    }

    public void UnregisterMultimeter(LabMultimeter meter)
    {
        if (multimeters.Remove(meter))
            EvaluateTopology();
    }

    public void RegisterWire(CircuitPatchWire wire)
    {
        if (!_wires.Contains(wire))
        {
            _wires.Add(wire);
            EvaluateTopology();
        }
    }

    public void UnregisterWire(CircuitPatchWire wire)
    {
        if (_wires.Remove(wire))
            EvaluateTopology();
    }

    public bool IsAmmeterShorted(LabMultimeter meter) => meter != null && _shortedAmmeters.Contains(meter);

    public void EvaluateTopology()
    {
        if (solver == null) return;

        ActiveAmmeter = null;
        _shortedAmmeters.Clear();
        _currentFeedNet = null;
        _currentReturnNet = null;

        // 1. Инициализируем узлы всех элементов и всех мультиметров
        _parent.Clear();
        CircuitTerminal[] baseTerms =
        {
            genTerm1, genTerm2,
            resTerm1, resTerm2,
            indTerm1, indTerm2,
            capTerm1, capTerm2
        };

        foreach (var t in baseTerms)
        {
            if (t != null) _parent[t] = t;
        }

        foreach (var meter in multimeters)
        {
            if (meter == null) continue;
            if (meter.Terminal1 != null) _parent[meter.Terminal1] = meter.Terminal1;
            if (meter.Terminal2 != null) _parent[meter.Terminal2] = meter.Terminal2;
        }

        // 2. Объединяем клеммы, соединенные проводами
        foreach (var wire in _wires)
        {
            if (wire != null && wire.IsConnectedBothEnds)
                Union(wire.TerminalA, wire.TerminalB);
        }

        var g1 = Find(genTerm1);
        var g2 = Find(genTerm2);

        if (g1 == null || g2 == null || g1 == g2)
        {
            solver.currentTopology = CircuitTopology.Open;
            return;
        }

        // 3. Ищем среди мультиметров в режиме тока (mA) тот, что стоит последовательно с генератором
        foreach (var meter in multimeters)
        {
            if (meter == null || !meter.IsAmmeterMode) continue;

            var m1 = Find(meter.Terminal1);
            var m2 = Find(meter.Terminal2);
            if (m1 == null || m2 == null || m1 == m2) continue;

            // Если этот амперметр закоротил оба полюса генератора напрямую
            if ((m1 == g1 && m2 == g2) || (m1 == g2 && m2 == g1))
            {
                _shortedAmmeters.Add(meter);
                solver.currentTopology = CircuitTopology.Open;
                return;
            }

            if (ActiveAmmeter == null)
            {
                if (g1 == m1) { ActiveAmmeter = meter; _currentFeedNet = m2; _currentReturnNet = g2; }
                else if (g1 == m2) { ActiveAmmeter = meter; _currentFeedNet = m1; _currentReturnNet = g2; }
                else if (g2 == m1) { ActiveAmmeter = meter; _currentFeedNet = m2; _currentReturnNet = g1; }
                else if (g2 == m2) { ActiveAmmeter = meter; _currentFeedNet = m1; _currentReturnNet = g1; }
            }
        }

        // Если ни один прибор в режиме mA не включен последовательно с генератором — цепь разомкнута
        if (ActiveAmmeter == null || _currentFeedNet == null || _currentFeedNet == _currentReturnNet)
        {
            ActiveAmmeter = null;
            solver.currentTopology = CircuitTopology.Open;
            return;
        }

        // 4. Проверяем, не подключен ли второй прибор в режиме mA параллельно участку цепи (КЗ)
        foreach (var meter in multimeters)
        {
            if (meter == null || meter == ActiveAmmeter || !meter.IsAmmeterMode) continue;

            var m1 = Find(meter.Terminal1);
            var m2 = Find(meter.Terminal2);
            if (m1 != null && m2 != null && m1 != m2)
            {
                _shortedAmmeters.Add(meter);
                solver.currentTopology = CircuitTopology.Open;
                return;
            }
        }

        var r1 = Find(resTerm1); var r2 = Find(resTerm2);
        var l1 = Find(indTerm1); var l2 = Find(indTerm2);
        var c1 = Find(capTerm1); var c2 = Find(capTerm2);

        // 5. Проверка ПАРАЛЛЕЛЬНОГО контура (C || L, резистор R отключен)
        bool cAcross = IsConnectedBetween(c1, c2, _currentFeedNet, _currentReturnNet);
        bool lAcross = IsConnectedBetween(l1, l2, _currentFeedNet, _currentReturnNet);
        bool rDisconnected = (r1 == r2) || (r1 != _currentFeedNet && r1 != _currentReturnNet && r2 != _currentFeedNet && r2 != _currentReturnNet);

        if (cAcross && lAcross && rDisconnected)
        {
            solver.currentTopology = CircuitTopology.Parallel;
            return;
        }

        // 6. Проверка ПОСЛЕДОВАТЕЛЬНОГО контура (цепочка из R, L, C)
        if (IsSeriesChain(_currentFeedNet, _currentReturnNet, new[] { (r1, r2), (l1, l2), (c1, c2) }))
        {
            solver.currentTopology = CircuitTopology.Series;
            return;
        }

        solver.currentTopology = CircuitTopology.Open;
    }

    /// <summary>
    /// Возвращает действующее (RMS) напряжение между двумя клеммами для любого мультиметра в режиме V
    /// </summary>
    public float GetVoltageBetweenTerminals(CircuitTerminal termA, CircuitTerminal termB)
    {
        if (solver == null || termA == null || termB == null) return 0f;
        if (solver.currentTopology == CircuitTopology.Open) return 0f;

        var netA = Find(termA);
        var netB = Find(termB);
        if (netA == null || netB == null || netA == netB) return 0f;

        var g1 = Find(genTerm1);
        var g2 = Find(genTerm2);

        // 1. Общее напряжение на входе контура (U_изм) или прямо на клеммах генератора
        bool acrossFeed = _currentFeedNet != null && _currentReturnNet != null &&
                          IsConnectedBetween(netA, netB, _currentFeedNet, _currentReturnNet);
        bool acrossGen = g1 != null && g2 != null && IsConnectedBetween(netA, netB, g1, g2);

        if (acrossFeed || acrossGen)
            return solver.TotalVoltageRms;

        // 2. Напряжение на резисторе (U_R)
        if (IsConnectedBetween(netA, netB, Find(resTerm1), Find(resTerm2)))
            return solver.ResistorVoltageRms;

        // 3. Напряжение на конденсаторе (U_C)
        if (IsConnectedBetween(netA, netB, Find(capTerm1), Find(capTerm2)))
            return solver.CapacitorVoltageRms;

        // 4. Напряжение на катушке (U_L)
        if (IsConnectedBetween(netA, netB, Find(indTerm1), Find(indTerm2)))
            return solver.InductorVoltageRms;

        return 0f;
    }

    private bool IsConnectedBetween(CircuitTerminal t1, CircuitTerminal t2, CircuitTerminal netA, CircuitTerminal netB)
    {
        return (t1 == netA && t2 == netB) || (t1 == netB && t2 == netA);
    }

    private bool IsSeriesChain(CircuitTerminal startNet, CircuitTerminal endNet, (CircuitTerminal a, CircuitTerminal b)[] edges)
    {
        bool[] used = new bool[edges.Length];
        CircuitTerminal current = startNet;

        for (int step = 0; step < edges.Length; step++)
        {
            int foundIndex = -1;
            CircuitTerminal nextNet = null;

            for (int i = 0; i < edges.Length; i++)
            {
                if (used[i]) continue;
                var (u, v) = edges[i];
                if (u == v) return false;

                if (u == current || v == current)
                {
                    if (foundIndex != -1) return false;
                    foundIndex = i;
                    nextNet = (u == current) ? v : u;
                }
            }

            if (foundIndex == -1) return false;
            used[foundIndex] = true;
            current = nextNet;

            if (step < edges.Length - 1 && current == endNet) return false;
        }

        return current == endNet;
    }

    private CircuitTerminal Find(CircuitTerminal x)
    {
        if (x == null) return null;
        if (!_parent.ContainsKey(x)) _parent[x] = x;
        if (_parent[x] != x)
            _parent[x] = Find(_parent[x]);
        return _parent[x];
    }

    private void Union(CircuitTerminal a, CircuitTerminal b)
    {
        var rootA = Find(a);
        var rootB = Find(b);
        if (rootA != null && rootB != null && rootA != rootB)
            _parent[rootA] = rootB;
    }
}