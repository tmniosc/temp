using System;
using System.Collections.Generic;

namespace ServoPci1203.Motion;

public sealed class AxisPool : IDisposable
{
	private readonly Dictionary<string, ServoAxis> _open = new Dictionary<string, ServoAxis>(StringComparer.Ordinal);

	private readonly ServoAxis _none = new ServoAxis();

	private ServoAxis _selected;

	public ServoAxis Selected => _selected;

	public int OpenCount => _open.Count;

	public List<ServoAxis> OpenAxes => new List<ServoAxis>(_open.Values);

	public AxisPool()
	{
		_selected = _none;
	}

	public ServoAxis OpenByPhysicalAxis(IntPtr device, ushort physicalAxis)
	{
		string key = "P:" + physicalAxis;
		if (!_open.TryGetValue(key, out var value) || !value.IsOpen)
		{
			value = new ServoAxis();
			value.OpenByPhysicalAxis(device, physicalAxis);
			_open[key] = value;
		}
		_selected = value;
		return value;
	}

	public ServoAxis OpenBySlaveId(IntPtr device, ushort slaveId, byte subId)
	{
		string key = "S:" + slaveId + "/" + subId;
		if (!_open.TryGetValue(key, out var value) || !value.IsOpen)
		{
			value = new ServoAxis();
			value.OpenBySlaveId(device, slaveId, subId);
			_open[key] = value;
		}
		_selected = value;
		return value;
	}

	public void Select(ServoAxis ax)
	{
		_selected = ax ?? _none;
	}

	public ServoAxis FindBySlaveId(int slaveId)
	{
		foreach (ServoAxis value in _open.Values)
		{
			if (value.IsOpen && (value.OpenedSlaveId == slaveId || value.ResolvedSlaveId == slaveId))
			{
				return value;
			}
		}
		return null;
	}

	public List<int> KnownSlaveIds()
	{
		List<int> list = new List<int>();
		foreach (ServoAxis value in _open.Values)
		{
			if (value.IsOpen)
			{
				int num = ((value.ResolvedSlaveId >= 0) ? value.ResolvedSlaveId : value.OpenedSlaveId);
				if (num >= 0 && !list.Contains(num))
				{
					list.Add(num);
				}
			}
		}
		list.Sort();
		return list;
	}

	public void CloseSelected()
	{
		ServoAxis selected = _selected;
		if (selected == _none)
		{
			return;
		}
		string text = null;
		foreach (KeyValuePair<string, ServoAxis> item in _open)
		{
			if (item.Value == selected)
			{
				text = item.Key;
				break;
			}
		}
		if (text != null)
		{
			_open.Remove(text);
		}
		_selected = _none;
		try
		{
			selected.Close();
		}
		finally
		{
			foreach (ServoAxis value in _open.Values)
			{
				if (value.IsOpen)
				{
					_selected = value;
					break;
				}
			}
		}
	}

	public void CloseAll()
	{
		List<Exception> list = new List<Exception>();
		foreach (ServoAxis openAxis in OpenAxes)
		{
			try
			{
				openAxis.Close();
			}
			catch (Exception item)
			{
				list.Add(item);
			}
		}
		_open.Clear();
		_selected = _none;
		if (list.Count > 0)
		{
			throw list[0];
		}
	}

	public void Dispose()
	{
		try
		{
			CloseAll();
		}
		catch (Exception)
		{
		}
	}
}
