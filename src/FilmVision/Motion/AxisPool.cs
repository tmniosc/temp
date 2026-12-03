namespace FilmVision.Motion;

/// <summary>
/// The axes that are open, at most one per slave (or per axis number), and the one the Setting tabs act on.
/// <see cref="Selected"/> is never null: with nothing open it is an axis that is not open.
/// </summary>
public sealed class AxisPool : IDisposable
{
    private readonly Dictionary<string, ServoAxis> _open = new(StringComparer.Ordinal);
    private readonly ServoAxis _none = new();
    private ServoAxis _selected;

    public AxisPool()
    {
        _selected = _none;
    }

    public ServoAxis Selected => _selected;

    /// <summary>In the order they were opened (slave 1, 2, 3, 4 at connect).</summary>
    public List<ServoAxis> OpenAxes => _open.Values.Where(a => a.IsOpen).ToList();

    public ServoAxis OpenByPhysicalAxis(IntPtr device, ushort physicalAxis) =>
        Open("P:" + physicalAxis, axis => axis.OpenByPhysicalAxis(device, physicalAxis));

    public ServoAxis OpenBySlaveId(IntPtr device, ushort slaveId, byte subId) =>
        Open($"S:{slaveId}/{subId}", axis => axis.OpenBySlaveId(device, slaveId, subId));

    private ServoAxis Open(string key, Action<ServoAxis> open)
    {
        if (!_open.TryGetValue(key, out ServoAxis? axis) || !axis.IsOpen)
        {
            axis = new ServoAxis();
            open(axis);
            _open[key] = axis;
        }
        _selected = axis;
        return axis;
    }

    public void Select(ServoAxis? axis) => _selected = axis ?? _none;

    public ServoAxis? FindBySlaveId(int slaveId) =>
        _open.Values.FirstOrDefault(a => a.IsOpen && (a.OpenedSlaveId == slaveId || a.ResolvedSlaveId == slaveId));

    /// <summary>The slave of every open axis, smallest first.</summary>
    public List<int> KnownSlaveIds() => _open.Values
        .Where(a => a.IsOpen)
        .Select(a => a.ResolvedSlaveId >= 0 ? a.ResolvedSlaveId : a.OpenedSlaveId)
        .Where(id => id >= 0)
        .Distinct()
        .OrderBy(id => id)
        .ToList();

    public void CloseSelected()
    {
        ServoAxis axis = _selected;
        if (axis == _none) return;
        string? key = _open.FirstOrDefault(kv => kv.Value == axis).Key;
        if (key != null) _open.Remove(key);
        try
        {
            axis.Close();
        }
        finally
        {
            _selected = OpenAxes.FirstOrDefault() ?? _none;
        }
    }

    public void CloseAll()
    {
        Exception? first = null;
        foreach (ServoAxis axis in _open.Values)
        {
            try { axis.Close(); }
            catch (Exception ex) { first ??= ex; }
        }
        _open.Clear();
        _selected = _none;
        if (first != null) throw first;
    }

    public void Dispose()
    {
        try { CloseAll(); }
        catch (Exception) { }
    }
}
