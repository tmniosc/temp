using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Advantech.Motion;
using FilmVision.Core;
using FilmVision.Motion;

namespace FilmVision.Pages;

/// <summary>
/// The Servo System tab of the Device page: ServoPci1203's screens on <see cref="ServoSystem"/>. Run and Model
/// are its MAIN and EDIT, the numbered tabs its SETTING; the card bar and the log stay on top and below.
/// </summary>
public partial class ServoView : UserControl
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    // ServoPci1203's lamp colours; the alarm bits are ALM, LMT +/-, EMG, ALRM and the soft limits
    private const uint AlarmBits = 0x3804E;
    private static readonly Brush LampOff = Frozen(0xDD, 0xE2, 0xE8);
    private static readonly Brush LampOn = Frozen(0x78, 0xDC, 0x78);
    private static readonly Brush LampAlarm = Frozen(0xF0, 0x82, 0x82);
    private static readonly Brush StepRunning = Frozen(0xFF, 0xE8, 0x8C);
    private static readonly Brush StepDone = Frozen(0xBA, 0xEC, 0xBA);

    private readonly ServoSystem _servo = ServoSystem.Instance;
    private readonly DispatcherTimer _statusTimer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private readonly (TextBlock Lamp, Ax_Motion_IO Bit)[] _lamps;

    private readonly ObservableCollection<AxisRow> _axisRows = new();
    private readonly ObservableCollection<RunStepRow> _runSteps = new();
    private readonly ObservableCollection<SdoHistoryRow> _sdoHistory = new();

    private MotionModel _editing = new();
    private MotionModel? _runModel;
    private bool _runningWholeModel;
    private int _shownLoop;
    private int _statusFailures;
    private bool _fillingAxisCombo;
    private bool _jogging;

    // a homing started here, watched by the status timer until the axis is READY again
    private bool _homingActive;
    private bool _homingSeen;
    private int _homingWaitTicks;
    private uint _prevIo;
    private double _prevActual = double.NaN;

    // distance calibration
    private bool _calMarked;
    private double _calStartPos;
    private uint _calStartPpu = 1;
    private uint _calStartDen = 1;
    private (uint Ppu, uint Denominator) _calNew;

    private ServoAxis Axis => _servo.Axis;

    public ServoView()
    {
        InitializeComponent();

        _lamps = new[]
        {
            (IoRdy, Ax_Motion_IO.AX_MOTION_IO_RDY), (IoAlm, Ax_Motion_IO.AX_MOTION_IO_ALM),
            (IoLmtP, Ax_Motion_IO.AX_MOTION_IO_LMTP), (IoLmtN, Ax_Motion_IO.AX_MOTION_IO_LMTN),
            (IoOrg, Ax_Motion_IO.AX_MOTION_IO_ORG), (IoEmg, Ax_Motion_IO.AX_MOTION_IO_EMG),
            (IoInp, Ax_Motion_IO.AX_MOTION_IO_INP), (IoSvOn, Ax_Motion_IO.AX_MOTION_IO_SVON),
            (IoAlrm, Ax_Motion_IO.AX_MOTION_IO_ALRM), (IoSLmtP, Ax_Motion_IO.AX_MOTION_IO_SLMTP),
            (IoSLmtN, Ax_Motion_IO.AX_MOTION_IO_SLMTN), (IoSd, Ax_Motion_IO.AX_MOTION_IO_SD),
            (OrgLmtN, Ax_Motion_IO.AX_MOTION_IO_LMTN), (OrgHome, Ax_Motion_IO.AX_MOTION_IO_ORG),
            (OrgLmtP, Ax_Motion_IO.AX_MOTION_IO_LMTP)
        };

        AxesGrid.ItemsSource = _axisRows;
        RunStepsGrid.ItemsSource = _runSteps;
        SdoHistoryGrid.ItemsSource = _sdoHistory;
        PopulateCombos();

        ServoConfig config = AppSettings.Current.Servo;
        AutoConnectCheck.IsChecked = config.AutoConnect;
        AutoServoOnCheck.IsChecked = config.AutoServoOn;
        RingBox.Text = config.Ring.ToString(Inv);

        // the startup connect may have logged before this view existed
        LogBox.Text = string.Join(Environment.NewLine, _servo.RecentLog) + (_servo.RecentLog.Length > 0 ? Environment.NewLine : "");
        _servo.Logged += line => Dispatcher.BeginInvoke(() => AppendLog(line));
        _servo.Changed += () => Dispatcher.BeginInvoke(OnServoChanged);
        _servo.Runner.Progress += (_, e) => Dispatcher.BeginInvoke(() => OnRunProgress(e));
        _servo.Runner.Finished += (_, e) => Dispatcher.BeginInvoke(() => OnRunFinished(e));

        _statusTimer.Tick += (_, _) => StatusTick();
        _statusTimer.Start();

        RefreshDeviceList(report: false);
        RefreshModelLists();
        RefreshEditUi();
        JogMode_Changed(this, new RoutedEventArgs());
        OnServoChanged();
        _servo.Log("Models: " + _servo.Store.Directory);
    }

    private static Brush Frozen(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private void PopulateCombos()
    {
        SlaveStateCombo.ItemsSource = new[]
        {
            new Choice<EtherCATSlaveStates>("INIT", EtherCATSlaveStates.EC_SLAVE_STATE_INIT),
            new Choice<EtherCATSlaveStates>("PREOP", EtherCATSlaveStates.EC_SLAVE_STATE_PREOP),
            new Choice<EtherCATSlaveStates>("SAFEOP", EtherCATSlaveStates.EC_SLAVE_STATE_SAFEOP),
            new Choice<EtherCATSlaveStates>("OP", EtherCATSlaveStates.EC_SLAVE_STATE_OP)
        };
        SlaveStateCombo.SelectedIndex = 3;

        HomeMethodCombo.ItemsSource = Sv630n.HomingMethods().Select(m => new Choice<int>($"{m.Key} - {m.Value}", m.Key)).ToList();
        SelectHomingMethod(35);
        HomeDirCombo.ItemsSource = new[]
        {
            new Choice<HomeDir>("Positive", HomeDir.PosiDir),
            new Choice<HomeDir>("Negative", HomeDir.NegDir),
            new Choice<HomeDir>("By switch (positive)", HomeDir.SwitchPosi),
            new Choice<HomeDir>("By switch (negative)", HomeDir.SwitchNeg)
        };
        HomeDirCombo.SelectedIndex = 1;

        string[] dis = Enumerable.Range(1, Sv630n.DiCount).Select(i => "DI" + i).ToArray();
        string[] logic = { "0 - low level active", "1 - high level active", "2 - rising edge", "3 - falling edge", "4 - both edges" };
        foreach (ComboBox combo in new[] { OrgDiLmtNCombo, OrgDiHomeCombo, OrgDiLmtPCombo }) combo.ItemsSource = dis;
        foreach (ComboBox combo in new[] { OrgLogLmtNCombo, OrgLogHomeCombo, OrgLogLmtPCombo })
        {
            combo.ItemsSource = logic;
            combo.SelectedIndex = 0;
        }
        OrgDiLmtPCombo.SelectedIndex = 0;
        OrgDiLmtNCombo.SelectedIndex = 1;
        OrgDiHomeCombo.SelectedIndex = 2;
        OrgSearchCombo.ItemsSource = new[]
        {
            new Choice<(int Method, HomeDir Dir)>("Search negative first, reverse at Limit - (method 27)", (27, HomeDir.NegDir)),
            new Choice<(int Method, HomeDir Dir)>("Search positive first, reverse at Limit + (method 23)", (23, HomeDir.PosiDir))
        };
        OrgSearchCombo.SelectedIndex = 0;

        MoveModeCombo.ItemsSource = Enum.GetValues<MoveMode>();
        MoveModeCombo.SelectedItem = MoveMode.Absolute;

        CoeTypeCombo.ItemsSource = Enum.GetValues<CoeType>();
        CoeTypeCombo.SelectedItem = CoeType.U16;
        var presets = new List<object> { "- pick to fill index / subindex / type -" };
        presets.AddRange(Sv630n.CommonObjects());
        QuickObjectCombo.ItemsSource = presets;
        QuickObjectCombo.SelectedIndex = 0;
    }

    // ------------------------------------------------------------------ card bar

    private void RefreshDevices_Click(object sender, RoutedEventArgs e) => RefreshDeviceList(report: true);

    private void RefreshDeviceList(bool report)
    {
        try
        {
            List<DeviceEntry> devices = Pci1203Master.ListDevices();
            DeviceCombo.ItemsSource = devices;
            if (devices.Count > 0)
            {
                DeviceCombo.SelectedIndex = 0;
                if (report) _servo.Log($"Found {devices.Count} card(s)");
            }
            else
            {
                _servo.Log("No motion card found - check that the PCI-1203 driver is installed and the card appears in Device Manager");
            }
        }
        catch (Exception ex)
        {
            Fail("Read card list", ex, report);
        }
    }

    private void OpenDevice_Click(object sender, RoutedEventArgs e)
    {
        if (DeviceCombo.SelectedItem is not DeviceEntry dev)
        {
            Warn("No card selected");
            return;
        }
        Guarded("Open card", () =>
        {
            _servo.Master.Open(dev.DeviceNumber, dev.DeviceName);
            _servo.Log($"Opened card {dev.DeviceName} (DevNum 0x{dev.DeviceNumber:X8})");
            LogAxesCount();
        });
        _servo.RaiseChanged();
    }

    private void EcatOpen_Click(object sender, RoutedEventArgs e)
    {
        if (DeviceCombo.SelectedItem is not DeviceEntry dev)
        {
            Warn("No card selected");
            return;
        }
        Guarded("ECAT open card", () =>
        {
            ushort ring0 = ParseUInt16(Ring0SlavesBox, "Slaves on Ring0");
            ushort ring1 = ParseUInt16(Ring1SlavesBox, "Ring1");
            ushort timeout = ParseUInt16(EcatTimeoutBox, "Timeout");
            _servo.Master.OpenEtherCat(dev.DeviceNumber, dev.DeviceName, ring0, ring1, timeout);
            _servo.Log($"ECAT Open OK - waited for slaves Ring0={ring0} Ring1={ring1}");
            LogAxesCount();
        });
        _servo.RaiseChanged();
    }

    private void LogAxesCount()
    {
        try { _servo.Log($"Card reports total axes: {_servo.Master.AxesCount}"); }
        catch (Exception ex) { _servo.Log("Cannot read the axis count: " + ex.Message); }
    }

    private void CloseDevice_Click(object sender, RoutedEventArgs e)
    {
        if (_servo.Runner.IsRunning)
        {
            Warn("A model is running - press STOP first");
            return;
        }
        Guarded("Close card", () =>
        {
            _homingActive = false;
            _servo.Close(servoOff: false);
            _servo.Log("Card closed");
        });
    }

    private async void Connect_Click(object sender, RoutedEventArgs e)
    {
        if (_servo.Runner.IsRunning)
        {
            Warn("A model is running - press STOP first");
            return;
        }
        bool servoOn = AutoServoOnCheck.IsChecked == true;
        ConnectButton.IsEnabled = false;
        ConnStateText.Text = "Connecting...";
        await Task.Run(() => _servo.Connect(servoOn));
    }

    private void AutoSettings_Click(object sender, RoutedEventArgs e)
    {
        AppSettings.Current.Servo.AutoConnect = AutoConnectCheck.IsChecked == true;
        AppSettings.Current.Servo.AutoServoOn = AutoServoOnCheck.IsChecked == true;
        AppSettings.Save();
    }

    /// <summary>The card or the open axes changed (connect, open, close): the axis list, the units and what is enabled.</summary>
    private void OnServoChanged()
    {
        _fillingAxisCombo = true;
        List<ServoAxis> open = _servo.Axes.OpenAxes;
        AxisCombo.ItemsSource = open.Select(a => new Choice<ServoAxis>(ServoSystem.AxisLabel(a), a)).ToList();
        AxisCombo.SelectedIndex = open.IndexOf(Axis);
        _fillingAxisCombo = false;

        _axisRows.Clear();
        foreach (ServoAxis axis in open) _axisRows.Add(new AxisRow(axis));

        if (Axis.IsOpen && !_servo.Busy) ShowSelectedAxis();
        else ClearAxisStatus();
        UpdateUiEnabled();
    }

    private void AxisCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_fillingAxisCombo || AxisCombo.SelectedItem is not Choice<ServoAxis> choice) return;
        RestoreLimitsIfSuspended();
        _homingActive = false;
        _servo.Axes.Select(choice.Value);
        ShowSelectedAxis();
        UpdateUiEnabled();
    }

    /// <summary>The slave boxes, the PPU, the profile and the units of the axis just chosen.</summary>
    private void ShowSelectedAxis()
    {
        ResetCalibration();
        ClearAxisStatus();
        _statusFailures = 0;
        int slave = SlaveOf(Axis);
        if (slave >= 0)
        {
            AxisSlaveIdBox.Text = slave.ToString(Inv);
            SdoSlaveIdBox.Text = slave.ToString(Inv);
            MoveSlaveBox.Text = slave.ToString(Inv);
        }
        try
        {
            ReadPpuIntoUi(log: false);
            ReadProfileIntoUi(log: false);
        }
        catch (Exception ex)
        {
            _servo.Log("Cannot read the axis setup: " + ex.Message);
        }
    }

    private static int SlaveOf(ServoAxis axis) => axis.ResolvedSlaveId >= 0 ? axis.ResolvedSlaveId : axis.OpenedSlaveId;

    private void UpdateUiEnabled()
    {
        bool busy = _servo.Busy;
        bool open = _servo.Master.IsOpen && !busy;
        bool axisOpen = open && Axis.IsOpen;
        bool running = _servo.Runner.IsRunning;

        DeviceCombo.IsEnabled = !_servo.Master.IsOpen && !busy;
        RefreshDevicesButton.IsEnabled = !_servo.Master.IsOpen && !busy;
        OpenDeviceButton.IsEnabled = !_servo.Master.IsOpen && !busy;
        EcatOpenButton.IsEnabled = !_servo.Master.IsOpen && !busy;
        CloseDeviceButton.IsEnabled = open && !running;
        ConnectButton.IsEnabled = !busy && !running;
        AxisCombo.IsEnabled = open && !running;

        RingGroup.IsEnabled = open;
        SlaveStateGroup.IsEnabled = open;
        AxisOpenGroup.IsEnabled = open;
        SdoPanel.IsEnabled = open;
        OpenAxisButton.IsEnabled = open;
        CloseAxisButton.IsEnabled = axisOpen && !running;
        ServoGroup.IsEnabled = axisOpen;
        JogPanel.IsEnabled = axisOpen && !running;
        HomingPanel.IsEnabled = axisOpen && !running;

        if (busy)
        {
            ConnStateText.Text = "Connecting...";
            ConnStateText.Foreground = (Brush)FindResource("AmberBrush");
        }
        else if (_servo.Master.IsOpen)
        {
            int axes = _servo.Axes.OpenAxes.Count;
            ConnStateText.Text = $"Connected: {_servo.Master.DeviceName}  |  {axes} axis/axes open";
            ConnStateText.Foreground = (Brush)FindResource("GreenBrush");
        }
        else
        {
            ConnStateText.Text = "Not connected";
            ConnStateText.Foreground = (Brush)FindResource("MutedBrush");
        }
        UpdateRunButtons(running);
    }

    // ------------------------------------------------------------------ 1. Ring / Slave

    private ushort Ring => _servo.Ring;

    private void RingBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (ushort.TryParse(RingBox.Text.Trim(), NumberStyles.Integer, Inv, out ushort ring) && ring != AppSettings.Current.Servo.Ring)
        {
            AppSettings.Current.Servo.Ring = ring;
            AppSettings.Save();
            _servo.Log("Ring set to " + ring);
        }
        RingBox.Text = AppSettings.Current.Servo.Ring.ToString(Inv);
    }

    private void StartRing_Click(object sender, RoutedEventArgs e) => Guarded("Start ring", () =>
    {
        _servo.Master.StartRing(Ring);
        _servo.Log($"Start ring {Ring} - command sent");
        RefreshRingStatus();
    });

    private void StopRing_Click(object sender, RoutedEventArgs e) => Guarded("Stop ring", () =>
    {
        _servo.Master.StopRing(Ring);
        _servo.Log($"Stop ring {Ring} - command sent");
        RefreshRingStatus();
    });

    private void ResetRing_Click(object sender, RoutedEventArgs e) => Guarded("Reset ring", () =>
    {
        _servo.Master.ResetRing(Ring);
        _servo.Log($"Reset ring {Ring} - command sent");
        RefreshRingStatus();
    });

    private void RefreshRingStatus()
    {
        try { ComStateText.Text = _servo.Master.GetComStatus(Ring).ToString(); }
        catch (Exception ex)
        {
            ComStateText.Text = "unreadable";
            _servo.Log("Cannot read the com status: " + ex.Message);
        }
        try { CyclicText.Text = _servo.Master.GetCyclicTime(Ring).ToString("0.###", Inv); }
        catch (Exception ex)
        {
            CyclicText.Text = "unreadable";
            _servo.Log("Cannot read the cyclic time: " + ex.Message);
        }
    }

    private void ScanSlaves_Click(object sender, RoutedEventArgs e) => Guarded("Scan Slaves", () =>
    {
        RefreshRingStatus();
        List<SlaveEntry> slaves = _servo.Master.ScanSlaves(Ring);
        SlavesGrid.ItemsSource = slaves.Select((s, i) => new SlaveRow(i + 1, s)).ToList();
        _servo.Log($"Scanned ring {Ring}: found {slaves.Count} slave(s)");
        foreach (SlaveEntry s in slaves)
        {
            _servo.Log($"  slave {s.SlaveId} ({ServoSystem.AxisName(s.SlaveId)}): {s.Name} | vendor {Sv630n.VendorName(s.VendorId)} | product 0x{s.ProductId:X8} | {s.StateError ?? s.State.ToString()}");
        }
    });

    private void SlavesGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SlavesGrid.SelectedItem is not SlaveRow row) return;
        string id = row.SlaveId.ToString(Inv);
        SlaveStateIdBox.Text = id;
        AxisSlaveIdBox.Text = id;
        SdoSlaveIdBox.Text = id;
    }

    private void SetSlaveState_Click(object sender, RoutedEventArgs e)
    {
        if (SlaveStateCombo.SelectedItem is not Choice<EtherCATSlaveStates> state) return;
        Guarded("Set slave state", () =>
        {
            ushort slave = ParseUInt16(SlaveStateIdBox, "Slave ID");
            _servo.Master.SetSlaveState(Ring, slave, state.Value);
            _servo.Log($"Requested slave {slave} to go to {state.Text}");
        });
    }

    private void ReadSlaveState_Click(object sender, RoutedEventArgs e) => Guarded("Read slave state", () =>
    {
        ushort slave = ParseUInt16(SlaveStateIdBox, "Slave ID");
        EtherCATSlaveStates state = _servo.Master.GetSlaveState(Ring, slave);
        SlaveStateNowText.Text = state.ToString();
        _servo.Log($"Slave {slave} is in state {state}");
    });

    private void LoadConfig_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Card configuration",
            Filter = "Card config files (*.ini;*.xml;*.cfg)|*.ini;*.xml;*.cfg|All files (*.*)|*.*"
        };
        if (dialog.ShowDialog(Window.GetWindow(this)) != true) return;
        Guarded("Load config", () =>
        {
            _servo.Master.LoadConfig(dialog.FileName);
            _servo.Log("Config loaded: " + dialog.FileName);
        });
    }

    // ------------------------------------------------------------------ 2. Axis / Status

    private void OpenAxis_Click(object sender, RoutedEventArgs e)
    {
        Guarded("Open axis", () =>
        {
            ServoAxis axis = ByPhysicalRadio.IsChecked == true
                ? _servo.Axes.OpenByPhysicalAxis(_servo.Master.Handle, ParseUInt16(PhysicalAxisBox, "Axis number"))
                : _servo.Axes.OpenBySlaveId(_servo.Master.Handle, ParseUInt16(AxisSlaveIdBox, "Slave ID"), (byte)ParseUInt16(AxisSubIdBox, "SubID"));
            _servo.Log("Axis opened - " + axis.OpenedAs);
            _servo.ApplySavedCalibration(axis);
            if (axis.PhysicalAxis >= 0) ResolveAxisSlave(axis);
        });
        _servo.RaiseChanged();
    }

    /// <summary>
    /// The slave of an axis opened by its number: the drive whose position (0x6064) matches the axis' own, else the
    /// slave in the same place of the ring. SDO access and the model need it.
    /// </summary>
    private void ResolveAxisSlave(ServoAxis axis)
    {
        try
        {
            ushort[] ids = _servo.Master.GetSlaveIds(Ring);
            if (ids.Length == 0)
            {
                _servo.Log($"No slaves found on ring {Ring} - the axis' slave is left unknown");
                return;
            }
            int byOrder = axis.PhysicalAxis < ids.Length ? ids[axis.PhysicalAxis] : -1;
            double pulses = axis.ActualPosition * axis.Ppu / axis.PpuDenominator;
            var matching = new List<ushort>();
            foreach (ushort id in ids)
            {
                try
                {
                    if (Math.Abs(Convert.ToInt32(_servo.Master.ReadSdo(Ring, id, 0x6064, 0, CoeType.I32), Inv) - pulses) <= 2) matching.Add(id);
                }
                catch (Exception) { }
            }
            int slave;
            string how;
            if (byOrder >= 0 && matching.Contains((ushort)byOrder))
            {
                slave = byOrder;
                how = "position matches";
            }
            else if (matching.Count == 1)
            {
                slave = matching[0];
                how = "only drive whose position matches";
            }
            else if (byOrder >= 0)
            {
                slave = byOrder;
                how = "by axis order - NOT verified, positions ambiguous";
            }
            else
            {
                _servo.Log("Cannot tell which slave this axis is - set the Slave ID on the SDO tab by hand");
                return;
            }
            axis.ResolvedSlaveId = slave;
            _servo.Log($"Slave for this axis = {slave} ({how})");
        }
        catch (Exception ex)
        {
            _servo.Log("Could not resolve the axis' slave ID: " + ex.Message);
        }
    }

    private void CloseAxis_Click(object sender, RoutedEventArgs e)
    {
        Guarded("Close axis", () =>
        {
            RestoreLimitsIfSuspended();
            _homingActive = false;
            _servo.Axes.CloseSelected();
            _servo.Log("Axis closed");
        });
        _servo.RaiseChanged();
    }

    private void ApplyPpu_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireAxis()) return;
        Guarded("Set PPU", () =>
        {
            uint ppu = ParseUInt32(PpuBox, "PPU");
            uint den = ParseUInt32(PpuDenominatorBox, "PPU denominator");
            if (ppu == 0 || den == 0) throw new FormatException("PPU and its denominator must be greater than 0");
            Axis.Ppu = ppu;
            Axis.PpuDenominator = den;
            ShowUnits();
            _servo.Log($"PPU set to {ppu} / {den}");
        });
    }

    /// <summary>A PPU known already (pulses per mm x denominator) typed in and kept as the axis' calibration, without measuring.</summary>
    private void SavePpu_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireAxis()) return;
        uint ppu, den;
        try
        {
            ppu = ParseUInt32(PpuBox, "PPU");
            den = ParseUInt32(PpuDenominatorBox, "PPU denominator");
            if (ppu == 0 || den == 0) throw new FormatException("PPU and its denominator must be greater than 0");
        }
        catch (FormatException ex)
        {
            Warn(ex.Message);
            return;
        }
        string pulsesPerMm = ((double)ppu / den).ToString("0.###", Inv);
        if (MessageBox.Show(Window.GetWindow(this),
                $"Save PPU {ppu} / {den} ({pulsesPerMm} pulse/mm) as the calibration of {ServoSystem.AxisLabel(Axis)}?\n\n" +
                "It replaces the axis' line in axis-units.txt and is applied at every open. Positions, Vel and Acc of this axis are then in mm.",
                "Save as calibration", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        Guarded("Save PPU as calibration", () =>
        {
            Axis.Ppu = ppu;
            Axis.PpuDenominator = den;
            AxisCalibration.Save(Axis.OpenedAs, ppu, den);
            ReadPpuIntoUi(log: false);
            ReadProfileIntoUi(log: false);
            ResetCalibration();
            _servo.Log($"PPU {ppu} / {den} saved as the calibration of {Axis.OpenedAs} in {AxisCalibration.FilePath}");
        });
    }

    private void ReadPpu_Click(object sender, RoutedEventArgs e)
    {
        if (RequireAxis()) Guarded("Read PPU", () => ReadPpuIntoUi(log: true));
    }

    private void ReadPpuIntoUi(bool log)
    {
        PpuBox.Text = Axis.Ppu.ToString(Inv);
        PpuDenominatorBox.Text = Axis.PpuDenominator.ToString(Inv);
        ShowUnits();
        if (log) _servo.Log($"PPU read: {PpuBox.Text} / {PpuDenominatorBox.Text}");
    }

    /// <summary>mm when the axis runs on the PPU saved for it in axis-units.txt, else revolutions (user units).</summary>
    private void ShowUnits()
    {
        bool mm = Axis.IsOpen && AxisCalibration.TryGet(Axis.OpenedAs, out uint ppu, out uint den) && Axis.Ppu == ppu && Axis.PpuDenominator == den;
        JogStepLabel.Text = mm ? "Step (mm)" : "Step";
        QuickStatusGroup.Header = mm ? "Current status (mm)" : "Current status";
        PtpNoteText.Text = mm
            ? "Units are mm (calibrated PPU): position in mm, velocity in mm/s, acc / dec in mm/s². Servo must be ON before moving."
            : "Values are in user units set by the PPU on the Axis / Status tab (not calibrated: see Distance calibration). With PPU 8388608 one unit is one motor revolution. Servo must be ON before moving.";
    }

    private void ServoOn_Click(object sender, RoutedEventArgs e)
    {
        if (RequireAxis()) Guarded("Servo ON", () => { Axis.SetServoOn(true); _servo.Log("Servo ON command sent - " + ServoSystem.AxisLabel(Axis)); });
    }

    private void ServoOff_Click(object sender, RoutedEventArgs e)
    {
        if (RequireAxis()) Guarded("Servo OFF", () => { Axis.SetServoOn(false); _servo.Log("Servo OFF command sent - " + ServoSystem.AxisLabel(Axis)); });
    }

    private void ResetError_Click(object sender, RoutedEventArgs e)
    {
        if (RequireAxis()) Guarded("Reset error", () => { Axis.ResetError(); _servo.Log("Reset error command sent"); });
    }

    private void EStop_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireAxis()) return;
        Guarded("Emergency stop", () =>
        {
            Axis.StopEmergency();
            _servo.Log("Emergency stop command sent");
            RestoreLimitsIfSuspended();
        });
    }

    private void AutoRefresh_Click(object sender, RoutedEventArgs e) => _statusFailures = 0;

    // ------------------------------------------------------------------ 3. Jog / PTP

    private void ApplyJog_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireAxis()) return;
        Guarded("Apply jog", () =>
        {
            SpeedProfile p = Axis.ReadSpeedProfile();
            p.VelHigh = ParseDouble(JogVelBox, "Jog velocity");
            p.Acc = ParseDouble(JogAccBox, "Jog acc");
            p.Dec = ParseDouble(JogDecBox, "Jog dec");
            Axis.ApplySpeedProfile(p);
            VelHighBox.Text = Num(p.VelHigh);
            AccBox.Text = Num(p.Acc);
            DecBox.Text = Num(p.Dec);
            _servo.Log($"Jog set - vel {Num(p.VelHigh)}, acc {Num(p.Acc)}, dec {Num(p.Dec)}");
        });
    }

    private void JogMode_Changed(object sender, RoutedEventArgs e)
    {
        if (JogStepBox == null) return;
        bool step = JogStepRadio.IsChecked == true;
        JogStepBox.IsEnabled = step;
        JogStepLabel.IsEnabled = step;
        JogNegButton.Content = step ? "◀  Step -" : "◀  Jog -";
        JogPosButton.Content = step ? "Step +  ▶" : "Jog +  ▶";
        JogHintText.Text = (step
            ? "Each click moves exactly one Step (relative to the command position)."
            : "Hold a Jog button to move; release it to decelerate and stop.") + " Jog shares Vel high / Acc / Dec with PTP.";
    }

    private void JogPos_Down(object sender, MouseButtonEventArgs e) => StartJog(positive: true);
    private void JogNeg_Down(object sender, MouseButtonEventArgs e) => StartJog(positive: false);

    private void StartJog(bool positive)
    {
        if (!RequireAxis()) return;
        if (JogStepRadio.IsChecked == true)
        {
            Guarded(positive ? "Step +" : "Step -", () =>
            {
                double step = ParseDouble(JogStepBox, "Step");
                if (step <= 0) throw new FormatException("Step must be greater than 0");
                AxisState state = Axis.State;
                if (state != AxisState.STA_AX_READY)
                {
                    _servo.Log($"Step ignored - the axis is {state} (wait until READY)");
                    return;
                }
                double distance = positive ? step : -step;
                Axis.MoveRelative(distance);
                _servo.Log(string.Format(Inv, "Step {0:+0.######;-0.######}", distance));
            });
            return;
        }
        Guarded(positive ? "Jog +" : "Jog -", () =>
        {
            Axis.MoveVelocity(positive);
            _jogging = true;
            _servo.Log(positive ? "Jog positive started" : "Jog negative started");
        });
    }

    private void Jog_Up(object sender, MouseButtonEventArgs e) => StopJog();
    private void Jog_LostCapture(object sender, MouseEventArgs e) => StopJog();

    /// <summary>Releasing a continuous jog button (or the mouse leaving it captured) decelerates; a step needs nothing.</summary>
    private void StopJog()
    {
        if (!_jogging) return;
        _jogging = false;
        try
        {
            Axis.StopDecelerate();
            _servo.Log("Jog released - decelerating to stop");
        }
        catch (Exception ex)
        {
            _servo.Log("Failed to stop the jog: " + ex.Message);
        }
    }

    private void ApplyProfile_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireAxis()) return;
        Guarded("Apply speed profile", () =>
        {
            var p = new SpeedProfile
            {
                VelLow = ParseDouble(VelLowBox, "Vel low"),
                VelHigh = ParseDouble(VelHighBox, "Vel high"),
                Acc = ParseDouble(AccBox, "Acc"),
                Dec = ParseDouble(DecBox, "Dec"),
                Jerk = ParseDouble(JerkBox, "Jerk")
            };
            Axis.ApplySpeedProfile(p);
            _servo.Log($"Profile set - vel low {Num(p.VelLow)}, vel high {Num(p.VelHigh)}, acc {Num(p.Acc)}, dec {Num(p.Dec)}, jerk {Num(p.Jerk)}");
        });
    }

    private void ReadProfile_Click(object sender, RoutedEventArgs e)
    {
        if (RequireAxis()) Guarded("Read speed profile", () => ReadProfileIntoUi(log: true));
    }

    private void ReadProfileIntoUi(bool log)
    {
        SpeedProfile p = Axis.ReadSpeedProfile();
        VelLowBox.Text = Num(p.VelLow);
        VelHighBox.Text = Num(p.VelHigh);
        AccBox.Text = Num(p.Acc);
        DecBox.Text = Num(p.Dec);
        JerkBox.Text = Num(p.Jerk);
        JogVelBox.Text = VelHighBox.Text;
        JogAccBox.Text = AccBox.Text;
        JogDecBox.Text = DecBox.Text;
        if (log) _servo.Log($"Profile read - vel low {Num(p.VelLow)}, vel high {Num(p.VelHigh)}, acc {Num(p.Acc)}, dec {Num(p.Dec)}, jerk {Num(p.Jerk)}");
    }

    private void Move_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireAxis()) return;
        Guarded("Move", () =>
        {
            double target = ParseDouble(TargetBox, "Target position");
            if (AbsoluteRadio.IsChecked == true)
            {
                Axis.MoveAbsolute(target);
                _servo.Log("MoveAbs to " + Num(target));
            }
            else
            {
                Axis.MoveRelative(target);
                _servo.Log("MoveRel by " + Num(target));
            }
        });
    }

    private void StopDec_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireAxis()) return;
        Guarded("Decelerate stop", () =>
        {
            Axis.StopDecelerate();
            _servo.Log("Decelerate stop command sent");
            RestoreLimitsIfSuspended();
        });
    }

    private void SetZero_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireAxis()) return;
        Guarded("Set position to zero", () =>
        {
            Axis.SetCommandPosition(0);
            Axis.SetActualPosition(0);
            _servo.Log("Command and actual position set to 0");
            ResetCalibration();
        });
    }

    // ---- distance calibration: mark, move one way, measure, PPU = pulses moved / mm measured

    private void CalMark_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireAxis()) return;
        Guarded("Mark calibration start", () =>
        {
            _calStartPpu = Axis.Ppu;
            _calStartDen = Axis.PpuDenominator;
            _calStartPos = Axis.ActualPosition;
            _calMarked = true;
            CalApplyButton.IsEnabled = false;
            CalStartText.Text = "Start: " + _calStartPos.ToString("0.######", Inv);
            CalMovedText.Text = "Moved: 0";
            _servo.Log(string.Format(Inv, "Calibration start marked at actual position {0} (PPU {1} / {2})", _calStartPos, _calStartPpu, _calStartDen));
        });
    }

    private void CalCalc_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireAxis()) return;
        Guarded("Calculate calibration", () =>
        {
            if (!_calMarked) throw new InvalidOperationException("Press \"1. Mark start\" before moving");
            if (Axis.Ppu != _calStartPpu || Axis.PpuDenominator != _calStartDen)
                throw new InvalidOperationException("The PPU changed after Mark start - mark again and repeat the move");
            double measured = ParseDouble(CalMeasuredBox, "Measured (mm)");
            if (measured <= 0) throw new FormatException("The measured distance must be greater than 0 mm");

            double units = Math.Abs(Axis.ActualPosition - _calStartPos);
            double pulses = units * _calStartPpu / _calStartDen;
            if (pulses < 1000) throw new InvalidOperationException("The axis has barely moved - move a longer distance, then Calculate");
            double pulsesPerMm = pulses / measured;
            double gear = ReadDriveGearRatio(out string gearText);
            double revs = pulses * gear / Sv630n.EncoderPulsesPerRevolution;
            _calNew = AxisCalibration.ChoosePpu(pulsesPerMm);
            CalApplyButton.IsEnabled = true;
            CalResultText.Text = string.Format(Inv,
                "Motor turned {0:0.####} rev for {1} mm (drive gear {2})\n-> mm per motor rev = {3:0.####}\n-> {4:0.###} pulse/mm  ->  PPU {5} / {6}  (1 unit = 1 mm)",
                revs, measured, gearText, measured / revs, pulsesPerMm, _calNew.Ppu, _calNew.Denominator);
            _servo.Log(string.Format(Inv, "Calibration: moved {0:0.######} units = {1:0} pulses = {2:0.####} rev, measured {3} mm", units, pulses, revs, measured));
            _servo.Log(string.Format(Inv, "  drive gear {0}, {1:0.####} mm per motor rev, {2:0.###} pulse/mm, suggested PPU {3} / {4}", gearText, measured / revs, pulsesPerMm, _calNew.Ppu, _calNew.Denominator));
        });
    }

    /// <summary>The drive's electronic gear (0x6091 motor revolutions : shaft revolutions); 1:1 when it cannot be read.</summary>
    private double ReadDriveGearRatio(out string text)
    {
        try
        {
            ushort slave = SdoSlave();
            uint motor = Convert.ToUInt32(_servo.Master.ReadSdo(Ring, slave, 0x6091, 1, CoeType.U32), Inv);
            uint shaft = Convert.ToUInt32(_servo.Master.ReadSdo(Ring, slave, 0x6091, 2, CoeType.U32), Inv);
            if (motor == 0 || shaft == 0) throw new InvalidOperationException("the gear ratio is 0");
            text = motor + ":" + shaft;
            return (double)motor / shaft;
        }
        catch (Exception ex)
        {
            _servo.Log("Cannot read the drive gear 0x6091 (" + ex.Message + ") - assuming 1:1");
            text = "1:1 assumed";
            return 1;
        }
    }

    private void CalApply_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireAxis()) return;
        if (MessageBox.Show(Window.GetWindow(this),
                $"Set PPU = {_calNew.Ppu} / {_calNew.Denominator} so that 1 unit = 1 mm?\n\nAfter this, positions, Step, Vel and Acc are all in mm (mm/s, mm/s²).\nCheck the speed values before moving again.",
                "Apply calibrated PPU", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        Guarded("Apply calibrated PPU", () =>
        {
            Axis.Ppu = _calNew.Ppu;
            Axis.PpuDenominator = _calNew.Denominator;
            AxisCalibration.Save(Axis.OpenedAs, _calNew.Ppu, _calNew.Denominator);
            ReadPpuIntoUi(log: false);
            ReadProfileIntoUi(log: false);
            _servo.Log("Calibrated PPU applied - 1 unit = 1 mm. Saved to " + AxisCalibration.FilePath + ", applied on every open");
            ResetCalibration();
        });
    }

    private void ResetCalibration()
    {
        _calMarked = false;
        CalApplyButton.IsEnabled = false;
        CalStartText.Text = "Start: -";
        CalMovedText.Text = "Moved: -";
    }

    // ------------------------------------------------------------------ 4. Homing

    private void SelectHomingMethod(int method)
    {
        var items = (List<Choice<int>>)HomeMethodCombo.ItemsSource;
        int index = items.FindIndex(c => c.Value == method);
        HomeMethodCombo.SelectedIndex = index >= 0 ? index : 0;
    }

    private void WriteHoming_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireAxis() || HomeMethodCombo.SelectedItem is not Choice<int> method) return;
        Guarded("Write homing parameters", () =>
        {
            WriteHomingParameters(method.Value);
            _servo.Log($"Homing parameters written - method {method.Value}, vel high {HomeVelHighBox.Text}, vel low {HomeVelLowBox.Text}, acc {HomeAccBox.Text}, offset {HomeOffsetBox.Text}");
        });
    }

    /// <summary>Through the card's PAR_AxCiA402Home* when it has them, else straight into the drive's objects by SDO.</summary>
    private void WriteHomingParameters(int method)
    {
        double velHigh = ParseDouble(HomeVelHighBox, "Switch search velocity");
        double velLow = ParseDouble(HomeVelLowBox, "Zero search velocity");
        double acc = ParseDouble(HomeAccBox, "Homing acc");
        int offset = (int)ParseDouble(HomeOffsetBox, "Home offset");
        try
        {
            Axis.ApplyCia402HomingParameters(method, velHigh, velLow, acc, offset);
            return;
        }
        catch (MotionException ex) when (ex.Code == MotionException.PropertyNotSupported)
        {
            _servo.Log("The card does not support PAR_AxCiA402Home* - writing the homing objects to the drive by SDO");
        }
        double pulsesPerUnit = (double)Axis.Ppu / Axis.PpuDenominator;
        uint search = ToDrivePulses(velHigh, pulsesPerUnit, "Switch search velocity");
        uint zero = ToDrivePulses(velLow, pulsesPerUnit, "Zero search velocity");
        uint accPulses = ToDrivePulses(acc, pulsesPerUnit, "Homing acc");
        ushort slave = SdoSlave();
        _servo.Master.WriteSdo(Ring, slave, 0x6098, 0, CoeType.I8, (sbyte)method);
        _servo.Master.WriteSdo(Ring, slave, 0x6099, 1, CoeType.U32, search);
        _servo.Master.WriteSdo(Ring, slave, 0x6099, 2, CoeType.U32, zero);
        _servo.Master.WriteSdo(Ring, slave, 0x609A, 0, CoeType.U32, accPulses);
        _servo.Master.WriteSdo(Ring, slave, 0x607C, 0, CoeType.I32, offset);
        _servo.Log($"  SDO: 0x6098={method}, 0x6099:01={search}, 0x6099:02={zero}, 0x609A={accPulses} (pulse/s, pulse/s²), 0x607C={offset}");
    }

    private static uint ToDrivePulses(double value, double pulsesPerUnit, string field)
    {
        double pulses = Math.Round(value * pulsesPerUnit);
        if (pulses < 1 || pulses > uint.MaxValue)
            throw new FormatException(string.Format(Inv, "\"{0}\" = {1} is out of range for the drive ({2} pulse)", field, value, pulses));
        return (uint)pulses;
    }

    private void ReadHoming_Click(object sender, RoutedEventArgs e) => Guarded("Read homing parameters from the drive", () =>
    {
        ushort slave = SdoSlave();
        object method = _servo.Master.ReadSdo(Ring, slave, 0x6098, 0, CoeType.I8);
        object search = _servo.Master.ReadSdo(Ring, slave, 0x6099, 1, CoeType.U32);
        object zero = _servo.Master.ReadSdo(Ring, slave, 0x6099, 2, CoeType.U32);
        object acc = _servo.Master.ReadSdo(Ring, slave, 0x609A, 0, CoeType.U32);
        object offset = _servo.Master.ReadSdo(Ring, slave, 0x607C, 0, CoeType.I32);
        _servo.Log($"Homing values read from slave {slave} (raw drive units, not user units):");
        _servo.Log($"  0x6098 homing method     = {method}");
        _servo.Log($"  0x6099:01 speed search   = {search}");
        _servo.Log($"  0x6099:02 speed zero     = {zero}");
        _servo.Log($"  0x609A homing accel      = {acc}");
        _servo.Log($"  0x607C home offset       = {offset}");
        SelectHomingMethod(Convert.ToInt32(method, Inv));
        HomeOffsetBox.Text = Convert.ToString(offset, Inv);
    });

    private void StartHoming_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireAxis()) return;
        if (HomeMethodCombo.SelectedItem is not Choice<int> method || HomeDirCombo.SelectedItem is not Choice<HomeDir> dir)
        {
            Warn("No homing method or direction selected");
            return;
        }
        bool servoOn;
        try { servoOn = Axis.IsServoOn; }
        catch (Exception) { servoOn = false; }
        if (!servoOn && method.Value != 37
            && MessageBox.Show(Window.GetWindow(this), "The axis is not Servo ON - most homing methods need it first.\nStart homing anyway?",
                "Confirm", MessageBoxButton.YesNo, MessageBoxImage.Exclamation) != MessageBoxResult.Yes) return;
        Guarded("Start homing", () =>
        {
            uint mode = ServoAxis.Cia402HomeModeFor(method.Value);
            StartHomingWithLimitsSuspended(mode, dir.Value);
            _servo.Log($"Homing started - CiA402 method {method.Value} (API value {mode}), direction {dir.Text}");
        });
    }

    private void OrgReadDi_Click(object sender, RoutedEventArgs e) => Guarded("Read DI setup", () =>
    {
        ushort slave = SdoSlave();
        _servo.Log($"Drive DI setup (H03) of slave {slave}:");
        for (int di = 1; di <= Sv630n.DiCount; di++)
        {
            int function = Convert.ToInt32(_servo.Master.ReadSdo(Ring, slave, Sv630n.DiParameterIndex, Sv630n.DiFunctionSubIndex(di), CoeType.U16), Inv);
            int logic = Convert.ToInt32(_servo.Master.ReadSdo(Ring, slave, Sv630n.DiParameterIndex, Sv630n.DiLogicSubIndex(di), CoeType.U16), Inv);
            _servo.Log($"  DI{di}: function {function}{Sv630n.DiFunctionName(function)}, logic {logic}");
            switch (function)
            {
                case Sv630n.FunInNegativeLimit: ShowDi(OrgDiLmtNCombo, OrgLogLmtNCombo, di, logic); break;
                case Sv630n.FunInHomeSwitch: ShowDi(OrgDiHomeCombo, OrgLogHomeCombo, di, logic); break;
                case Sv630n.FunInPositiveLimit: ShowDi(OrgDiLmtPCombo, OrgLogLmtPCombo, di, logic); break;
            }
        }
    });

    private static void ShowDi(ComboBox di, ComboBox logic, int number, int logicValue)
    {
        di.SelectedIndex = number - 1;
        if (logicValue >= 0 && logicValue < logic.Items.Count) logic.SelectedIndex = logicValue;
    }

    /// <summary>
    /// The three sensors onto the DIs chosen: any other DI holding one of their functions is cleared first, so a
    /// function is never on two DIs.
    /// </summary>
    private void OrgWriteDi_Click(object sender, RoutedEventArgs e)
    {
        int diN = OrgDiLmtNCombo.SelectedIndex + 1, diH = OrgDiHomeCombo.SelectedIndex + 1, diP = OrgDiLmtPCombo.SelectedIndex + 1;
        if (diN == diH || diN == diP || diH == diP)
        {
            Warn("Each sensor must use a different DI");
            return;
        }
        bool servoOn;
        try { servoOn = Axis.IsOpen && Axis.IsServoOn; }
        catch (Exception) { servoOn = false; }
        if (servoOn && MessageBox.Show(Window.GetWindow(this),
                "The axis is Servo ON. Changing the limit inputs while enabled can stop or release the axis.\nServo OFF first is recommended. Write anyway?",
                "Confirm", MessageBoxButton.YesNo, MessageBoxImage.Exclamation) != MessageBoxResult.Yes) return;
        Guarded("Write DI setup", () =>
        {
            ushort slave = SdoSlave();
            ushort index = Sv630n.DiParameterIndex;
            var wanted = new Dictionary<int, (ushort Function, ushort Logic)>
            {
                [diN] = (Sv630n.FunInNegativeLimit, (ushort)OrgLogLmtNCombo.SelectedIndex),
                [diH] = (Sv630n.FunInHomeSwitch, (ushort)OrgLogHomeCombo.SelectedIndex),
                [diP] = (Sv630n.FunInPositiveLimit, (ushort)OrgLogLmtPCombo.SelectedIndex)
            };
            for (int di = 1; di <= Sv630n.DiCount; di++)
            {
                if (wanted.ContainsKey(di)) continue;
                int function = Convert.ToInt32(_servo.Master.ReadSdo(Ring, slave, index, Sv630n.DiFunctionSubIndex(di), CoeType.U16), Inv);
                if (function is Sv630n.FunInNegativeLimit or Sv630n.FunInHomeSwitch or Sv630n.FunInPositiveLimit)
                {
                    _servo.Master.WriteSdo(Ring, slave, index, Sv630n.DiFunctionSubIndex(di), CoeType.U16, (ushort)0);
                    _servo.Log($"  DI{di}: cleared function {function}{Sv630n.DiFunctionName(function)}");
                }
            }
            foreach ((int di, (ushort function, ushort logic)) in wanted)
            {
                int before = Convert.ToInt32(_servo.Master.ReadSdo(Ring, slave, index, Sv630n.DiFunctionSubIndex(di), CoeType.U16), Inv);
                if (before != 0 && before != function) _servo.Log($"  DI{di}: replacing function {before} - that function is no longer on any DI");
                _servo.Master.WriteSdo(Ring, slave, index, Sv630n.DiFunctionSubIndex(di), CoeType.U16, function);
                _servo.Master.WriteSdo(Ring, slave, index, Sv630n.DiLogicSubIndex(di), CoeType.U16, logic);
                _servo.Log($"  DI{di} <- function {function}{Sv630n.DiFunctionName(function)}, logic {logic}");
            }
            _servo.Log("DI setup written. Test each sensor by hand - if the lamps do not react, power-cycle the drive");
        });
    }

    private void OrgRead60FD_Click(object sender, RoutedEventArgs e) => Guarded("Read 0x60FD", () =>
    {
        uint di = Convert.ToUInt32(_servo.Master.ReadSdo(Ring, SdoSlave(), 0x60FD, 0, CoeType.U32), Inv);
        _servo.Log(string.Format("0x60FD = 0x{0:X8}  |  Limit- {1}  Home {2}  Limit+ {3}", di,
            (di & Sv630n.Di60FDNegLimit) != 0 ? "ON" : "off", (di & Sv630n.Di60FDHome) != 0 ? "ON" : "off", (di & Sv630n.Di60FDPosLimit) != 0 ? "ON" : "off"));
    });

    private void OrgHome_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireAxis() || OrgSearchCombo.SelectedItem is not Choice<(int Method, HomeDir Dir)> search) return;
        Guarded("Go Origin", () =>
        {
            if (!Axis.IsServoOn) throw new InvalidOperationException("Servo is OFF - press Servo ON first");
            uint io = Axis.MotionIo;
            if ((io & (uint)Ax_Motion_IO.AX_MOTION_IO_LMTN) != 0 && (io & (uint)Ax_Motion_IO.AX_MOTION_IO_LMTP) != 0)
                throw new InvalidOperationException("Limit - and Limit + are both ON - check the sensor wiring / logic before homing");
            SelectHomingMethod(search.Value.Method);
            WriteHomingParameters(search.Value.Method);
            StartHomingWithLimitsSuspended(ServoAxis.Cia402HomeModeFor(search.Value.Method), search.Value.Dir);
            OrgStatusText.Foreground = (Brush)FindResource("TextBrush");
            OrgStatusText.Text = "Searching for the home sensor...";
            _servo.Log($"Go Origin - CiA402 method {search.Value.Method}, search vel {HomeVelHighBox.Text}, zero vel {HomeVelLowBox.Text}");
        });
    }

    private void OrgGoZero_Click(object sender, RoutedEventArgs e)
    {
        if (RequireAxis()) Guarded("Move to 0", () => { Axis.MoveAbsolute(0); _servo.Log("MoveAbs to 0 (origin)"); });
    }

    private void StartHomingWithLimitsSuspended(uint homeMode, HomeDir dir)
    {
        _servo.SuspendLimits(Axis);
        try
        {
            Axis.StartHome(homeMode, dir);
        }
        catch
        {
            RestoreLimitsIfSuspended();
            throw;
        }
        _homingActive = true;
        _homingSeen = false;
        _homingWaitTicks = 0;
    }

    private void RestoreLimitsIfSuspended()
    {
        try { _servo.RestoreLimits(); }
        catch (Exception ex) { _servo.Log("Failed to restore the limit stop: " + ex.Message); }
    }

    /// <summary>
    /// While the card's limit stop is off for a homing: a limit that comes on on the side the axis is NOT moving to
    /// means the limit inputs are swapped against the motor direction, and the axis would run on past the real one.
    /// </summary>
    private void GuardLimitDirection(uint io, double actual)
    {
        uint prevIo = _prevIo;
        double moved = double.IsNaN(_prevActual) ? 0 : actual - _prevActual;
        _prevIo = io;
        _prevActual = actual;
        if (!_servo.LimitsSuspended) return;

        bool posOn = (io & (uint)Ax_Motion_IO.AX_MOTION_IO_LMTP) != 0 && (prevIo & (uint)Ax_Motion_IO.AX_MOTION_IO_LMTP) == 0;
        bool negOn = (io & (uint)Ax_Motion_IO.AX_MOTION_IO_LMTN) != 0 && (prevIo & (uint)Ax_Motion_IO.AX_MOTION_IO_LMTN) == 0;
        string? wrong = posOn && moved < 0 ? "Limit + turned ON while moving NEGATIVE"
            : negOn && moved > 0 ? "Limit - turned ON while moving POSITIVE" : null;
        if (wrong == null) return;

        try { Axis.StopEmergency(); }
        catch (Exception ex) { _servo.Log("E-Stop failed: " + ex.Message); }
        _homingActive = false;
        RestoreLimitsIfSuspended();
        OrgStatusText.Foreground = (Brush)FindResource("RedBrush");
        OrgStatusText.Text = "STOPPED - the limit wiring does not match the motor direction";
        _servo.Log("EMERGENCY STOP: " + wrong + ". The limit DIs are swapped against the motor direction -");
        _servo.Log("  swap the Limit - / Limit + DI selection and Write DI setup, then test with Step before homing again");
    }

    private void WatchHoming(AxisState state, double actual)
    {
        if (!_homingActive) return;
        if (state == AxisState.STA_AX_HOMING)
        {
            _homingSeen = true;
            return;
        }
        // not homing (yet): wait 3 s for it to start, unless it has already run or failed
        if (!_homingSeen && state != AxisState.STA_AX_ERROR_STOP && ++_homingWaitTicks < 30) return;

        _homingActive = false;
        RestoreLimitsIfSuspended();
        if (state == AxisState.STA_AX_READY)
        {
            OrgStatusText.Foreground = (Brush)FindResource("GreenBrush");
            OrgStatusText.Text = $"Origin found {DateTime.Now:HH:mm:ss} - position {actual.ToString("0.####", Inv)}";
            _servo.Log("Homing finished - actual position " + actual.ToString("0.######", Inv));
        }
        else
        {
            OrgStatusText.Foreground = (Brush)FindResource("RedBrush");
            OrgStatusText.Text = "Homing failed - axis state " + state;
            _servo.Log($"Homing ended in state {state} - check the sensors, the limits and the drive fault code");
        }
    }

    // ------------------------------------------------------------------ 5. SDO / PDO

    /// <summary>The slave the SDO tab, the homing and the DI setup talk to.</summary>
    private ushort SdoSlave() => ParseUInt16(SdoSlaveIdBox, "Slave ID");

    private void QuickObject_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (QuickObjectCombo.SelectedItem is not CoeObject obj) return;
        IndexBox.Text = $"0x{obj.Index:X4}";
        SubIndexBox.Text = $"0x{obj.SubIndex:X2}";
        CoeTypeCombo.SelectedItem = obj.Type;
    }

    private void FillFromH_Click(object sender, RoutedEventArgs e) => Guarded("Convert the H parameter to an index", () =>
    {
        int group = ParseUInt16(HGroupBox, "H group");
        int offset = ParseUInt16(HOffsetBox, "H offset");
        ushort index = Sv630n.IndexForParameterGroup(group);
        ushort sub = Sv630n.SubIndexForParameterOffset(offset);
        IndexBox.Text = $"0x{index:X4}";
        SubIndexBox.Text = $"0x{sub:X2}";
        _servo.Log($"H{group:00}-{offset:00}  ->  0x{index:X4}:{sub:X2}");
    });

    private void SdoRead_Click(object sender, RoutedEventArgs e) => AccessObject("Read SDO", read: true, pdo: false);
    private void SdoWrite_Click(object sender, RoutedEventArgs e) => AccessObject("Write SDO", read: false, pdo: false);
    private void PdoRead_Click(object sender, RoutedEventArgs e) => AccessObject("Read PDO", read: true, pdo: true);
    private void PdoWrite_Click(object sender, RoutedEventArgs e) => AccessObject("Write PDO", read: false, pdo: true);

    private void AccessObject(string op, bool read, bool pdo)
    {
        ushort slave, index, sub;
        CoeType type;
        try
        {
            slave = SdoSlave();
            index = ParseUInt16(IndexBox, "Index");
            sub = ParseUInt16(SubIndexBox, "SubIndex");
            type = (CoeType)CoeTypeCombo.SelectedItem;
        }
        catch (Exception ex)
        {
            Fail(op, ex, showDialog: true);
            return;
        }

        string typed = ValueBox.Text;
        try
        {
            if (read)
            {
                object value = pdo ? _servo.Master.ReadPdo(Ring, slave, index, sub, type) : _servo.Master.ReadSdo(Ring, slave, index, sub, type);
                string shown = CoeTypeInfo.Format(type, value);
                ValueBox.Text = Convert.ToString(value, Inv) ?? "";
                SdoResultText.Text = shown;
                AddHistory(op, index, sub, type, shown, "OK");
                _servo.Log($"{op} slave {slave} 0x{index:X4}:{sub:X2} = {shown}");
                return;
            }
            object parsed = CoeTypeInfo.Parse(type, typed);
            if (pdo) _servo.Master.WritePdo(Ring, slave, index, sub, type, parsed);
            else _servo.Master.WriteSdo(Ring, slave, index, sub, type, parsed);
            string written = CoeTypeInfo.Format(type, parsed);
            SdoResultText.Text = "Write OK";
            AddHistory(op, index, sub, type, written, "OK");
            _servo.Log($"{op} slave {slave} 0x{index:X4}:{sub:X2} <- {written}");
        }
        catch (Exception ex)
        {
            SdoResultText.Text = "Failed";
            AddHistory(op, index, sub, type, typed, ex.Message);
            Fail(op, ex, showDialog: true);
        }
    }

    private void AddHistory(string op, ushort index, ushort sub, CoeType type, string value, string result)
    {
        _sdoHistory.Insert(0, new SdoHistoryRow(DateTime.Now.ToString("HH:mm:ss.fff", Inv), op, $"0x{index:X4}", $"0x{sub:X2}", type.ToString(), value, result));
        while (_sdoHistory.Count > 300) _sdoHistory.RemoveAt(_sdoHistory.Count - 1);
    }

    // ------------------------------------------------------------------ status, every 100 ms

    private void StatusTick()
    {
        if (AutoRefreshCheck.IsChecked != true || _servo.Busy || !_servo.Master.IsOpen) return;

        if (IsVisible && RunTab.IsSelected)
        {
            foreach (AxisRow row in _axisRows) row.Refresh();
        }

        if (!Axis.IsOpen)
        {
            ClearAxisStatus();
            return;
        }
        try
        {
            double cmd = Axis.CommandPosition;
            double act = Axis.ActualPosition;
            double vel = Axis.CommandVelocity;
            AxisState state = Axis.State;
            uint io = Axis.MotionIo;

            // these two run whatever page is shown: they end a homing and guard the limits
            GuardLimitDirection(io, act);
            WatchHoming(state, act);

            if (IsVisible)
            {
                CmdPosText.Text = cmd.ToString("0.######", Inv);
                ActPosText.Text = act.ToString("0.######", Inv);
                CmdVelText.Text = vel.ToString("0.######", Inv);
                AxStateText.Text = state.ToString();
                OpenedAsText.Text = ServoSystem.AxisLabel(Axis);
                QuickCmdText.Text = CmdPosText.Text;
                QuickActText.Text = ActPosText.Text;
                QuickStateText.Text = state.ToString();
                HomingStateText.Text = state == AxisState.STA_AX_HOMING ? "Homing..." : "Axis state: " + state;
                bool on = (io & (uint)Ax_Motion_IO.AX_MOTION_IO_SVON) != 0;
                SvOnText.Text = on ? "ON" : "OFF";
                SvOnText.Foreground = on ? (Brush)FindResource("GreenBrush") : (Brush)FindResource("TextBrush");
                UpdateLamps(io);
                UpdateCia402Status();
                if (_calMarked) CalMovedText.Text = "Moved: " + (act - _calStartPos).ToString("0.######", Inv) + " units";
            }
            _statusFailures = 0;
        }
        catch (Exception ex)
        {
            _statusFailures++;
            if (_statusFailures == 1 || _statusFailures % 20 == 0) _servo.Log("Failed to read the axis status: " + ex.Message);
            if (_statusFailures >= 50)
            {
                AutoRefreshCheck.IsChecked = false;
                _servo.Log("Auto-refresh stopped after repeated status read failures - check the connection and reopen");
            }
        }
    }

    private void UpdateCia402Status()
    {
        try
        {
            ushort sw = Axis.StatusWord;
            StatusWordText.Text = $"0x{sw:X4}";
            CiaStateText.Text = Sv630n.DescribeStatusWord(sw);
        }
        catch (Exception)
        {
            StatusWordText.Text = "Not supported";
            CiaStateText.Text = "-";
        }
        try { ControlWordText.Text = $"0x{Axis.ControlWord:X4}"; }
        catch (Exception) { ControlWordText.Text = "Not supported"; }
        try
        {
            int mode = Axis.OperationMode;
            OpModeText.Text = $"{mode} - {Sv630n.OperationModeName(mode)}";
        }
        catch (Exception) { OpModeText.Text = "Not supported"; }
        try
        {
            uint error = Axis.AxisErrorCode;
            AxErrorText.Text = error == 0 ? "0 (OK)" : $"0x{error:X8}";
            AxErrorText.Foreground = error == 0 ? (Brush)FindResource("TextBrush") : (Brush)FindResource("RedBrush");
        }
        catch (Exception) { AxErrorText.Text = "Not supported"; }
    }

    private void UpdateLamps(uint io)
    {
        foreach ((TextBlock lamp, Ax_Motion_IO bit) in _lamps)
        {
            Brush back = (io & (uint)bit) == 0 ? LampOff : ((uint)bit & AlarmBits) != 0 ? LampAlarm : LampOn;
            if (!ReferenceEquals(lamp.Background, back)) lamp.Background = back;
        }
    }

    private void ClearAxisStatus()
    {
        foreach (TextBlock t in new[] { CmdPosText, ActPosText, CmdVelText, AxStateText, SvOnText, StatusWordText, CiaStateText,
                     ControlWordText, OpModeText, AxErrorText, OpenedAsText, QuickCmdText, QuickActText, QuickStateText })
        {
            t.Text = "-";
        }
        SvOnText.Foreground = (Brush)FindResource("TextBrush");
        AxErrorText.Foreground = (Brush)FindResource("TextBrush");
        UpdateLamps(0);
    }

    // ------------------------------------------------------------------ Run (MAIN)

    private void RefreshModelLists()
    {
        List<string> names;
        try
        {
            names = _servo.Store.ListNames();
        }
        catch (Exception ex)
        {
            _servo.Log("Cannot read the model list: " + ex.Message);
            return;
        }
        string? run = RunModelCombo.SelectedItem as string;
        string? edit = EditModelCombo.SelectedItem as string;
        RunModelCombo.ItemsSource = names;
        EditModelCombo.ItemsSource = names.ToList();
        if (run != null && names.Contains(run)) RunModelCombo.SelectedItem = run;
        if (edit != null && names.Contains(edit)) EditModelCombo.SelectedItem = edit;
    }

    private void ReloadModels_Click(object sender, RoutedEventArgs e)
    {
        RefreshModelLists();
        _servo.Log("Model list read again from " + _servo.Store.Directory);
    }

    private void RunModelCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) => LoadRunModel();

    private void LoadRunModel()
    {
        if (RunModelCombo.SelectedItem is not string name) return;
        try
        {
            _runModel = _servo.Store.Load(name);
        }
        catch (Exception ex)
        {
            _runModel = null;
            ModelSummaryText.Text = "Cannot load the model: " + ex.Message;
            PopulateRunSteps();
            return;
        }
        PopulateRunSteps();
        List<int> used = _runModel.UsedSlaveIds();
        ModelSummaryText.Text = $"{_runModel.Steps.Count} step(s) · {_runModel.LoopCount} loop(s) · uses " +
                                (used.Count == 0 ? "no axis" : string.Join(", ", used.Select(ServoSystem.AxisName))) +
                                (_runModel.HomeBeforeStart ? " · Home before start" : "");
    }

    private void PopulateRunSteps()
    {
        _runSteps.Clear();
        if (_runModel == null) return;
        for (int i = 0; i < _runModel.Steps.Count; i++) _runSteps.Add(new RunStepRow(i + 1, _runModel.Steps[i]));
        _shownLoop = 0;
    }

    private void ClearStepStatus()
    {
        foreach (RunStepRow row in _runSteps) row.Mark("", Brushes.Transparent);
        _shownLoop = 0;
    }

    private void MarkStepProgress(int loop, int totalLoops, int stepIndex)
    {
        if (stepIndex < 1 || stepIndex > _runSteps.Count) return;
        if (loop != _shownLoop)
        {
            ClearStepStatus();
            _shownLoop = loop;
        }
        for (int i = 0; i < _runSteps.Count; i++)
        {
            if (i < stepIndex - 1) _runSteps[i].Mark("done", StepDone);
            else if (i == stepIndex - 1)
            {
                _runSteps[i].Mark(totalLoops > 1 ? $"running (loop {loop}/{totalLoops})" : "running", StepRunning);
                RunStepsGrid.ScrollIntoView(_runSteps[i]);
            }
            else _runSteps[i].Mark("", Brushes.Transparent);
        }
    }

    private void FinishStepStatus(RunOutcome outcome)
    {
        foreach (RunStepRow row in _runSteps)
        {
            if (outcome == RunOutcome.Completed) row.Mark("done", StepDone);
            else if (ReferenceEquals(row.Back, StepRunning)) row.Mark(outcome == RunOutcome.Faulted ? "failed" : "stopped", outcome == RunOutcome.Faulted ? LampAlarm : Brushes.Transparent);
        }
        _shownLoop = 0;
    }

    private void StartRun_Click(object sender, RoutedEventArgs e)
    {
        if (_servo.Runner.IsRunning)
        {
            Warn("The previous run has not finished yet");
            return;
        }
        if (_runModel == null)
        {
            Warn("No model selected to run");
            return;
        }
        _servo.Runner.Ring = Ring;
        ClearStepStatus();
        _runningWholeModel = true;
        try
        {
            _servo.Runner.Start(_runModel);
        }
        catch (Exception ex)
        {
            _runningWholeModel = false;
            ShowRunState("Cannot start", "RedBrush");
            Warn(ex.Message);
            return;
        }
        ShowRunState("Running...", "TextBrush");
        _servo.Log($"Started model \"{_runModel.Name}\"");
        UpdateUiEnabled();
    }

    private void StopRun_Click(object sender, RoutedEventArgs e)
    {
        _servo.Runner.RequestStop();
        RunStateText.Text = "Stopping...";
        _servo.Log("STOP pressed - decelerating every axis");
    }

    private void Origin_Click(object sender, RoutedEventArgs e)
    {
        if (_servo.Runner.IsRunning)
        {
            Warn("Something is already running - press STOP first");
            return;
        }
        if (MessageBox.Show(Window.GetWindow(this),
                "Home every open axis now (X, Y, Z1, Z2, one after another)?\n\nEach drive runs the homing method stored in it (0x6098).\nMake sure the path is clear before continuing.",
                "Confirm ORIGIN", MessageBoxButton.YesNo, MessageBoxImage.Exclamation) != MessageBoxResult.Yes) return;
        try
        {
            _servo.Runner.Ring = Ring;
            _servo.Runner.StartHomeAll();
        }
        catch (Exception ex)
        {
            ShowRunState("Cannot home", "RedBrush");
            Warn(ex.Message);
            return;
        }
        ShowRunState("Homing...", "TextBrush");
        _servo.Log("ORIGIN pressed - homing every open axis");
        UpdateUiEnabled();
    }

    private void ShowRunState(string text, string brush)
    {
        RunStateText.Text = text;
        RunStateText.Foreground = (Brush)FindResource(brush);
    }

    private void UpdateRunButtons(bool running)
    {
        StartRunButton.IsEnabled = !running;
        StopRunButton.IsEnabled = running;
        OriginButton.IsEnabled = !running;
        RunModelCombo.IsEnabled = !running;
        ReloadModelsButton.IsEnabled = !running;
        StepGotoButton.IsEnabled = !running;
        StepStopButton.IsEnabled = running;
        foreach (Button b in new[] { StepAddButton, StepUpdateButton, StepRemoveButton, StepUpButton, StepDownButton,
                     EditLoadButton, EditNewButton, EditSaveButton, EditDeleteButton, MoveAddButton, MoveUpdateButton, MoveRemoveButton })
        {
            b.IsEnabled = !running;
        }
    }

    private void OnRunProgress(RunProgressEventArgs e)
    {
        RunProgressText.Text = e.StepIndex == 0 ? e.Message : $"loop {e.Loop}/{e.TotalLoops} · step {e.StepIndex}/{e.TotalSteps} · {e.Message}";
        if (_runningWholeModel && e.StepIndex > 0) MarkStepProgress(e.Loop, e.TotalLoops, e.StepIndex);
    }

    private void OnRunFinished(RunFinishedEventArgs e)
    {
        RunProgressText.Text = "";
        if (_runningWholeModel) FinishStepStatus(e.Outcome);
        _runningWholeModel = false;
        switch (e.Outcome)
        {
            case RunOutcome.Completed: ShowRunState("Finished", "GreenBrush"); break;
            case RunOutcome.Stopped: ShowRunState("Stopped", "TextBrush"); break;
            default: ShowRunState("Failed", "RedBrush"); break;
        }
        _servo.Log($"Run finished [{e.Outcome}] - {e.Message}");
        UpdateUiEnabled();
    }

    // ------------------------------------------------------------------ Model (EDIT)

    private void RefreshEditUi()
    {
        ModelNameBox.Text = _editing.Name;
        HomeBeforeStartCheck.IsChecked = _editing.HomeBeforeStart;
        LoopCountBox.Text = _editing.LoopCount.ToString(Inv);
        RefreshStepList(keepIndex: -1);
    }

    private void RefreshStepList(int keepIndex)
    {
        StepsGrid.ItemsSource = _editing.Steps.Select((s, i) => new StepRow(i + 1, s)).ToList();
        if (keepIndex >= 0 && keepIndex < _editing.Steps.Count) StepsGrid.SelectedIndex = keepIndex;
        else RefreshMoveList();
    }

    private ModelStep? SelectedStep()
    {
        int i = StepsGrid.SelectedIndex;
        return i >= 0 && i < _editing.Steps.Count ? _editing.Steps[i] : null;
    }

    private void RefreshMoveList()
    {
        ModelStep? step = SelectedStep();
        MovesGrid.ItemsSource = step?.Moves.Select(m => new MoveRow(m)).ToList();
    }

    private void StepsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        ModelStep? step = SelectedStep();
        if (step != null)
        {
            StepNameBox.Text = step.Name;
            StepDwellBox.Text = step.DwellMs.ToString(Inv);
        }
        RefreshMoveList();
    }

    private void MovesGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (MovesGrid.SelectedItem is not MoveRow row) return;
        AxisMove move = row.Move;
        MoveSlaveBox.Text = move.SlaveId.ToString(Inv);
        MoveModeCombo.SelectedItem = move.Mode;
        MoveTargetBox.Text = move.Target.ToString("0.###", Inv);
        MoveVelBox.Text = move.Vel.ToString("0.###", Inv);
        MoveAccBox.Text = move.Acc.ToString("0.###", Inv);
        MoveDecBox.Text = move.Dec.ToString("0.###", Inv);
    }

    private void EditNew_Click(object sender, RoutedEventArgs e)
    {
        _editing = new MotionModel();
        RefreshEditUi();
        _servo.Log("New model started - give it a name, then press \"Create / Save model\"");
    }

    private void EditLoad_Click(object sender, RoutedEventArgs e)
    {
        if (EditModelCombo.SelectedItem is not string name)
        {
            Warn("No model selected to load");
            return;
        }
        Guarded("Load model", () =>
        {
            _editing = _servo.Store.Load(name);
            RefreshEditUi();
            _servo.Log($"Loaded model \"{name}\" - {_editing.Steps.Count} step(s)");
        });
    }

    private void EditSave_Click(object sender, RoutedEventArgs e)
    {
        _editing.Name = ModelNameBox.Text.Trim();
        _editing.HomeBeforeStart = HomeBeforeStartCheck.IsChecked == true;
        _editing.LoopCount = int.TryParse(LoopCountBox.Text.Trim(), NumberStyles.Integer, Inv, out int loops) ? loops : 0;
        List<string> errors = _editing.Validate();
        if (errors.Count > 0)
        {
            Warn("Cannot save:\n  " + string.Join("\n  ", errors));
            return;
        }
        if (_servo.Store.Exists(_editing.Name)
            && MessageBox.Show(Window.GetWindow(this), $"A model named \"{_editing.Name}\" already exists. Overwrite it?", "Confirm",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        Guarded("Save model", () =>
        {
            _servo.Store.Save(_editing);
            RefreshModelLists();
            EditModelCombo.SelectedItem = _editing.Name;
            if (_editing.Name.Equals(RunModelCombo.SelectedItem as string, StringComparison.Ordinal)) LoadRunModel();
            _servo.Log($"Saved model \"{_editing.Name}\" to {_servo.Store.PathFor(_editing.Name)}");
        });
    }

    private void EditDelete_Click(object sender, RoutedEventArgs e)
    {
        if (EditModelCombo.SelectedItem is not string name)
        {
            Warn("No model selected to delete");
            return;
        }
        if (MessageBox.Show(Window.GetWindow(this), $"Delete model \"{name}\" permanently?", "Confirm delete",
                MessageBoxButton.YesNo, MessageBoxImage.Exclamation) != MessageBoxResult.Yes) return;
        Guarded("Delete model", () =>
        {
            _servo.Store.Delete(name);
            RefreshModelLists();
            _servo.Log($"Deleted model \"{name}\"");
        });
    }

    private bool ReadStepFromUi(out string name, out int dwell)
    {
        name = StepNameBox.Text.Trim();
        if (int.TryParse(StepDwellBox.Text.Trim(), NumberStyles.Integer, Inv, out dwell) && dwell >= 0) return true;
        Warn("Dwell must be a whole number of milliseconds, 0 or more");
        return false;
    }

    private void StepAdd_Click(object sender, RoutedEventArgs e)
    {
        if (!ReadStepFromUi(out string name, out int dwell)) return;
        _editing.Steps.Add(new ModelStep { Name = name, DwellMs = dwell });
        RefreshStepList(_editing.Steps.Count - 1);
    }

    private void StepUpdate_Click(object sender, RoutedEventArgs e)
    {
        ModelStep? step = SelectedStep();
        if (step == null)
        {
            Warn("No step selected");
            return;
        }
        if (!ReadStepFromUi(out string name, out int dwell)) return;
        step.Name = name;
        step.DwellMs = dwell;
        RefreshStepList(StepsGrid.SelectedIndex);
    }

    private void StepRemove_Click(object sender, RoutedEventArgs e)
    {
        int i = StepsGrid.SelectedIndex;
        if (i < 0 || i >= _editing.Steps.Count)
        {
            Warn("No step selected");
            return;
        }
        _editing.Steps.RemoveAt(i);
        RefreshStepList(Math.Min(i, _editing.Steps.Count - 1));
    }

    private void StepUp_Click(object sender, RoutedEventArgs e) => MoveStep(-1);
    private void StepDown_Click(object sender, RoutedEventArgs e) => MoveStep(1);

    private void MoveStep(int delta)
    {
        int from = StepsGrid.SelectedIndex;
        int to = from + delta;
        if (from < 0 || to < 0 || to >= _editing.Steps.Count) return;
        ModelStep step = _editing.Steps[from];
        _editing.Steps.RemoveAt(from);
        _editing.Steps.Insert(to, step);
        RefreshStepList(to);
    }

    private void StepGoto_Click(object sender, RoutedEventArgs e)
    {
        ModelStep? step = SelectedStep();
        if (step == null)
        {
            Warn("No step selected");
            return;
        }
        if (_servo.Runner.IsRunning)
        {
            Warn("Something is already running - press Stop first");
            return;
        }
        _servo.Runner.Ring = Ring;
        try
        {
            _servo.Runner.StartStep(step);
        }
        catch (Exception ex)
        {
            Warn(ex.Message);
            return;
        }
        _servo.Log($"Go to step {StepsGrid.SelectedIndex + 1}{(string.IsNullOrEmpty(step.Name) ? "" : " \"" + step.Name + "\"")} - {step.Moves.Count} axis move(s)");
        ShowRunState("Running step...", "TextBrush");
        UpdateUiEnabled();
    }

    private bool ReadMoveFromUi(out AxisMove move)
    {
        move = new AxisMove();
        try
        {
            move.SlaveId = ParseUInt16(MoveSlaveBox, "Slave");
            move.Mode = MoveModeCombo.SelectedItem is MoveMode mode ? mode : MoveMode.Absolute;
            move.Target = ParseDouble(MoveTargetBox, "Target");
            move.Vel = ParseDouble(MoveVelBox, "Vel");
            move.Acc = ParseDouble(MoveAccBox, "Acc");
            move.Dec = ParseDouble(MoveDecBox, "Dec");
        }
        catch (FormatException ex)
        {
            Warn(ex.Message);
            return false;
        }
        if (move.Vel > 0 && move.Acc > 0 && move.Dec > 0) return true;
        Warn("Vel, Acc and Dec must be greater than 0");
        return false;
    }

    private void MoveAdd_Click(object sender, RoutedEventArgs e)
    {
        ModelStep? step = SelectedStep();
        if (step == null)
        {
            Warn("Select a step first");
            return;
        }
        if (!ReadMoveFromUi(out AxisMove move)) return;
        if (step.Moves.Any(m => m.SlaveId == move.SlaveId))
        {
            Warn($"This step already has a move for slave {move.SlaveId} - one move per axis per step.\nUse \"Update\" instead.");
            return;
        }
        step.Moves.Add(move);
        RefreshStepList(StepsGrid.SelectedIndex);
    }

    private void MoveUpdate_Click(object sender, RoutedEventArgs e)
    {
        ModelStep? step = SelectedStep();
        int i = MovesGrid.SelectedIndex;
        if (step == null || i < 0 || i >= step.Moves.Count)
        {
            Warn("No move selected to update");
            return;
        }
        if (!ReadMoveFromUi(out AxisMove move)) return;
        if (step.Moves.Where((m, k) => k != i && m.SlaveId == move.SlaveId).Any())
        {
            Warn($"This step already has a move for slave {move.SlaveId}");
            return;
        }
        step.Moves[i] = move;
        RefreshMoveList();
        MovesGrid.SelectedIndex = i;
    }

    private void MoveRemove_Click(object sender, RoutedEventArgs e)
    {
        ModelStep? step = SelectedStep();
        int i = MovesGrid.SelectedIndex;
        if (step == null || i < 0 || i >= step.Moves.Count)
        {
            Warn("No move selected to remove");
            return;
        }
        step.Moves.RemoveAt(i);
        RefreshStepList(StepsGrid.SelectedIndex);
    }

    // ------------------------------------------------------------------ log, messages, parsing

    private void AppendLog(string line)
    {
        if (LogBox.LineCount > 2000)
        {
            string[] lines = LogBox.Text.Split(Environment.NewLine);
            LogBox.Text = string.Join(Environment.NewLine, lines.Skip(lines.Length - 1000));
        }
        LogBox.AppendText(line + Environment.NewLine);
        if (ServoLogAutoScroll.IsChecked == true) LogBox.ScrollToEnd();
    }

    private void ClearLog_Click(object sender, RoutedEventArgs e) => LogBox.Clear();

    private void CopyLog_Click(object sender, RoutedEventArgs e)
    {
        if (LogBox.Text.Length == 0) return;
        try { Clipboard.SetText(LogBox.Text); }
        catch (Exception ex) { _servo.Log("Copy failed: " + ex.Message); }
    }

    private bool RequireAxis()
    {
        if (!_servo.Master.IsOpen)
        {
            Warn("The card is not open - press Connect or Open first");
            return false;
        }
        if (Axis.IsOpen) return true;
        Warn("No axis is open - press Connect, or Open Axis on the Axis / Status tab");
        return false;
    }

    private void Guarded(string what, Action action)
    {
        try { action(); }
        catch (Exception ex) { Fail(what, ex, showDialog: true); }
    }

    private void Fail(string what, Exception ex, bool showDialog)
    {
        string message = what + " failed: " + ex.Message;
        _servo.Log(message);
        if (showDialog) MessageBox.Show(Window.GetWindow(this), message, "Servo System", MessageBoxButton.OK, MessageBoxImage.Error);
    }

    private void Warn(string message)
    {
        _servo.Log(message);
        MessageBox.Show(Window.GetWindow(this), message, "Servo System", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private static string Num(double value) => value.ToString(Inv);

    private static double ParseDouble(TextBox box, string field) =>
        double.TryParse(box.Text.Trim(), NumberStyles.Float, Inv, out double v) ? v : throw new FormatException($"\"{field}\" is not a number: {box.Text}");

    private static uint ParseUInt32(TextBox box, string field) =>
        uint.TryParse(box.Text.Trim(), NumberStyles.Integer, Inv, out uint v) ? v : throw new FormatException($"\"{field}\" must be a whole number 0..4294967295: {box.Text}");

    /// <summary>Decimal, or hex with 0x in front (the SDO index and subindex).</summary>
    private static ushort ParseUInt16(TextBox box, string field)
    {
        string text = box.Text.Trim();
        bool ok = text.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? ushort.TryParse(text[2..], NumberStyles.HexNumber, Inv, out ushort v)
            : ushort.TryParse(text, NumberStyles.Integer, Inv, out v);
        return ok ? v : throw new FormatException($"\"{field}\" is not valid: {box.Text}");
    }

    // ------------------------------------------------------------------ rows of the tables, items of the combos

    private sealed record Choice<T>(string Text, T Value)
    {
        public override string ToString() => Text;
    }

    private abstract class Row : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        protected void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return;
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }

    /// <summary>An open axis on the Run tab, read again every tick while the tab is shown.</summary>
    private sealed class AxisRow : Row
    {
        private readonly ServoAxis _axis;
        private string _position = "-", _state = "-", _servo = "-";

        public AxisRow(ServoAxis axis)
        {
            _axis = axis;
            int slave = SlaveOf(axis);
            Name = slave >= 0 ? ServoSystem.AxisName(slave) : axis.OpenedAs;
        }

        public string Name { get; }
        public string Position { get => _position; private set => Set(ref _position, value); }
        public string State { get => _state; private set => Set(ref _state, value); }
        public string Servo { get => _servo; private set => Set(ref _servo, value); }

        public void Refresh()
        {
            try
            {
                Position = _axis.ActualPosition.ToString("0.###", Inv);
                State = _axis.State.ToString().Replace("STA_AX_", "");
                Servo = _axis.IsServoOn ? "ON" : "OFF";
            }
            catch (Exception)
            {
                State = "unreadable";
            }
        }
    }

    private sealed class RunStepRow : Row
    {
        private string _status = "";
        private Brush _back = Brushes.Transparent;

        public RunStepRow(int number, ModelStep step)
        {
            Number = number;
            Name = string.IsNullOrEmpty(step.Name) ? "(unnamed)" : step.Name;
            Axes = string.Join(", ", step.Moves.Select(m => ServoSystem.AxisName(m.SlaveId)));
            Dwell = step.DwellMs;
        }

        public int Number { get; }
        public string Name { get; }
        public string Axes { get; }
        public int Dwell { get; }
        public string Status { get => _status; private set => Set(ref _status, value); }
        public Brush Back { get => _back; private set => Set(ref _back, value); }

        public void Mark(string status, Brush back)
        {
            Status = status;
            Back = back;
        }
    }

    private sealed record StepRow(int Number, string Name, int Axes, int Dwell)
    {
        public StepRow(int number, ModelStep step) : this(number, string.IsNullOrEmpty(step.Name) ? "(unnamed)" : step.Name, step.Moves.Count, step.DwellMs) { }
    }

    private sealed record MoveRow(AxisMove Move)
    {
        public string Slave => $"{Move.SlaveId} ({ServoSystem.AxisName(Move.SlaveId)})";
        public MoveMode Mode => Move.Mode;
        public string Target => Move.Target.ToString("0.###", Inv);
        public string Vel => Move.Vel.ToString("0.###", Inv);
        public string Acc => Move.Acc.ToString("0.###", Inv);
        public string Dec => Move.Dec.ToString("0.###", Inv);
    }

    private sealed record SlaveRow(int Number, SlaveEntry Entry)
    {
        public ushort SlaveId => Entry.SlaveId;
        public string Axis => ServoSystem.AxisName(Entry.SlaveId);
        public uint Position => Entry.Position;
        public string Name => Entry.Name;
        public string Vendor => Sv630n.VendorName(Entry.VendorId);
        public string Product => $"0x{Entry.ProductId:X8}";
        public string Revision => $"0x{Entry.RevisionNo:X8}";
        public string Serial => $"0x{Entry.SerialNo:X8}";
        public string State => Entry.StateError == null ? Entry.State.ToString() : "unreadable";
    }

    private sealed record SdoHistoryRow(string Time, string Command, string Index, string Sub, string Type, string Value, string Result);
}
