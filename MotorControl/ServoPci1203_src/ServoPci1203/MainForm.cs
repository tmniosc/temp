using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Configuration;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using Advantech.Motion;
using ServoPci1203.Motion;

namespace ServoPci1203;

public class MainForm : Form
{
	private struct IoLamp(Label label, Ax_Motion_IO bit)
	{
		public readonly Label Label = label;

		public readonly uint Bit = (uint)bit;
	}

	private sealed class StateItem
	{
		public readonly string Name;

		public readonly EtherCATSlaveStates State;

		public StateItem(string name, EtherCATSlaveStates state)
		{
			Name = name;
			State = state;
		}

		public override string ToString()
		{
			return Name;
		}
	}

	private sealed class DirItem
	{
		public readonly string Name;

		public readonly HomeDir Dir;

		public DirItem(string name, HomeDir dir)
		{
			Name = name;
			Dir = dir;
		}

		public override string ToString()
		{
			return Name;
		}
	}

	private sealed class OriginSearch
	{
		public readonly string Name;

		public readonly int Method;

		public readonly HomeDir Dir;

		public OriginSearch(string name, int method, HomeDir dir)
		{
			Name = name;
			Method = method;
			Dir = dir;
		}

		public override string ToString()
		{
			return Name;
		}
	}

	private sealed class HomingItem
	{
		public readonly int Method;

		public readonly string Description;

		public HomingItem(int method, string description)
		{
			Method = method;
			Description = description;
		}

		public override string ToString()
		{
			return $"{Method,2} — {Description}";
		}
	}

	private readonly Pci1203Master _master = new Pci1203Master();

	private readonly AxisPool _axes = new AxisPool();

	private IoLamp[] _ioLamps;

	private int _statusFailures;

	private bool _calMarked;

	private double _calStartPos;

	private uint _calStartPpu;

	private uint _calStartDen;

	private uint _calNewPpu;

	private uint _calNewDen;

	private bool _homingActive;

	private bool _homingSeen;

	private int _homingWaitTicks;

	private List<KeyValuePair<PropertyID, uint>> _suspendedLimits;

	private static readonly Color LampOn = Color.FromArgb(120, 220, 120);

	private static readonly Color LampAlarm = Color.FromArgb(240, 130, 130);

	private static readonly Color LampOff = SystemColors.Control;

	private static readonly uint AlarmBits = 229454u;

	private const uint ErrPropertyNotSupported = 2147483658u;

	private uint _prevIo;

	private double _prevActual = double.NaN;

	private IContainer components;

	private Panel panelTop;

	private Label lblDevice;

	private ComboBox cmbDevice;

	private Button btnRefreshDevices;

	private Button btnOpenDevice;

	private Button btnCloseDevice;

	private Label lblConnState;

	private GroupBox grpLog;

	private TextBox txtLog;

	private Panel panelLogTools;

	private Button btnClearLog;

	private Button btnCopyLog;

	private TabControl tabShell;

	private TabPage pageMain;

	private TabPage pageEdit;

	private TabPage pageSetting;

	private TabControl tabMain;

	private TabPage tabRing;

	private GroupBox grpRingControl;

	private Label lblRing;

	private NumericUpDown numRing;

	private Button btnStartRing;

	private Button btnStopRing;

	private Button btnResetRing;

	private Button btnScanSlaves;

	private Label lblComStateCap;

	private Label lblComState;

	private Label lblCyclicCap;

	private Label lblCyclic;

	private Button btnLoadConfig;

	private ListView lvSlaves;

	private ColumnHeader colSlaveNo;

	private ColumnHeader colSlaveId;

	private ColumnHeader colSlavePosition;

	private ColumnHeader colSlaveName;

	private ColumnHeader colSlaveVendor;

	private ColumnHeader colSlaveProduct;

	private ColumnHeader colSlaveRevision;

	private ColumnHeader colSlaveSerial;

	private ColumnHeader colSlaveState;

	private GroupBox grpSlaveState;

	private Label lblSlaveIdCap;

	private NumericUpDown numSlaveId;

	private Label lblTargetStateCap;

	private ComboBox cmbSlaveState;

	private Button btnSetSlaveState;

	private Button btnReadSlaveState;

	private Label lblSlaveStateNow;

	private GroupBox grpEcatOpen;

	private Label lblRing0Cap;

	private NumericUpDown numRing0Slaves;

	private Label lblRing1Cap;

	private NumericUpDown numRing1Slaves;

	private Label lblEcatTimeoutCap;

	private NumericUpDown numEcatTimeout;

	private Button btnEcatOpen;

	private Label lblEcatOpenNote;

	private TabPage tabAxis;

	private GroupBox grpAxisOpen;

	private RadioButton rbByPhysical;

	private NumericUpDown numPhysicalAxis;

	private RadioButton rbBySlaveId;

	private NumericUpDown numAxisSlaveId;

	private Label lblSubIdCap;

	private NumericUpDown numAxisSubId;

	private Button btnOpenAxis;

	private Button btnCloseAxis;

	private Label lblPpuCap;

	private TextBox txtPpu;

	private Label lblPpuDenCap;

	private TextBox txtPpuDenominator;

	private Button btnApplyPpu;

	private Button btnReadPpu;

	private GroupBox grpServo;

	private Button btnServoOn;

	private Button btnServoOff;

	private Button btnResetAxisError;

	private Button btnAxisStopEmergency;

	private GroupBox grpAxisStatus;

	private Label lblCmdPosCap;

	private Label lblCmdPos;

	private Label lblActPosCap;

	private Label lblActPos;

	private Label lblCmdVelCap;

	private Label lblCmdVel;

	private Label lblAxStateCap;

	private Label lblAxState;

	private Label lblSvOnCap;

	private Label lblSvOn;

	private Label lblStatusWordCap;

	private Label lblStatusWord;

	private Label lblCiaStateCap;

	private Label lblCiaState;

	private Label lblControlWordCap;

	private Label lblControlWord;

	private Label lblOpModeCap;

	private Label lblOpMode;

	private Label lblAxErrorCap;

	private Label lblAxError;

	private Label lblOpenedAsCap;

	private Label lblOpenedAs;

	private GroupBox grpMotionIo;

	private Label lblIoRdy;

	private Label lblIoAlm;

	private Label lblIoLmtP;

	private Label lblIoLmtN;

	private Label lblIoOrg;

	private Label lblIoEmg;

	private Label lblIoInp;

	private Label lblIoSvOn;

	private Label lblIoAlrm;

	private Label lblIoSLmtP;

	private Label lblIoSLmtN;

	private Label lblIoSd;

	private CheckBox chkAutoRefresh;

	private Label lblMotionIoNote;

	private TabPage tabJogPtp;

	private GroupBox grpJog;

	private Label lblJogVelCap;

	private TextBox txtJogVel;

	private Label lblJogAccCap;

	private TextBox txtJogAcc;

	private Label lblJogDecCap;

	private TextBox txtJogDec;

	private Button btnApplyJog;

	private Label lblJogModeCap;

	private RadioButton rbJogStep;

	private RadioButton rbJogContinuous;

	private Label lblJogStepCap;

	private TextBox txtJogStep;

	private Button btnJogNeg;

	private Button btnJogPos;

	private Button btnJogStop;

	private Label lblJogHint;

	private GroupBox grpPtp;

	private Label lblVelHighCap;

	private TextBox txtVelHigh;

	private Label lblVelLowCap;

	private TextBox txtVelLow;

	private Label lblAccCap;

	private TextBox txtAcc;

	private Label lblDecCap;

	private TextBox txtDec;

	private Label lblJerkCap;

	private TextBox txtJerk;

	private Button btnApplyProfile;

	private Button btnReadProfile;

	private Label lblTargetCap;

	private TextBox txtTargetPosition;

	private RadioButton rbAbsolute;

	private RadioButton rbRelative;

	private Button btnMove;

	private Button btnStopDec;

	private Button btnStopEmg;

	private Button btnSetZero;

	private Label lblPtpNote;

	private GroupBox grpQuickStatus;

	private GroupBox grpCalib;

	private Button btnCalMark;

	private Label lblCalStart;

	private Label lblCalMoved;

	private Label lblCalMeasuredCap;

	private TextBox txtCalMeasured;

	private Button btnCalCalc;

	private Button btnCalApply;

	private Label lblCalResult;

	private Label lblQuickCmdCap;

	private Label lblQuickCmd;

	private Label lblQuickActCap;

	private Label lblQuickAct;

	private Label lblQuickStateCap;

	private Label lblQuickState;

	private TabPage tabHoming;

	private GroupBox grpHomingParams;

	private Label lblHomeMethodCap;

	private ComboBox cmbHomeMethod;

	private Label lblHomeDirCap;

	private ComboBox cmbHomeDir;

	private Label lblHomeVelHighCap;

	private TextBox txtHomeVelHigh;

	private Label lblHomeVelLowCap;

	private TextBox txtHomeVelLow;

	private Label lblHomeAccCap;

	private TextBox txtHomeAcc;

	private Label lblHomeOffsetCap;

	private TextBox txtHomeOffset;

	private Button btnApplyHoming;

	private Button btnReadHomingSdo;

	private Label lblHomingNote;

	private GroupBox grpHomingRun;

	private Button btnStartHoming;

	private Button btnStopHoming;

	private Button btnSetCurrentAsZero;

	private Label lblHomingState;

	private GroupBox grpOrigin;

	private Label lblOrgLmtN;

	private Label lblOrgHome;

	private Label lblOrgLmtP;

	private ComboBox cmbOrgDiLmtN;

	private ComboBox cmbOrgLogLmtN;

	private ComboBox cmbOrgDiHome;

	private ComboBox cmbOrgLogHome;

	private ComboBox cmbOrgDiLmtP;

	private ComboBox cmbOrgLogLmtP;

	private Button btnOrgReadDi;

	private Button btnOrgWriteDi;

	private Button btnOrgRead60FD;

	private Label lblOrgNote;

	private Label lblOrgSearchCap;

	private ComboBox cmbOrgSearch;

	private Button btnOrgHome;

	private Button btnOrgGoZero;

	private Label lblOrgStatus;

	private TabPage tabSdo;

	private GroupBox grpSdoTarget;

	private Label lblSdoRingCap;

	private NumericUpDown numSdoRing;

	private Label lblSdoSlaveCap;

	private NumericUpDown numSdoSlaveId;

	private Label lblSdoHint;

	private GroupBox grpSdoObject;

	private Label lblQuickObjectCap;

	private ComboBox cmbQuickObject;

	private Label lblHGroupCap;

	private NumericUpDown numHGroup;

	private Label lblHDash;

	private NumericUpDown numHOffset;

	private Button btnFillFromHParam;

	private Label lblHNote;

	private Label lblIndexCap;

	private TextBox txtIndex;

	private Label lblSubIndexCap;

	private TextBox txtSubIndex;

	private Label lblTypeCap;

	private ComboBox cmbCoeType;

	private Label lblValueCap;

	private TextBox txtValue;

	private Label lblValueHint;

	private GroupBox grpSdoActions;

	private Button btnSdoRead;

	private Button btnSdoWrite;

	private Button btnPdoRead;

	private Button btnPdoWrite;

	private Label lblSdoResultCap;

	private Label lblSdoResult;

	private ListView lvSdoHistory;

	private ColumnHeader colHistTime;

	private ColumnHeader colHistOp;

	private ColumnHeader colHistIndex;

	private ColumnHeader colHistSub;

	private ColumnHeader colHistType;

	private ColumnHeader colHistValue;

	private ColumnHeader colHistResult;

	private System.Windows.Forms.Timer tmrStatus;

	private OpenFileDialog dlgOpenConfig;

	private ModelStore _store;

	private ModelRunner _runner;

	private MotionModel _editing = new MotionModel();

	private MotionModel _runModel;

	private static readonly Color StepRunning = Color.FromArgb(255, 232, 140);

	private static readonly Color StepDone = Color.FromArgb(186, 236, 186);

	private int _shownLoop;

	private bool _runningWholeModel;

	private ComboBox cmbRunModel;

	private Button btnReloadModels;

	private Label lblModelSummary;

	private Button btnRunOnce;

	private Button btnStopRun;

	private Button btnOrigin;

	private Label lblRunState;

	private Label lblRunProgress;

	private ListView lvRunSteps;

	private ComboBox cmbEditModel;

	private Button btnEditLoad;

	private Button btnEditNew;

	private Button btnEditSave;

	private Button btnEditDelete;

	private TextBox txtModelName;

	private CheckBox chkHomeBeforeStart;

	private NumericUpDown numLoopCount;

	private ListView lvSteps;

	private TextBox txtStepName;

	private NumericUpDown numStepDwell;

	private Button btnStepAdd;

	private Button btnStepUpdate;

	private Button btnStepRemove;

	private Button btnStepUp;

	private Button btnStepDown;

	private Button btnStepGoto;

	private Button btnStepStop;

	private ListView lvMoves;

	private NumericUpDown numMoveSlave;

	private ComboBox cmbMoveMode;

	private TextBox txtMoveTarget;

	private TextBox txtMoveVel;

	private TextBox txtMoveAcc;

	private TextBox txtMoveDec;

	private Button btnMoveAdd;

	private Button btnMoveUpdate;

	private Button btnMoveRemove;

	private Button btnAutoConnect;

	private const AnchorStyles AnchorWide = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

	private const AnchorStyles AnchorFill = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

	private const AnchorStyles AnchorBottomLeft = AnchorStyles.Bottom | AnchorStyles.Left;

	private ServoAxis _axis => _axes.Selected;

	private ushort Ring => (ushort)numRing.Value;

	private static string CalibrationFile => Path.Combine(Application.StartupPath, "axis-units.txt");

	private static bool AutoServoOnEnabled
	{
		get
		{
			string text = ConfigurationManager.AppSettings["AutoServoOn"];
			if (string.IsNullOrEmpty(text))
			{
				return true;
			}
			bool result;
			return !bool.TryParse(text.Trim(), out result) | result;
		}
	}

	public MainForm()
	{
		InitializeComponent();
		InitializePages();
		SetupIoLamps();
		SetupAnchors();
		ApplyScreenScale();
		WindowState = FormWindowState.Maximized;
	}

	private void SetupAnchors()
	{
		Control[] array = new Control[15]
		{
			grpRingControl, lvSlaves, grpSlaveState, grpEcatOpen, grpAxisOpen, grpJog, grpPtp, grpQuickStatus, grpCalib, grpHomingParams,
			grpHomingRun, grpOrigin, grpSdoTarget, grpSdoObject, grpSdoActions
		};
		for (int i = 0; i < array.Length; i++)
		{
			array[i].Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
		}
		grpAxisStatus.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;
		grpMotionIo.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
		lvSdoHistory.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
		foreach (TabPage tabPage in tabMain.TabPages)
		{
			tabPage.AutoScroll = true;
		}
		foreach (TabPage tabPage2 in tabShell.TabPages)
		{
			tabPage2.AutoScroll = true;
		}
	}

	private void ApplyScreenScale()
	{
		Rectangle workingArea = Screen.FromPoint(Cursor.Position).WorkingArea;
		int num = SystemInformation.CaptionHeight + 2 * SystemInformation.FrameBorderSize.Height;
		float val = Math.Min((float)workingArea.Width / 1024f, (float)(workingArea.Height - num) / 780f);
		val = Math.Max(1f, Math.Min(val, 1.4f));
		if (val <= 1.01f)
		{
			return;
		}
		SuspendLayout();
		Font = new Font(Font.FontFamily, Font.Size * val);
		txtLog.Font = new Font(txtLog.Font.FontFamily, txtLog.Font.Size * val);
		Scale(new SizeF(val, val));
		ListView[] array = new ListView[2] { lvSlaves, lvSdoHistory };
		for (int i = 0; i < array.Length; i++)
		{
			foreach (ColumnHeader column in array[i].Columns)
			{
				column.Width = (int)((float)column.Width * val);
			}
		}
		ResumeLayout(performLayout: true);
	}

	private void MainForm_Load(object sender, EventArgs e)
	{
		PopulateSlaveStates();
		PopulateHomingUi();
		PopulateOriginUi();
		PopulateCoeTypes();
		PopulateQuickObjects();
		rbJogMode_CheckedChanged(this, EventArgs.Empty);
		Log("Ready");
		Log("Workflow: select card → Open → tab 1: Start Ring and Scan Slaves → tab 2: Open Axis + Servo ON");
		InitializePageLogic();
		RefreshDeviceList(report: false);
		UpdateUiEnabled();
		tmrStatus.Enabled = chkAutoRefresh.Checked;
		AutoConnect(manual: false);
	}

	private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
	{
		if (_runner != null && _runner.IsRunning)
		{
			if (MessageBox.Show(this, "โมเดลย\u0e31งร\u0e31นอย\u0e39\u0e48 ป\u0e34ดโปรแกรมตอนน\u0e35\u0e49จะส\u0e31\u0e48งหย\u0e38ดท\u0e38กแกนก\u0e48อน\n\nป\u0e34ดเลยหร\u0e37อไม\u0e48?", "กำล\u0e31งร\u0e31นโมเดล", MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation) != DialogResult.Yes)
			{
				e.Cancel = true;
				return;
			}
			_runner.RequestStop();
			for (int i = 0; i < 50; i++)
			{
				if (!_runner.IsRunning)
				{
					break;
				}
				Thread.Sleep(20);
				Application.DoEvents();
			}
		}
		bool flag = false;
		try
		{
			flag = _axis.IsOpen && _axis.IsServoOn;
		}
		catch (Exception)
		{
		}
		if (flag)
		{
			switch (MessageBox.Show(this, "Servo is still ON. The drive will stay enabled after this program closes.\n\nYes = Servo OFF, then close\nNo = close and leave the servo ON\nCancel = do not close", "Servo is ON", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Exclamation))
			{
			case DialogResult.Cancel:
				e.Cancel = true;
				return;
			case DialogResult.Yes:
				try
				{
					_axis.StopDecelerate();
					_axis.SetServoOn(on: false);
				}
				catch (Exception ex2)
				{
					Log("Failed to turn servo off:" + ex2.Message);
				}
				break;
			}
		}
		tmrStatus.Enabled = false;
		try
		{
			if (_axis.IsOpen)
			{
				RestoreLimitsIfSuspended();
				_axis.StopDecelerate();
				_axes.CloseAll();
			}
		}
		catch (Exception ex3)
		{
			Log("Failed to close axis:" + ex3.Message);
		}
		try
		{
			_master.Close();
		}
		catch (Exception ex4)
		{
			Log("Failed to close card:" + ex4.Message);
		}
	}

	private void SetupIoLamps()
	{
		_ioLamps = new IoLamp[15]
		{
			new IoLamp(lblIoRdy, Ax_Motion_IO.AX_MOTION_IO_RDY),
			new IoLamp(lblIoAlm, Ax_Motion_IO.AX_MOTION_IO_ALM),
			new IoLamp(lblIoLmtP, Ax_Motion_IO.AX_MOTION_IO_LMTP),
			new IoLamp(lblIoLmtN, Ax_Motion_IO.AX_MOTION_IO_LMTN),
			new IoLamp(lblIoOrg, Ax_Motion_IO.AX_MOTION_IO_ORG),
			new IoLamp(lblIoEmg, Ax_Motion_IO.AX_MOTION_IO_EMG),
			new IoLamp(lblIoInp, Ax_Motion_IO.AX_MOTION_IO_INP),
			new IoLamp(lblIoSvOn, Ax_Motion_IO.AX_MOTION_IO_SVON),
			new IoLamp(lblIoAlrm, Ax_Motion_IO.AX_MOTION_IO_ALRM),
			new IoLamp(lblIoSLmtP, Ax_Motion_IO.AX_MOTION_IO_SLMTP),
			new IoLamp(lblIoSLmtN, Ax_Motion_IO.AX_MOTION_IO_SLMTN),
			new IoLamp(lblIoSd, Ax_Motion_IO.AX_MOTION_IO_SD),
			new IoLamp(lblOrgLmtN, Ax_Motion_IO.AX_MOTION_IO_LMTN),
			new IoLamp(lblOrgHome, Ax_Motion_IO.AX_MOTION_IO_ORG),
			new IoLamp(lblOrgLmtP, Ax_Motion_IO.AX_MOTION_IO_LMTP)
		};
	}

	private void PopulateSlaveStates()
	{
		cmbSlaveState.Items.Clear();
		cmbSlaveState.Items.Add(new StateItem("INIT", EtherCATSlaveStates.EC_SLAVE_STATE_INIT));
		cmbSlaveState.Items.Add(new StateItem("PREOP", EtherCATSlaveStates.EC_SLAVE_STATE_PREOP));
		cmbSlaveState.Items.Add(new StateItem("SAFEOP", EtherCATSlaveStates.EC_SLAVE_STATE_SAFEOP));
		cmbSlaveState.Items.Add(new StateItem("OP", EtherCATSlaveStates.EC_SLAVE_STATE_OP));
		cmbSlaveState.SelectedIndex = 3;
	}

	private void PopulateHomingUi()
	{
		cmbHomeMethod.Items.Clear();
		foreach (KeyValuePair<int, string> item in Sv630n.HomingMethods())
		{
			cmbHomeMethod.Items.Add(new HomingItem(item.Key, item.Value));
		}
		SelectHomingMethod(35);
		cmbHomeDir.Items.Clear();
		cmbHomeDir.Items.Add(new DirItem("Positive", HomeDir.PosiDir));
		cmbHomeDir.Items.Add(new DirItem("Negative", HomeDir.NegDir));
		cmbHomeDir.Items.Add(new DirItem("By switch (positive)", HomeDir.SwitchPosi));
		cmbHomeDir.Items.Add(new DirItem("By switch (negative)", HomeDir.SwitchNeg));
		cmbHomeDir.SelectedIndex = 1;
	}

	private void SelectHomingMethod(int method)
	{
		for (int i = 0; i < cmbHomeMethod.Items.Count; i++)
		{
			if (((HomingItem)cmbHomeMethod.Items[i]).Method == method)
			{
				cmbHomeMethod.SelectedIndex = i;
				return;
			}
		}
		if (cmbHomeMethod.Items.Count > 0)
		{
			cmbHomeMethod.SelectedIndex = 0;
		}
	}

	private void PopulateCoeTypes()
	{
		cmbCoeType.Items.Clear();
		foreach (CoeType value in Enum.GetValues(typeof(CoeType)))
		{
			cmbCoeType.Items.Add(value);
		}
		cmbCoeType.SelectedItem = CoeType.U16;
	}

	private void PopulateQuickObjects()
	{
		cmbQuickObject.Items.Clear();
		cmbQuickObject.Items.Add("— select to auto-fill index / subindex / type —");
		foreach (CoeObject item in Sv630n.CommonObjects())
		{
			cmbQuickObject.Items.Add(item);
		}
		cmbQuickObject.SelectedIndex = 0;
	}

	private void btnRefreshDevices_Click(object sender, EventArgs e)
	{
		RefreshDeviceList(report: true);
	}

	private void RefreshDeviceList(bool report)
	{
		try
		{
			List<DeviceEntry> list = Pci1203Master.ListDevices();
			cmbDevice.Items.Clear();
			foreach (DeviceEntry item in list)
			{
				cmbDevice.Items.Add(item);
			}
			if (cmbDevice.Items.Count > 0)
			{
				cmbDevice.SelectedIndex = 0;
				if (report)
				{
					Log($"Found {cmbDevice.Items.Count} card(s)");
				}
			}
			else
			{
				Log("No motion card found — check that the PCI-1203 driver is installed and the card appears in Device Manager");
			}
		}
		catch (Exception ex)
		{
			Fail("Read card list", ex, report);
		}
	}

	private void btnOpenDevice_Click(object sender, EventArgs e)
	{
		DeviceEntry? dev = cmbDevice.SelectedItem as DeviceEntry?;
		if (!dev.HasValue)
		{
			Warn("No card selected");
			return;
		}
		Guarded("Open card", () =>
		{
			_master.Open(dev.Value.DeviceNumber, dev.Value.DeviceName);
			Log($"Opened card {dev.Value.DeviceName} (DevNum 0x{dev.Value.DeviceNumber:X8})");
			LogAxesCount();
		});
		UpdateUiEnabled();
	}

	private void btnEcatOpen_Click(object sender, EventArgs e)
	{
		DeviceEntry? dev = cmbDevice.SelectedItem as DeviceEntry?;
		if (!dev.HasValue)
		{
			Warn("No card selected");
			return;
		}
		Guarded("ECAT open card", () =>
		{
			_master.OpenEtherCat(dev.Value.DeviceNumber, dev.Value.DeviceName, (ushort)numRing0Slaves.Value, (ushort)numRing1Slaves.Value, (ushort)numEcatTimeout.Value);
			Log($"ECAT Open OK — waited for slaves Ring0={(int)numRing0Slaves.Value} Ring1={(int)numRing1Slaves.Value}");
			LogAxesCount();
		});
		UpdateUiEnabled();
	}

	private void LogAxesCount()
	{
		try
		{
			Log($"Card reports total axes: {_master.AxesCount}");
		}
		catch (Exception ex)
		{
			Log("Cannot read axis count:" + ex.Message);
		}
	}

	private void btnCloseDevice_Click(object sender, EventArgs e)
	{
		Guarded("Close card", () =>
		{
			if (_axis.IsOpen)
			{
				RestoreLimitsIfSuspended();
				_homingActive = false;
				_axes.CloseAll();
				Log("Closed all axes before closing card");
			}
			_master.Close();
			Log("Card closed");
		});
		UpdateUiEnabled();
	}

	private void btnLoadConfig_Click(object sender, EventArgs e)
	{
		if (dlgOpenConfig.ShowDialog(this) == DialogResult.OK)
		{
			Guarded("Load config", () =>
			{
				_master.LoadConfig(dlgOpenConfig.FileName);
				Log("Config loaded:" + dlgOpenConfig.FileName);
			});
		}
	}

	private void btnStartRing_Click(object sender, EventArgs e)
	{
		Guarded("Start ring", () =>
		{
			_master.StartRing(Ring);
			Log("Start ring" + Ring + " — command sent");
			RefreshRingStatus();
		});
	}

	private void btnStopRing_Click(object sender, EventArgs e)
	{
		Guarded("Stop ring", () =>
		{
			_master.StopRing(Ring);
			Log("Stop ring" + Ring + " — command sent");
			RefreshRingStatus();
		});
	}

	private void btnResetRing_Click(object sender, EventArgs e)
	{
		Guarded("Reset ring", () =>
		{
			_master.ResetRing(Ring);
			Log("Reset ring" + Ring + " — command sent");
			RefreshRingStatus();
		});
	}

	private void RefreshRingStatus()
	{
		try
		{
			lblComState.Text = _master.GetComStatus(Ring).ToString();
		}
		catch (Exception ex)
		{
			lblComState.Text = "unreadable";
			Log("Cannot read com status:" + ex.Message);
		}
		try
		{
			lblCyclic.Text = _master.GetCyclicTime(Ring).ToString("0.###", CultureInfo.InvariantCulture);
		}
		catch (Exception ex2)
		{
			lblCyclic.Text = "unreadable";
			Log("Cannot read cyclic time:" + ex2.Message);
		}
	}

	private void btnScanSlaves_Click(object sender, EventArgs e)
	{
		Guarded("Scan Slaves", () =>
		{
			RefreshRingStatus();
			List<SlaveEntry> list = _master.ScanSlaves(Ring);
			lvSlaves.BeginUpdate();
			lvSlaves.Items.Clear();
			for (int i = 0; i < list.Count; i++)
			{
				SlaveEntry slaveEntry = list[i];
				ListViewItem value = new ListViewItem((i + 1).ToString(CultureInfo.InvariantCulture))
				{
					SubItems = 
					{
						slaveEntry.SlaveId.ToString(CultureInfo.InvariantCulture),
						slaveEntry.Position.ToString(CultureInfo.InvariantCulture),
						slaveEntry.Name ?? string.Empty,
						Sv630n.VendorName(slaveEntry.VendorId),
						"0x" + slaveEntry.ProductId.ToString("X8"),
						"0x" + slaveEntry.RevisionNo.ToString("X8"),
						"0x" + slaveEntry.SerialNo.ToString("X8"),
						(slaveEntry.StateError == null) ? slaveEntry.State.ToString() : "unreadable"
					},
					Tag = slaveEntry
				};
				lvSlaves.Items.Add(value);
			}
			lvSlaves.EndUpdate();
			Log($"Scanned ring {Ring}: found {list.Count} slave(s)");
			foreach (SlaveEntry item in list)
			{
				Log($"  slave {item.SlaveId}: {item.Name} | vendor {Sv630n.VendorName(item.VendorId)} | product 0x{item.ProductId:X8} | {((item.StateError == null) ? item.State.ToString() : item.StateError)}");
			}
			if (list.Count == 1)
			{
				numSlaveId.Value = list[0].SlaveId;
				numAxisSlaveId.Value = list[0].SlaveId;
				numSdoSlaveId.Value = list[0].SlaveId;
			}
		});
	}

	private void lvSlaves_SelectedIndexChanged(object sender, EventArgs e)
	{
		if (lvSlaves.SelectedItems.Count != 0 && lvSlaves.SelectedItems[0].Tag is SlaveEntry slaveEntry)
		{
			SetNumeric(numSlaveId, slaveEntry.SlaveId);
			SetNumeric(numAxisSlaveId, slaveEntry.SlaveId);
			SetNumeric(numSdoSlaveId, slaveEntry.SlaveId);
		}
	}

	private static void SetNumeric(NumericUpDown control, decimal value)
	{
		if (value < control.Minimum)
		{
			value = control.Minimum;
		}
		if (value > control.Maximum)
		{
			value = control.Maximum;
		}
		control.Value = value;
	}

	private void btnSetSlaveState_Click(object sender, EventArgs e)
	{
		StateItem item = cmbSlaveState.SelectedItem as StateItem;
		if (item != null)
		{
			Guarded("Set slave state", () =>
			{
				_master.SetSlaveState(Ring, (ushort)numSlaveId.Value, item.State);
				Log($"Requested slave {(int)numSlaveId.Value} to go to {item.Name}");
			});
		}
	}

	private void btnReadSlaveState_Click(object sender, EventArgs e)
	{
		Guarded("Read slave state", () =>
		{
			EtherCATSlaveStates slaveState = _master.GetSlaveState(Ring, (ushort)numSlaveId.Value);
			lblSlaveStateNow.Text = slaveState.ToString();
			Log($"Slave {(int)numSlaveId.Value} is in state {slaveState}");
		});
	}

	private void btnOpenAxis_Click(object sender, EventArgs e)
	{
		if (!RequireDevice())
		{
			return;
		}
		Guarded("Open axis", () =>
		{
			if (rbByPhysical.Checked)
			{
				_axes.OpenByPhysicalAxis(_master.Handle, (ushort)numPhysicalAxis.Value);
			}
			else
			{
				_axes.OpenBySlaveId(_master.Handle, (ushort)numAxisSlaveId.Value, (byte)numAxisSubId.Value);
			}
			Log("Axis opened —" + _axis.OpenedAs);
			_statusFailures = 0;
			ApplySavedCalibration();
			ResolveAxisSlave();
			ReadPpuIntoUi();
			ReadProfileIntoUi();
		});
		UpdateUiEnabled();
	}

	private void ResolveAxisSlave()
	{
		try
		{
			ushort ring = (ushort)numSdoRing.Value;
			ushort[] slaveIds = _master.GetSlaveIds(ring);
			if (slaveIds.Length == 0)
			{
				Log("No slaves found on ring " + ring + " — SDO slave ID left unchanged");
				return;
			}
			int num = -1;
			if (_axis.PhysicalAxis >= 0 && _axis.PhysicalAxis < slaveIds.Length)
			{
				num = slaveIds[_axis.PhysicalAxis];
			}
			else if (_axis.OpenedSlaveId >= 0 && Array.IndexOf(slaveIds, (ushort)_axis.OpenedSlaveId) >= 0)
			{
				num = _axis.OpenedSlaveId;
			}
			double num2 = _axis.ActualPosition * (double)_axis.Ppu / (double)_axis.PpuDenominator;
			List<ushort> list = new List<ushort>();
			ushort[] array = slaveIds;
			foreach (ushort num3 in array)
			{
				try
				{
					if (Math.Abs((double)Convert.ToInt32(_master.ReadSdo(ring, num3, 24676, 0, CoeType.I32), CultureInfo.InvariantCulture) - num2) <= 2.0)
					{
						list.Add(num3);
					}
				}
				catch (Exception)
				{
				}
			}
			int num4;
			string arg;
			if (num >= 0 && list.Contains((ushort)num))
			{
				num4 = num;
				arg = "position matches";
			}
			else if (list.Count == 1)
			{
				num4 = list[0];
				arg = "only drive whose position matches";
			}
			else
			{
				if (num < 0)
				{
					Log("Cannot tell which slave this axis is — set Slave ID on the SDO tab by hand");
					return;
				}
				num4 = num;
				arg = "by axis order — NOT verified, positions ambiguous";
			}
			SetNumeric(numSdoSlaveId, num4);
			_axis.ResolvedSlaveId = num4;
			Log($"SDO slave for this axis = {num4} ({arg})");
		}
		catch (Exception ex2)
		{
			Log("Could not resolve the axis' slave ID: " + ex2.Message);
		}
	}

	private void btnCloseAxis_Click(object sender, EventArgs e)
	{
		Guarded("Close axis", () =>
		{
			RestoreLimitsIfSuspended();
			_homingActive = false;
			_axes.CloseSelected();
			Log("Axis closed");
			ClearAxisStatus();
			ResetCalibration();
		});
		UpdateUiEnabled();
	}

	private void btnApplyPpu_Click(object sender, EventArgs e)
	{
		if (!RequireAxis())
		{
			return;
		}
		Guarded("Set PPU", () =>
		{
			uint num = ParseUInt32(txtPpu, "PPU");
			uint num2 = ParseUInt32(txtPpuDenominator, "PPU denominator");
			if (num == 0)
			{
				throw new FormatException("PPU must be greater than 0");
			}
			if (num2 == 0)
			{
				throw new FormatException("PPU denominator must be greater than 0");
			}
			_axis.Ppu = num;
			_axis.PpuDenominator = num2;
			ShowUnits(mm: false);
			Log($"PPU set to {num} / {num2}");
		});
	}

	private void btnReadPpu_Click(object sender, EventArgs e)
	{
		if (RequireAxis())
		{
			Guarded("Read PPU", ReadPpuIntoUi);
		}
	}

	private void ReadPpuIntoUi()
	{
		txtPpu.Text = _axis.Ppu.ToString(CultureInfo.InvariantCulture);
		txtPpuDenominator.Text = _axis.PpuDenominator.ToString(CultureInfo.InvariantCulture);
		Log($"PPU read: {txtPpu.Text} / {txtPpuDenominator.Text}");
	}

	private void btnServoOn_Click(object sender, EventArgs e)
	{
		if (RequireAxis())
		{
			Guarded("Servo ON", () =>
			{
				_axis.SetServoOn(on: true);
				Log("Servo ON command sent");
			});
		}
	}

	private void btnServoOff_Click(object sender, EventArgs e)
	{
		if (RequireAxis())
		{
			Guarded("Servo OFF", () =>
			{
				_axis.SetServoOn(on: false);
				Log("Servo OFF command sent");
			});
		}
	}

	private void btnResetAxisError_Click(object sender, EventArgs e)
	{
		if (RequireAxis())
		{
			Guarded("Reset error", () =>
			{
				_axis.ResetError();
				Log("Reset error command sent");
			});
		}
	}

	private void btnStopEmergency_Click(object sender, EventArgs e)
	{
		if (RequireAxis())
		{
			Guarded("Emergency Stop", () =>
			{
				_axis.StopEmergency();
				Log("Emergency stop command sent");
				RestoreLimitsIfSuspended();
			});
		}
	}

	private void chkAutoRefresh_CheckedChanged(object sender, EventArgs e)
	{
		_statusFailures = 0;
		tmrStatus.Enabled = chkAutoRefresh.Checked;
	}

	private void btnApplyJog_Click(object sender, EventArgs e)
	{
		if (RequireAxis())
		{
			Guarded("Apply Jog", () =>
			{
				SpeedProfile p = _axis.ReadSpeedProfile();
				p.VelHigh = ParseDouble(txtJogVel, "Jog velocity");
				p.Acc = ParseDouble(txtJogAcc, "Jog acc");
				p.Dec = ParseDouble(txtJogDec, "Jog dec");
				_axis.ApplySpeedProfile(p);
				txtVelHigh.Text = p.VelHigh.ToString(CultureInfo.InvariantCulture);
				txtAcc.Text = p.Acc.ToString(CultureInfo.InvariantCulture);
				txtDec.Text = p.Dec.ToString(CultureInfo.InvariantCulture);
				Log($"Jog set — vel {p.VelHigh}, acc {p.Acc}, dec {p.Dec}");
			});
		}
	}

	private void btnJogPos_MouseDown(object sender, MouseEventArgs e)
	{
		StartJog(positive: true);
	}

	private void btnJogNeg_MouseDown(object sender, MouseEventArgs e)
	{
		StartJog(positive: false);
	}

	private void StartJog(bool positive)
	{
		if (!RequireAxis())
		{
			return;
		}
		if (rbJogStep.Checked)
		{
			StepJog(positive);
			return;
		}
		Guarded(positive ? "Jog +" : "Jog −", () =>
		{
			_axis.MoveVelocity(positive);
			Log(positive ? "Jog positive started" : "Jog negative started");
		});
	}

	private void StepJog(bool positive)
	{
		Guarded(positive ? "Step +" : "Step −", () =>
		{
			double num = ParseDouble(txtJogStep, "Step");
			if (num <= 0.0)
			{
				throw new FormatException("Step must be greater than 0");
			}
			AxisState axisState = _axis.State;
			if (axisState != AxisState.STA_AX_READY)
			{
				Log("Step ignored — axis is " + axisState.ToString() + " (wait until READY)");
			}
			else
			{
				double num2 = (positive ? num : (0.0 - num));
				_axis.MoveRelative(num2);
				Log(string.Format(CultureInfo.InvariantCulture, "Step {0:+0.######;-0.######}", num2));
			}
		});
	}

	private void rbJogMode_CheckedChanged(object sender, EventArgs e)
	{
		bool flag = rbJogStep.Checked;
		txtJogStep.Enabled = flag;
		lblJogStepCap.Enabled = flag;
		btnJogNeg.Text = (flag ? "◀  Step −" : "◀  Jog −");
		btnJogPos.Text = (flag ? "Step +  ▶" : "Jog +  ▶");
		lblJogHint.Text = (flag ? "Each click moves exactly one Step (relative to the command position).\r\nJog shares Vel high / Acc / Dec with PTP." : "Hold a Jog button to move; release it to decelerate and stop.\r\nJog shares Vel high / Acc / Dec with PTP.");
	}

	private void btnJog_MouseUp(object sender, MouseEventArgs e)
	{
		if (!_axis.IsOpen || rbJogStep.Checked)
		{
			return;
		}
		try
		{
			_axis.StopDecelerate();
			Log("Jog released — decelerating to stop");
		}
		catch (Exception ex)
		{
			Log("Failed to stop jog:" + ex.Message);
		}
	}

	private void btnJogStop_Click(object sender, EventArgs e)
	{
		btnStopDec_Click(sender, e);
	}

	private void btnApplyProfile_Click(object sender, EventArgs e)
	{
		if (RequireAxis())
		{
			Guarded("Apply speed profile", () =>
			{
				SpeedProfile p = new SpeedProfile
				{
					VelLow = ParseDouble(txtVelLow, "Vel low"),
					VelHigh = ParseDouble(txtVelHigh, "Vel high"),
					Acc = ParseDouble(txtAcc, "Acc"),
					Dec = ParseDouble(txtDec, "Dec"),
					Jerk = ParseDouble(txtJerk, "Jerk")
				};
				_axis.ApplySpeedProfile(p);
				Log($"Profile set — velLow {p.VelLow}, velHigh {p.VelHigh}, acc {p.Acc}, dec {p.Dec}, jerk {p.Jerk}");
			});
		}
	}

	private void btnReadProfile_Click(object sender, EventArgs e)
	{
		if (RequireAxis())
		{
			Guarded("Read speed profile", ReadProfileIntoUi);
		}
	}

	private void ReadProfileIntoUi()
	{
		SpeedProfile speedProfile = _axis.ReadSpeedProfile();
		txtVelLow.Text = speedProfile.VelLow.ToString(CultureInfo.InvariantCulture);
		txtVelHigh.Text = speedProfile.VelHigh.ToString(CultureInfo.InvariantCulture);
		txtAcc.Text = speedProfile.Acc.ToString(CultureInfo.InvariantCulture);
		txtDec.Text = speedProfile.Dec.ToString(CultureInfo.InvariantCulture);
		txtJerk.Text = speedProfile.Jerk.ToString(CultureInfo.InvariantCulture);
		txtJogVel.Text = txtVelHigh.Text;
		txtJogAcc.Text = txtAcc.Text;
		txtJogDec.Text = txtDec.Text;
		Log($"Profile read — velLow {speedProfile.VelLow}, velHigh {speedProfile.VelHigh}, acc {speedProfile.Acc}, dec {speedProfile.Dec}, jerk {speedProfile.Jerk}");
	}

	private void btnMove_Click(object sender, EventArgs e)
	{
		if (!RequireAxis())
		{
			return;
		}
		Guarded("Move", () =>
		{
			double num = ParseDouble(txtTargetPosition, "Target position");
			if (rbAbsolute.Checked)
			{
				_axis.MoveAbsolute(num);
				Log("MoveAbs to" + num);
			}
			else
			{
				_axis.MoveRelative(num);
				Log("MoveRel by" + num);
			}
		});
	}

	private void btnStopDec_Click(object sender, EventArgs e)
	{
		if (RequireAxis())
		{
			Guarded("Decelerate stop", () =>
			{
				_axis.StopDecelerate();
				Log("Decelerate stop command sent");
				RestoreLimitsIfSuspended();
			});
		}
	}

	private void btnSetZero_Click(object sender, EventArgs e)
	{
		if (RequireAxis())
		{
			Guarded("Set position to zero", () =>
			{
				_axis.SetCommandPosition(0.0);
				_axis.SetActualPosition(0.0);
				Log("Command and actual position set to 0");
				ResetCalibration();
			});
		}
	}

	private void btnCalMark_Click(object sender, EventArgs e)
	{
		if (RequireAxis())
		{
			Guarded("Mark calibration start", () =>
			{
				_calStartPpu = _axis.Ppu;
				_calStartDen = _axis.PpuDenominator;
				_calStartPos = _axis.ActualPosition;
				_calMarked = true;
				btnCalApply.Enabled = false;
				lblCalStart.Text = "Start: " + _calStartPos.ToString("0.######", CultureInfo.InvariantCulture);
				lblCalMoved.Text = "Moved: 0";
				Log(string.Format(CultureInfo.InvariantCulture, "Calibration start marked at actual pos {0} (PPU {1} / {2})", _calStartPos, _calStartPpu, _calStartDen));
			});
		}
	}

	private void btnCalCalc_Click(object sender, EventArgs e)
	{
		if (!RequireAxis())
		{
			return;
		}
		Guarded("Calculate calibration", () =>
		{
			if (!_calMarked)
			{
				throw new InvalidOperationException("Press \"1. Mark start\" before moving");
			}
			if (_axis.Ppu != _calStartPpu || _axis.PpuDenominator != _calStartDen)
			{
				throw new InvalidOperationException("PPU changed after Mark start — mark again and repeat the move");
			}
			double num = ParseDouble(txtCalMeasured, "Measured (mm)");
			if (num <= 0.0)
			{
				throw new FormatException("Measured distance must be greater than 0 mm");
			}
			double num2 = Math.Abs(_axis.ActualPosition - _calStartPos);
			double num3 = num2 * (double)_calStartPpu / (double)_calStartDen;
			if (num3 < 1000.0)
			{
				throw new InvalidOperationException("The axis has barely moved — move a longer distance, then Calculate");
			}
			double num4 = num3 / num;
			double num5 = ReadDriveGearRatio(out var text);
			double num6 = num3 * num5 / 8388608.0;
			double num7 = num / num6;
			ChoosePpu(num4, out _calNewPpu, out _calNewDen);
			lblCalResult.ForeColor = SystemColors.ControlText;
			lblCalResult.Text = string.Format(CultureInfo.InvariantCulture, "Motor turned {0:0.####} rev for {1} mm (drive gear {2})\r\n→ mm per motor rev ≈ {3:0.####}\r\n→ {4:0.###} pulse/mm  →  PPU {5} / {6}  (1 unit = 1 mm)", num6, num, text, num7, num4, _calNewPpu, _calNewDen);
			btnCalApply.Enabled = true;
			Log(string.Format(CultureInfo.InvariantCulture, "Calibration: moved {0:0.######} units = {1:0} pulses = {2:0.####} rev, measured {3} mm", num2, num3, num6, num));
			Log(string.Format(CultureInfo.InvariantCulture, "  drive gear {0}, ≈ {1:0.####} mm per motor rev, {2:0.###} pulse/mm, suggested PPU {3} / {4}", text, num7, num4, _calNewPpu, _calNewDen));
		});
	}

	private double ReadDriveGearRatio(out string text)
	{
		try
		{
			ushort ring = (ushort)numSdoRing.Value;
			ushort slaveId = (ushort)numSdoSlaveId.Value;
			uint num = Convert.ToUInt32(_master.ReadSdo(ring, slaveId, 24721, 1, CoeType.U32), CultureInfo.InvariantCulture);
			uint num2 = Convert.ToUInt32(_master.ReadSdo(ring, slaveId, 24721, 2, CoeType.U32), CultureInfo.InvariantCulture);
			if (num == 0 || num2 == 0)
			{
				throw new InvalidOperationException("gear ratio is 0");
			}
			text = num + ":" + num2;
			return (double)num / (double)num2;
		}
		catch (Exception ex)
		{
			Log("Cannot read drive gear 0x6091 (" + ex.Message + ") — assuming 1:1");
			text = "1:1 assumed";
			return 1.0;
		}
	}

	private static void ChoosePpu(double pulsesPerMm, out uint ppu, out uint den)
	{
		uint[] array = new uint[5] { 1u, 10u, 100u, 1000u, 10000u };
		ppu = 0u;
		den = 1u;
		uint[] array2 = array;
		foreach (uint num in array2)
		{
			double num2 = Math.Round(pulsesPerMm * (double)num);
			if (num2 < 1.0 || num2 > 4294967295.0)
			{
				break;
			}
			ppu = (uint)num2;
			den = num;
			if (Math.Abs(num2 / (double)num - pulsesPerMm) / pulsesPerMm < 1E-06)
			{
				return;
			}
		}
		if (ppu == 0)
		{
			throw new InvalidOperationException("Result is out of range for PPU (" + pulsesPerMm + " pulse/mm)");
		}
	}

	private void btnCalApply_Click(object sender, EventArgs e)
	{
		if (RequireAxis() && MessageBox.Show(this, $"Set PPU = {_calNewPpu} / {_calNewDen} so that 1 unit = 1 mm?\n\nAfter this, positions, Step, Vel and Acc are all in mm (mm/s, mm/s²).\nCheck the speed values before moving again.", "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
		{
			Guarded("Apply calibrated PPU", () =>
			{
				_axis.Ppu = _calNewPpu;
				_axis.PpuDenominator = _calNewDen;
				ReadPpuIntoUi();
				ReadProfileIntoUi();
				SaveCalibration(_axis.OpenedAs, _calNewPpu, _calNewDen);
				ShowUnits(mm: true);
				Log("Calibrated PPU applied — 1 unit = 1 mm. Positions are now shown in mm");
				Log("Saved to " + CalibrationFile + " — applied automatically on every Open Axis");
				ResetCalibration();
			});
		}
	}

	private static Dictionary<string, uint[]> LoadCalibrations()
	{
		Dictionary<string, uint[]> dictionary = new Dictionary<string, uint[]>(StringComparer.OrdinalIgnoreCase);
		if (!File.Exists(CalibrationFile))
		{
			return dictionary;
		}
		string[] array = File.ReadAllLines(CalibrationFile);
		for (int i = 0; i < array.Length; i++)
		{
			string[] array2 = array[i].Split('|');
			if (array2.Length == 3 && uint.TryParse(array2[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var result) && uint.TryParse(array2[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var result2) && result != 0 && result2 != 0)
			{
				dictionary[array2[0].Trim()] = new uint[2] { result, result2 };
			}
		}
		return dictionary;
	}

	private static void SaveCalibration(string axisKey, uint ppu, uint den)
	{
		Dictionary<string, uint[]> dictionary = LoadCalibrations();
		dictionary[axisKey] = new uint[2] { ppu, den };
		List<string> list = new List<string>();
		foreach (KeyValuePair<string, uint[]> item in dictionary)
		{
			list.Add(string.Format(CultureInfo.InvariantCulture, "{0}|{1}|{2}", item.Key, item.Value[0], item.Value[1]));
		}
		File.WriteAllLines(CalibrationFile, list.ToArray());
	}

	private void ApplySavedCalibration()
	{
		if (!LoadCalibrations().TryGetValue(_axis.OpenedAs, out var value))
		{
			ShowUnits(mm: false);
			return;
		}
		if (_axis.Ppu != value[0] || _axis.PpuDenominator != value[1])
		{
			_axis.Ppu = value[0];
			_axis.PpuDenominator = value[1];
		}
		ShowUnits(mm: true);
		Log($"Saved calibration applied — PPU {value[0]} / {value[1]}, 1 unit = 1 mm");
	}

	private void ShowUnits(bool mm)
	{
		lblJogStepCap.Text = (mm ? "Step (mm):" : "Step:");
		lblPtpNote.Text = (mm ? "Units are mm (calibrated PPU): position in mm, velocity in mm/s, acc/dec in mm/s².\r\nServo must be ON before moving." : "All values are in user units set by PPU on the \"Axis / Status\" tab (not calibrated — see Distance calibration below).\r\nServo must be ON before moving.");
		grpQuickStatus.Text = (mm ? "Current status (mm)" : "Current status");
	}

	private void ResetCalibration()
	{
		_calMarked = false;
		btnCalApply.Enabled = false;
		lblCalStart.Text = "Start: -";
		lblCalMoved.Text = "Moved: -";
	}

	private void btnApplyHoming_Click(object sender, EventArgs e)
	{
		if (!RequireAxis())
		{
			return;
		}
		HomingItem item = cmbHomeMethod.SelectedItem as HomingItem;
		if (item == null)
		{
			Warn("No homing method selected");
			return;
		}
		Guarded("Write homing parameters", () =>
		{
			WriteHomingParameters(item.Method);
			Log($"Homing parameters written — method {item.Method}, velHigh {txtHomeVelHigh.Text}, velLow {txtHomeVelLow.Text}, acc {txtHomeAcc.Text}, offset {txtHomeOffset.Text}");
		});
	}

	private void WriteHomingParameters(int method)
	{
		double num = ParseDouble(txtHomeVelHigh, "Switch search velocity");
		double num2 = ParseDouble(txtHomeVelLow, "Zero search velocity");
		double num3 = ParseDouble(txtHomeAcc, "Homing acc");
		int num4 = (int)ParseDouble(txtHomeOffset, "Home offset");
		try
		{
			_axis.ApplyCia402HomingParameters(method, num, num2, num3, num4);
			return;
		}
		catch (MotionException ex)
		{
			if (ex.Code != 2147483658u)
			{
				throw;
			}
			Log("Card does not support PAR_AxCiA402Home* — writing homing objects to the drive via SDO");
		}
		double pulsesPerUnit = (double)_axis.Ppu / (double)_axis.PpuDenominator;
		uint num5 = ToDrivePulses(num, pulsesPerUnit, "Switch search velocity");
		uint num6 = ToDrivePulses(num2, pulsesPerUnit, "Zero search velocity");
		uint num7 = ToDrivePulses(num3, pulsesPerUnit, "Homing acc");
		ushort ring = (ushort)numSdoRing.Value;
		ushort slaveId = (ushort)numSdoSlaveId.Value;
		_master.WriteSdo(ring, slaveId, 24728, 0, CoeType.I8, (sbyte)method);
		_master.WriteSdo(ring, slaveId, 24729, 1, CoeType.U32, num5);
		_master.WriteSdo(ring, slaveId, 24729, 2, CoeType.U32, num6);
		_master.WriteSdo(ring, slaveId, 24730, 0, CoeType.U32, num7);
		_master.WriteSdo(ring, slaveId, 24700, 0, CoeType.I32, num4);
		Log(string.Format(CultureInfo.InvariantCulture, "  SDO: 0x6098={0}, 0x6099:01={1}, 0x6099:02={2}, 0x609A={3} (pulse/s, pulse/s²), 0x607C={4}", method, num5, num6, num7, num4));
	}

	private static uint ToDrivePulses(double userValue, double pulsesPerUnit, string fieldName)
	{
		double num = Math.Round(userValue * pulsesPerUnit);
		if (num < 1.0 || num > 4294967295.0)
		{
			throw new FormatException(string.Format(CultureInfo.InvariantCulture, "\"{0}\" = {1} is out of range for the drive ({2} pulse)", fieldName, userValue, num));
		}
		return (uint)num;
	}

	private void btnReadHomingSdo_Click(object sender, EventArgs e)
	{
		if (RequireDevice())
		{
			Guarded("Read homing parameters from drive", () =>
			{
				ushort ring = (ushort)numSdoRing.Value;
				ushort slaveId = (ushort)numSdoSlaveId.Value;
				object obj = _master.ReadSdo(ring, slaveId, 24728, 0, CoeType.I8);
				object arg = _master.ReadSdo(ring, slaveId, 24729, 1, CoeType.U32);
				object arg2 = _master.ReadSdo(ring, slaveId, 24729, 2, CoeType.U32);
				object arg3 = _master.ReadSdo(ring, slaveId, 24730, 0, CoeType.U32);
				object obj2 = _master.ReadSdo(ring, slaveId, 24700, 0, CoeType.I32);
				Log("Homing values read from drive (raw drive units, not user units):");
				Log($"  0x6098 homing method     = {obj}");
				Log($"  0x6099:01 speed search   = {arg}");
				Log($"  0x6099:02 speed zero     = {arg2}");
				Log($"  0x609A homing accel      = {arg3}");
				Log($"  0x607C home offset       = {obj2}");
				SelectHomingMethod(Convert.ToInt32(obj, CultureInfo.InvariantCulture));
				txtHomeOffset.Text = Convert.ToString(obj2, CultureInfo.InvariantCulture);
			});
		}
	}

	private void btnStartHoming_Click(object sender, EventArgs e)
	{
		if (!RequireAxis())
		{
			return;
		}
		HomingItem method = cmbHomeMethod.SelectedItem as HomingItem;
		DirItem dir = cmbHomeDir.SelectedItem as DirItem;
		if (method == null || dir == null)
		{
			Warn("No homing method or direction selected");
		}
		else if (_axis.IsServoOn || method.Method == 37 || MessageBox.Show(this, "The axis is not Servo ON — most homing methods require servo on first.\nStart homing anyway?", "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation) == DialogResult.Yes)
		{
			Guarded("Start Homing", () =>
			{
				uint num = ServoAxis.Cia402HomeModeFor(method.Method);
				StartHomingWithLimitsSuspended(num, dir.Dir);
				Log($"Homing started — CiA402 method {method.Method} (API value = {num}), direction {dir.Name}");
			});
		}
	}

	private void PopulateOriginUi()
	{
		ComboBox[] array = new ComboBox[3] { cmbOrgDiLmtN, cmbOrgDiHome, cmbOrgDiLmtP };
		foreach (ComboBox comboBox in array)
		{
			comboBox.Items.Clear();
			for (int j = 1; j <= 5; j++)
			{
				comboBox.Items.Add("DI" + j);
			}
		}
		cmbOrgDiLmtP.SelectedIndex = 0;
		cmbOrgDiLmtN.SelectedIndex = 1;
		cmbOrgDiHome.SelectedIndex = 2;
		array = new ComboBox[3] { cmbOrgLogLmtN, cmbOrgLogHome, cmbOrgLogLmtP };
		foreach (ComboBox obj in array)
		{
			obj.Items.Clear();
			obj.Items.Add("0 – low level active");
			obj.Items.Add("1 – high level active");
			obj.Items.Add("2 – rising edge");
			obj.Items.Add("3 – falling edge");
			obj.Items.Add("4 – both edges");
			obj.SelectedIndex = 0;
		}
		cmbOrgSearch.Items.Clear();
		cmbOrgSearch.Items.Add(new OriginSearch("Search negative first, reverse at Limit − (method 27)", 27, HomeDir.NegDir));
		cmbOrgSearch.Items.Add(new OriginSearch("Search positive first, reverse at Limit + (method 23)", 23, HomeDir.PosiDir));
		cmbOrgSearch.SelectedIndex = 0;
	}

	private static int SelectedDi(ComboBox box)
	{
		return box.SelectedIndex + 1;
	}

	private void btnOrgReadDi_Click(object sender, EventArgs e)
	{
		if (!RequireDevice())
		{
			return;
		}
		Guarded("Read DI setup", () =>
		{
			ushort ring = (ushort)numSdoRing.Value;
			ushort slaveId = (ushort)numSdoSlaveId.Value;
			ushort diParameterIndex = Sv630n.DiParameterIndex;
			Log("Drive DI setup (H03):");
			for (int i = 1; i <= 5; i++)
			{
				int num = Convert.ToInt32(_master.ReadSdo(ring, slaveId, diParameterIndex, Sv630n.DiFunctionSubIndex(i), CoeType.U16), CultureInfo.InvariantCulture);
				int num2 = Convert.ToInt32(_master.ReadSdo(ring, slaveId, diParameterIndex, Sv630n.DiLogicSubIndex(i), CoeType.U16), CultureInfo.InvariantCulture);
				Log($"  DI{i}: function {num}{DiFunctionName(num)}, logic {num2}");
				switch (num)
				{
				case 15:
					ShowDi(cmbOrgDiLmtN, cmbOrgLogLmtN, i, num2);
					break;
				case 31:
					ShowDi(cmbOrgDiHome, cmbOrgLogHome, i, num2);
					break;
				case 14:
					ShowDi(cmbOrgDiLmtP, cmbOrgLogLmtP, i, num2);
					break;
				}
			}
		});
	}

	private static void ShowDi(ComboBox di, ComboBox logic, int diNumber, int logicValue)
	{
		di.SelectedIndex = diNumber - 1;
		if (logicValue >= 0 && logicValue < logic.Items.Count)
		{
			logic.SelectedIndex = logicValue;
		}
	}

	private static string DiFunctionName(int fun)
	{
		return fun switch
		{
			0 => " (none)", 
			14 => " (P-OT, limit +)", 
			15 => " (N-OT, limit −)", 
			31 => " (Home switch)", 
			_ => string.Empty, 
		};
	}

	private void btnOrgWriteDi_Click(object sender, EventArgs e)
	{
		if (!RequireDevice())
		{
			return;
		}
		int diN = SelectedDi(cmbOrgDiLmtN);
		int diH = SelectedDi(cmbOrgDiHome);
		int diP = SelectedDi(cmbOrgDiLmtP);
		if (diN == diH || diN == diP || diH == diP)
		{
			Warn("Each sensor must use a different DI");
		}
		else
		{
			if (_axis.IsOpen && _axis.IsServoOn && MessageBox.Show(this, "The axis is Servo ON. Changing limit inputs while enabled can stop or release the axis.\nServo OFF first is recommended. Write anyway?", "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation) != DialogResult.Yes)
			{
				return;
			}
			Guarded("Write DI setup", () =>
			{
				ushort ring = (ushort)numSdoRing.Value;
				ushort slaveId = (ushort)numSdoSlaveId.Value;
				ushort diParameterIndex = Sv630n.DiParameterIndex;
				Dictionary<int, KeyValuePair<ushort, ushort>> dictionary = new Dictionary<int, KeyValuePair<ushort, ushort>>
				{
					{
						diN,
						new KeyValuePair<ushort, ushort>(15, (ushort)cmbOrgLogLmtN.SelectedIndex)
					},
					{
						diH,
						new KeyValuePair<ushort, ushort>(31, (ushort)cmbOrgLogHome.SelectedIndex)
					},
					{
						diP,
						new KeyValuePair<ushort, ushort>(14, (ushort)cmbOrgLogLmtP.SelectedIndex)
					}
				};
				for (int i = 1; i <= 5; i++)
				{
					if (!dictionary.ContainsKey(i))
					{
						int num = Convert.ToInt32(_master.ReadSdo(ring, slaveId, diParameterIndex, Sv630n.DiFunctionSubIndex(i), CoeType.U16), CultureInfo.InvariantCulture);
						if (num == 15 || num == 31 || num == 14)
						{
							_master.WriteSdo(ring, slaveId, diParameterIndex, Sv630n.DiFunctionSubIndex(i), CoeType.U16, (ushort)0);
							Log($"  DI{i}: cleared function {num}{DiFunctionName(num)}");
						}
					}
				}
				foreach (KeyValuePair<int, KeyValuePair<ushort, ushort>> item in dictionary)
				{
					int num2 = Convert.ToInt32(_master.ReadSdo(ring, slaveId, diParameterIndex, Sv630n.DiFunctionSubIndex(item.Key), CoeType.U16), CultureInfo.InvariantCulture);
					if (num2 != 0 && num2 != item.Value.Key)
					{
						Log($"  DI{item.Key}: replacing function {num2} — that function is no longer on any DI");
					}
					_master.WriteSdo(ring, slaveId, diParameterIndex, Sv630n.DiFunctionSubIndex(item.Key), CoeType.U16, item.Value.Key);
					_master.WriteSdo(ring, slaveId, diParameterIndex, Sv630n.DiLogicSubIndex(item.Key), CoeType.U16, item.Value.Value);
					Log($"  DI{item.Key} ← function {item.Value.Key}{DiFunctionName(item.Value.Key)}, logic {item.Value.Value}");
				}
				Log("DI setup written. Test each sensor by hand — if the lamps do not react, power-cycle the drive");
			});
		}
	}

	private void btnOrgRead60FD_Click(object sender, EventArgs e)
	{
		if (RequireDevice())
		{
			Guarded("Read 0x60FD", () =>
			{
				uint num = Convert.ToUInt32(_master.ReadSdo((ushort)numSdoRing.Value, (ushort)numSdoSlaveId.Value, 24829, 0, CoeType.U32), CultureInfo.InvariantCulture);
				Log(string.Format("0x60FD = 0x{0:X8}  |  Limit− {1}  Home {2}  Limit+ {3}", num, ((num & 1) != 0) ? "ON" : "off", ((num & 4) != 0) ? "ON" : "off", ((num & 2) != 0) ? "ON" : "off"));
			});
		}
	}

	private void btnOrgHome_Click(object sender, EventArgs e)
	{
		if (!RequireAxis())
		{
			return;
		}
		OriginSearch search = cmbOrgSearch.SelectedItem as OriginSearch;
		if (search == null)
		{
			return;
		}
		Guarded("Go Origin", () =>
		{
			if (!_axis.IsServoOn)
			{
				throw new InvalidOperationException("Servo is OFF — press Servo ON first");
			}
			uint motionIo = _axis.MotionIo;
			if ((motionIo & 8) != 0 && (motionIo & 4) != 0)
			{
				throw new InvalidOperationException("Limit − and Limit + are both ON — check sensor wiring / logic before homing");
			}
			SelectHomingMethod(search.Method);
			WriteHomingParameters(search.Method);
			StartHomingWithLimitsSuspended(ServoAxis.Cia402HomeModeFor(search.Method), search.Dir);
			lblOrgStatus.ForeColor = SystemColors.ControlText;
			lblOrgStatus.Text = "Searching for home sensor...";
			Log($"Go Origin — CiA402 method {search.Method}, search vel {txtHomeVelHigh.Text}, zero vel {txtHomeVelLow.Text}");
		});
	}

	private void btnOrgGoZero_Click(object sender, EventArgs e)
	{
		if (RequireAxis())
		{
			Guarded("Move to 0", () =>
			{
				_axis.MoveAbsolute(0.0);
				Log("MoveAbs to 0 (origin)");
			});
		}
	}

	private void StartHomingWithLimitsSuspended(uint homeMode, HomeDir dir)
	{
		RestoreLimitsIfSuspended();
		Log("Suspending card-side hardware limit stop during homing (the drive handles limits itself):");
		_suspendedLimits = _axis.SuspendHardwareLimits(Log);
		if (_suspendedLimits.Count == 0)
		{
			Log("  WARNING: the card did not allow disabling its limit stop — hitting a limit may still stop homing");
		}
		try
		{
			_axis.StartHome(homeMode, dir);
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
		if (_suspendedLimits != null)
		{
			List<KeyValuePair<PropertyID, uint>> suspendedLimits = _suspendedLimits;
			_suspendedLimits = null;
			if (suspendedLimits.Count != 0)
			{
				Log("Restoring card-side hardware limit stop:");
				_axis.RestoreHardwareLimits(suspendedLimits, Log);
			}
		}
	}

	private void GuardLimitDirection(uint io, double actual)
	{
		uint prevIo = _prevIo;
		double num = (double.IsNaN(_prevActual) ? 0.0 : (actual - _prevActual));
		_prevIo = io;
		_prevActual = actual;
		if (_suspendedLimits == null)
		{
			return;
		}
		bool num2 = (io & 4) != 0 && (prevIo & 4) == 0;
		bool flag = (io & 8) != 0 && (prevIo & 8) == 0;
		string text = null;
		if (num2 && num < 0.0)
		{
			text = "Limit + turned ON while moving NEGATIVE";
		}
		else if (flag && num > 0.0)
		{
			text = "Limit − turned ON while moving POSITIVE";
		}
		if (text != null)
		{
			try
			{
				_axis.StopEmergency();
			}
			catch (Exception ex)
			{
				Log("E-Stop failed: " + ex.Message);
			}
			_homingActive = false;
			RestoreLimitsIfSuspended();
			lblOrgStatus.ForeColor = Color.Firebrick;
			lblOrgStatus.Text = "STOPPED — limit wiring does not match motor direction";
			Log("EMERGENCY STOP: " + text + ". The limit DIs are swapped relative to the motor direction —");
			Log("  swap the Limit − / Limit + DI selection and Write DI setup, then test with Step before homing again");
		}
	}

	private void WatchHoming(AxisState state, double actualPos)
	{
		if (!_homingActive)
		{
			return;
		}
		if (state == AxisState.STA_AX_HOMING)
		{
			_homingSeen = true;
		}
		else if (_homingSeen || state == AxisState.STA_AX_ERROR_STOP || ++_homingWaitTicks >= 30)
		{
			_homingActive = false;
			RestoreLimitsIfSuspended();
			if (state == AxisState.STA_AX_READY)
			{
				lblOrgStatus.ForeColor = Color.DarkGreen;
				lblOrgStatus.Text = "Origin found " + DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + " — position " + actualPos.ToString("0.####", CultureInfo.InvariantCulture);
				Log("Homing finished — actual position " + actualPos.ToString("0.######", CultureInfo.InvariantCulture));
			}
			else
			{
				lblOrgStatus.ForeColor = Color.Firebrick;
				lblOrgStatus.Text = "Homing failed — axis state " + state;
				Log("Homing ended in state " + state.ToString() + " — check sensors, limits and the drive fault code");
			}
		}
	}

	private void cmbQuickObject_SelectedIndexChanged(object sender, EventArgs e)
	{
		if (cmbQuickObject.SelectedItem is CoeObject coeObject)
		{
			txtIndex.Text = "0x" + coeObject.Index.ToString("X4");
			txtSubIndex.Text = "0x" + coeObject.SubIndex.ToString("X2");
			cmbCoeType.SelectedItem = coeObject.Type;
		}
	}

	private void btnFillFromHParam_Click(object sender, EventArgs e)
	{
		Guarded("Convert H parameter to index", () =>
		{
			int num = (int)numHGroup.Value;
			int num2 = (int)numHOffset.Value;
			ushort num3 = Sv630n.IndexForParameterGroup(num);
			ushort num4 = Sv630n.SubIndexForParameterOffset(num2);
			txtIndex.Text = "0x" + num3.ToString("X4");
			txtSubIndex.Text = "0x" + num4.ToString("X2");
			Log($"H{num:00}-{num2:00}  →  0x{num3:X4}:{num4:X2}");
		});
	}

	private void btnSdoRead_Click(object sender, EventArgs e)
	{
		DoObjectAccess("Read SDO", read: true, pdo: false);
	}

	private void btnSdoWrite_Click(object sender, EventArgs e)
	{
		DoObjectAccess("Write SDO", read: false, pdo: false);
	}

	private void btnPdoRead_Click(object sender, EventArgs e)
	{
		DoObjectAccess("Read PDO", read: true, pdo: true);
	}

	private void btnPdoWrite_Click(object sender, EventArgs e)
	{
		DoObjectAccess("Write PDO", read: false, pdo: true);
	}

	private void DoObjectAccess(string opName, bool read, bool pdo)
	{
		if (!RequireDevice())
		{
			return;
		}
		ushort ring;
		ushort num;
		ushort num2;
		CoeType coeType;
		try
		{
			ring = (ushort)numSdoRing.Value;
			num = ParseUInt16(txtIndex, "Index");
			num2 = ParseUInt16(txtSubIndex, "SubIndex");
			coeType = (CoeType)cmbCoeType.SelectedItem;
		}
		catch (Exception ex)
		{
			Fail(opName, ex, showDialog: true);
			return;
		}
		ushort slaveId = (ushort)numSdoSlaveId.Value;
		string value = txtValue.Text;
		try
		{
			if (read)
			{
				object obj = (pdo ? _master.ReadPdo(ring, slaveId, num, num2, coeType) : _master.ReadSdo(ring, slaveId, num, num2, coeType));
				string text = CoeTypeInfo.Format(coeType, obj);
				txtValue.Text = Convert.ToString(obj, CultureInfo.InvariantCulture);
				lblSdoResult.Text = text;
				AddHistory(opName, num, num2, coeType, text, "OK");
				Log($"{opName} 0x{num:X4}:{num2:X2} = {text}");
				return;
			}
			object value2 = CoeTypeInfo.Parse(coeType, value);
			if (pdo)
			{
				_master.WritePdo(ring, slaveId, num, num2, coeType, value2);
			}
			else
			{
				_master.WriteSdo(ring, slaveId, num, num2, coeType, value2);
			}
			string text2 = CoeTypeInfo.Format(coeType, value2);
			lblSdoResult.Text = "Write OK";
			AddHistory(opName, num, num2, coeType, text2, "OK");
			Log($"{opName} 0x{num:X4}:{num2:X2} ← {text2}");
		}
		catch (Exception ex2)
		{
			lblSdoResult.Text = "Failed";
			AddHistory(opName, num, num2, coeType, value, ex2.Message);
			Fail(opName, ex2, showDialog: true);
		}
	}

	private void AddHistory(string op, ushort index, ushort sub, CoeType type, string value, string result)
	{
		ListViewItem listViewItem = new ListViewItem(DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture));
		listViewItem.SubItems.Add(op);
		listViewItem.SubItems.Add("0x" + index.ToString("X4"));
		listViewItem.SubItems.Add("0x" + sub.ToString("X2"));
		listViewItem.SubItems.Add(type.ToString());
		listViewItem.SubItems.Add(value);
		listViewItem.SubItems.Add(result);
		lvSdoHistory.Items.Insert(0, listViewItem);
		while (lvSdoHistory.Items.Count > 300)
		{
			lvSdoHistory.Items.RemoveAt(lvSdoHistory.Items.Count - 1);
		}
	}

	private void tmrStatus_Tick(object sender, EventArgs e)
	{
		if (!_axis.IsOpen)
		{
			ClearAxisStatus();
			return;
		}
		try
		{
			double commandPosition = _axis.CommandPosition;
			double actualPosition = _axis.ActualPosition;
			double commandVelocity = _axis.CommandVelocity;
			AxisState axisState = _axis.State;
			uint motionIo = _axis.MotionIo;
			lblCmdPos.Text = commandPosition.ToString("0.######", CultureInfo.InvariantCulture);
			lblActPos.Text = actualPosition.ToString("0.######", CultureInfo.InvariantCulture);
			lblCmdVel.Text = commandVelocity.ToString("0.######", CultureInfo.InvariantCulture);
			lblAxState.Text = axisState.ToString();
			lblOpenedAs.Text = _axis.OpenedAs ?? "-";
			lblQuickCmd.Text = lblCmdPos.Text;
			lblQuickAct.Text = lblActPos.Text;
			lblQuickState.Text = axisState.ToString();
			lblHomingState.Text = ((axisState == AxisState.STA_AX_HOMING) ? "Homing..." : ("Axis state:" + axisState));
			bool flag = (motionIo & 0x4000) != 0;
			lblSvOn.Text = (flag ? "ON" : "OFF");
			lblSvOn.ForeColor = (flag ? Color.DarkGreen : SystemColors.ControlText);
			UpdateIoLamps(motionIo);
			UpdateCia402Status();
			GuardLimitDirection(motionIo, actualPosition);
			WatchHoming(axisState, actualPosition);
			if (_calMarked)
			{
				lblCalMoved.Text = "Moved: " + (actualPosition - _calStartPos).ToString("0.######", CultureInfo.InvariantCulture) + " units";
			}
			_statusFailures = 0;
		}
		catch (Exception ex)
		{
			_statusFailures++;
			if (_statusFailures == 1 || _statusFailures % 20 == 0)
			{
				Log("Failed to read axis status:" + ex.Message);
			}
			if (_statusFailures >= 50)
			{
				chkAutoRefresh.Checked = false;
				Log("Auto-refresh stopped after repeated status read failures — check the connection and reopen");
			}
		}
	}

	private void UpdateCia402Status()
	{
		try
		{
			ushort statusWord = _axis.StatusWord;
			lblStatusWord.Text = $"0x{statusWord:X4}";
			lblCiaState.Text = Sv630n.DescribeStatusWord(statusWord);
		}
		catch (Exception)
		{
			lblStatusWord.Text = "Not supported";
			lblCiaState.Text = "-";
		}
		try
		{
			lblControlWord.Text = $"0x{_axis.ControlWord:X4}";
		}
		catch (Exception)
		{
			lblControlWord.Text = "Not supported";
		}
		try
		{
			int operationMode = _axis.OperationMode;
			lblOpMode.Text = $"{operationMode} — {Sv630n.OperationModeName(operationMode)}";
		}
		catch (Exception)
		{
			lblOpMode.Text = "Not supported";
		}
		try
		{
			uint axisErrorCode = _axis.AxisErrorCode;
			lblAxError.Text = ((axisErrorCode == 0) ? "0 (OK)" : $"0x{axisErrorCode:X8}");
			lblAxError.ForeColor = ((axisErrorCode == 0) ? SystemColors.ControlText : Color.Firebrick);
		}
		catch (Exception)
		{
			lblAxError.Text = "Not supported";
		}
	}

	private void UpdateIoLamps(uint io)
	{
		IoLamp[] ioLamps = _ioLamps;
		for (int i = 0; i < ioLamps.Length; i++)
		{
			IoLamp ioLamp = ioLamps[i];
			Color color;
			if ((io & ioLamp.Bit) != 0)
			{
				color = (((ioLamp.Bit & AlarmBits) != 0) ? LampAlarm : LampOn);
			}
			else
			{
				color = LampOff;
			}
			if (ioLamp.Label.BackColor != color)
			{
				ioLamp.Label.BackColor = color;
			}
		}
	}

	private void ClearAxisStatus()
	{
		lblCmdPos.Text = "-";
		lblActPos.Text = "-";
		lblCmdVel.Text = "-";
		lblAxState.Text = "-";
		lblSvOn.Text = "-";
		lblSvOn.ForeColor = SystemColors.ControlText;
		lblStatusWord.Text = "-";
		lblCiaState.Text = "-";
		lblControlWord.Text = "-";
		lblOpMode.Text = "-";
		lblAxError.Text = "-";
		lblAxError.ForeColor = SystemColors.ControlText;
		lblOpenedAs.Text = "-";
		lblQuickCmd.Text = "-";
		lblQuickAct.Text = "-";
		lblQuickState.Text = "-";
		UpdateIoLamps(0u);
	}

	private void UpdateUiEnabled()
	{
		bool isOpen = _master.IsOpen;
		bool isOpen2 = _axis.IsOpen;
		btnOpenDevice.Enabled = !isOpen;
		btnEcatOpen.Enabled = !isOpen;
		btnCloseDevice.Enabled = isOpen;
		cmbDevice.Enabled = !isOpen;
		btnRefreshDevices.Enabled = !isOpen;
		grpRingControl.Enabled = isOpen;
		grpSlaveState.Enabled = isOpen;
		grpAxisOpen.Enabled = isOpen;
		grpSdoTarget.Enabled = isOpen;
		grpSdoObject.Enabled = isOpen;
		grpSdoActions.Enabled = isOpen;
		btnOpenAxis.Enabled = isOpen && !isOpen2;
		btnCloseAxis.Enabled = isOpen2;
		grpServo.Enabled = isOpen2;
		tabJogPtp.Enabled = isOpen2;
		grpHomingParams.Enabled = isOpen2;
		grpHomingRun.Enabled = isOpen2;
		grpOrigin.Enabled = isOpen2;
		lblConnState.Text = (isOpen ? string.Format("Connected: {0}{1}", _master.DeviceName, isOpen2 ? "  |  Axis open" : string.Empty) : "Not connected");
		lblConnState.ForeColor = (isOpen ? Color.DarkGreen : SystemColors.GrayText);
	}

	private bool RequireDevice()
	{
		if (_master.IsOpen)
		{
			return true;
		}
		Warn("Card is not open — press Open at the top first");
		return false;
	}

	private bool RequireAxis()
	{
		if (!RequireDevice())
		{
			return false;
		}
		if (_axis.IsOpen)
		{
			return true;
		}
		Warn("Axis is not open — go to the \"Axis / Status\" tab and press Open Axis");
		return false;
	}

	private void Guarded(string what, Action action)
	{
		try
		{
			action();
		}
		catch (Exception ex)
		{
			Fail(what, ex, showDialog: true);
		}
	}

	private void Fail(string what, Exception ex, bool showDialog)
	{
		string message = what + " failed:" + ex.Message;
		Log(message);
		if (showDialog)
		{
			MessageBox.Show(this, message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Hand);
		}
	}

	private void Warn(string message)
	{
		Log(message);
		MessageBox.Show(this, message, "Notice", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
	}

	private static double ParseDouble(TextBox box, string fieldName)
	{
		if (!double.TryParse(box.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
		{
			throw new FormatException($"Field \"{fieldName}\" is not a number: {box.Text}");
		}
		return result;
	}

	private static uint ParseUInt32(TextBox box, string fieldName)
	{
		if (!uint.TryParse(box.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
		{
			throw new FormatException($"Field \"{fieldName}\" must be a whole number 0..4294967295: {box.Text}");
		}
		return result;
	}

	private static ushort ParseUInt16(TextBox box, string fieldName)
	{
		string text = box.Text.Trim();
		try
		{
			if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
			{
				return ushort.Parse(text.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
			}
			return ushort.Parse(text, NumberStyles.Integer, CultureInfo.InvariantCulture);
		}
		catch (Exception)
		{
			throw new FormatException($"Field \"{fieldName}\" is invalid: {box.Text}");
		}
	}

	private void Log(string message)
	{
		string text = string.Format("[{0}] {1}", DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture), message);
		if (txtLog.Lines.Length > 2000)
		{
			string[] array = new string[1000];
			Array.Copy(txtLog.Lines, txtLog.Lines.Length - 1000, array, 0, 1000);
			txtLog.Lines = array;
		}
		txtLog.AppendText(text + Environment.NewLine);
	}

	private void btnClearLog_Click(object sender, EventArgs e)
	{
		txtLog.Clear();
	}

	private void btnCopyLog_Click(object sender, EventArgs e)
	{
		if (txtLog.TextLength == 0)
		{
			return;
		}
		try
		{
			Clipboard.SetText(txtLog.Text);
			Log("Log copied to clipboard");
		}
		catch (Exception ex)
		{
			Log("Copy failed:" + ex.Message);
		}
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing && components != null)
		{
			components.Dispose();
		}
		base.Dispose(disposing);
	}

	private void InitializeComponent()
	{
		this.components = new System.ComponentModel.Container();
		this.panelTop = new System.Windows.Forms.Panel();
		this.lblDevice = new System.Windows.Forms.Label();
		this.cmbDevice = new System.Windows.Forms.ComboBox();
		this.btnRefreshDevices = new System.Windows.Forms.Button();
		this.btnOpenDevice = new System.Windows.Forms.Button();
		this.btnCloseDevice = new System.Windows.Forms.Button();
		this.lblConnState = new System.Windows.Forms.Label();
		this.grpLog = new System.Windows.Forms.GroupBox();
		this.txtLog = new System.Windows.Forms.TextBox();
		this.panelLogTools = new System.Windows.Forms.Panel();
		this.btnClearLog = new System.Windows.Forms.Button();
		this.btnCopyLog = new System.Windows.Forms.Button();
		this.tabShell = new System.Windows.Forms.TabControl();
		this.pageMain = new System.Windows.Forms.TabPage();
		this.pageEdit = new System.Windows.Forms.TabPage();
		this.pageSetting = new System.Windows.Forms.TabPage();
		this.tabMain = new System.Windows.Forms.TabControl();
		this.tabRing = new System.Windows.Forms.TabPage();
		this.grpRingControl = new System.Windows.Forms.GroupBox();
		this.lblRing = new System.Windows.Forms.Label();
		this.numRing = new System.Windows.Forms.NumericUpDown();
		this.btnStartRing = new System.Windows.Forms.Button();
		this.btnStopRing = new System.Windows.Forms.Button();
		this.btnResetRing = new System.Windows.Forms.Button();
		this.btnScanSlaves = new System.Windows.Forms.Button();
		this.lblComStateCap = new System.Windows.Forms.Label();
		this.lblComState = new System.Windows.Forms.Label();
		this.lblCyclicCap = new System.Windows.Forms.Label();
		this.lblCyclic = new System.Windows.Forms.Label();
		this.btnLoadConfig = new System.Windows.Forms.Button();
		this.lvSlaves = new System.Windows.Forms.ListView();
		this.colSlaveNo = new System.Windows.Forms.ColumnHeader();
		this.colSlaveId = new System.Windows.Forms.ColumnHeader();
		this.colSlavePosition = new System.Windows.Forms.ColumnHeader();
		this.colSlaveName = new System.Windows.Forms.ColumnHeader();
		this.colSlaveVendor = new System.Windows.Forms.ColumnHeader();
		this.colSlaveProduct = new System.Windows.Forms.ColumnHeader();
		this.colSlaveRevision = new System.Windows.Forms.ColumnHeader();
		this.colSlaveSerial = new System.Windows.Forms.ColumnHeader();
		this.colSlaveState = new System.Windows.Forms.ColumnHeader();
		this.grpSlaveState = new System.Windows.Forms.GroupBox();
		this.lblSlaveIdCap = new System.Windows.Forms.Label();
		this.numSlaveId = new System.Windows.Forms.NumericUpDown();
		this.lblTargetStateCap = new System.Windows.Forms.Label();
		this.cmbSlaveState = new System.Windows.Forms.ComboBox();
		this.btnSetSlaveState = new System.Windows.Forms.Button();
		this.btnReadSlaveState = new System.Windows.Forms.Button();
		this.lblSlaveStateNow = new System.Windows.Forms.Label();
		this.grpEcatOpen = new System.Windows.Forms.GroupBox();
		this.lblRing0Cap = new System.Windows.Forms.Label();
		this.numRing0Slaves = new System.Windows.Forms.NumericUpDown();
		this.lblRing1Cap = new System.Windows.Forms.Label();
		this.numRing1Slaves = new System.Windows.Forms.NumericUpDown();
		this.lblEcatTimeoutCap = new System.Windows.Forms.Label();
		this.numEcatTimeout = new System.Windows.Forms.NumericUpDown();
		this.btnEcatOpen = new System.Windows.Forms.Button();
		this.lblEcatOpenNote = new System.Windows.Forms.Label();
		this.tabAxis = new System.Windows.Forms.TabPage();
		this.grpAxisOpen = new System.Windows.Forms.GroupBox();
		this.rbByPhysical = new System.Windows.Forms.RadioButton();
		this.numPhysicalAxis = new System.Windows.Forms.NumericUpDown();
		this.rbBySlaveId = new System.Windows.Forms.RadioButton();
		this.numAxisSlaveId = new System.Windows.Forms.NumericUpDown();
		this.lblSubIdCap = new System.Windows.Forms.Label();
		this.numAxisSubId = new System.Windows.Forms.NumericUpDown();
		this.btnOpenAxis = new System.Windows.Forms.Button();
		this.btnCloseAxis = new System.Windows.Forms.Button();
		this.lblPpuCap = new System.Windows.Forms.Label();
		this.txtPpu = new System.Windows.Forms.TextBox();
		this.lblPpuDenCap = new System.Windows.Forms.Label();
		this.txtPpuDenominator = new System.Windows.Forms.TextBox();
		this.btnApplyPpu = new System.Windows.Forms.Button();
		this.btnReadPpu = new System.Windows.Forms.Button();
		this.grpServo = new System.Windows.Forms.GroupBox();
		this.btnServoOn = new System.Windows.Forms.Button();
		this.btnServoOff = new System.Windows.Forms.Button();
		this.btnResetAxisError = new System.Windows.Forms.Button();
		this.btnAxisStopEmergency = new System.Windows.Forms.Button();
		this.grpAxisStatus = new System.Windows.Forms.GroupBox();
		this.lblCmdPosCap = new System.Windows.Forms.Label();
		this.lblCmdPos = new System.Windows.Forms.Label();
		this.lblActPosCap = new System.Windows.Forms.Label();
		this.lblActPos = new System.Windows.Forms.Label();
		this.lblCmdVelCap = new System.Windows.Forms.Label();
		this.lblCmdVel = new System.Windows.Forms.Label();
		this.lblAxStateCap = new System.Windows.Forms.Label();
		this.lblAxState = new System.Windows.Forms.Label();
		this.lblSvOnCap = new System.Windows.Forms.Label();
		this.lblSvOn = new System.Windows.Forms.Label();
		this.lblStatusWordCap = new System.Windows.Forms.Label();
		this.lblStatusWord = new System.Windows.Forms.Label();
		this.lblCiaStateCap = new System.Windows.Forms.Label();
		this.lblCiaState = new System.Windows.Forms.Label();
		this.lblControlWordCap = new System.Windows.Forms.Label();
		this.lblControlWord = new System.Windows.Forms.Label();
		this.lblOpModeCap = new System.Windows.Forms.Label();
		this.lblOpMode = new System.Windows.Forms.Label();
		this.lblAxErrorCap = new System.Windows.Forms.Label();
		this.lblAxError = new System.Windows.Forms.Label();
		this.lblOpenedAsCap = new System.Windows.Forms.Label();
		this.lblOpenedAs = new System.Windows.Forms.Label();
		this.grpMotionIo = new System.Windows.Forms.GroupBox();
		this.lblIoRdy = new System.Windows.Forms.Label();
		this.lblIoAlm = new System.Windows.Forms.Label();
		this.lblIoLmtP = new System.Windows.Forms.Label();
		this.lblIoLmtN = new System.Windows.Forms.Label();
		this.lblIoOrg = new System.Windows.Forms.Label();
		this.lblIoEmg = new System.Windows.Forms.Label();
		this.lblIoInp = new System.Windows.Forms.Label();
		this.lblIoSvOn = new System.Windows.Forms.Label();
		this.lblIoAlrm = new System.Windows.Forms.Label();
		this.lblIoSLmtP = new System.Windows.Forms.Label();
		this.lblIoSLmtN = new System.Windows.Forms.Label();
		this.lblIoSd = new System.Windows.Forms.Label();
		this.chkAutoRefresh = new System.Windows.Forms.CheckBox();
		this.lblMotionIoNote = new System.Windows.Forms.Label();
		this.tabJogPtp = new System.Windows.Forms.TabPage();
		this.grpJog = new System.Windows.Forms.GroupBox();
		this.lblJogVelCap = new System.Windows.Forms.Label();
		this.txtJogVel = new System.Windows.Forms.TextBox();
		this.lblJogAccCap = new System.Windows.Forms.Label();
		this.txtJogAcc = new System.Windows.Forms.TextBox();
		this.lblJogDecCap = new System.Windows.Forms.Label();
		this.txtJogDec = new System.Windows.Forms.TextBox();
		this.btnApplyJog = new System.Windows.Forms.Button();
		this.lblJogModeCap = new System.Windows.Forms.Label();
		this.rbJogStep = new System.Windows.Forms.RadioButton();
		this.rbJogContinuous = new System.Windows.Forms.RadioButton();
		this.lblJogStepCap = new System.Windows.Forms.Label();
		this.txtJogStep = new System.Windows.Forms.TextBox();
		this.btnJogNeg = new System.Windows.Forms.Button();
		this.btnJogPos = new System.Windows.Forms.Button();
		this.btnJogStop = new System.Windows.Forms.Button();
		this.lblJogHint = new System.Windows.Forms.Label();
		this.grpPtp = new System.Windows.Forms.GroupBox();
		this.lblVelHighCap = new System.Windows.Forms.Label();
		this.txtVelHigh = new System.Windows.Forms.TextBox();
		this.lblVelLowCap = new System.Windows.Forms.Label();
		this.txtVelLow = new System.Windows.Forms.TextBox();
		this.lblAccCap = new System.Windows.Forms.Label();
		this.txtAcc = new System.Windows.Forms.TextBox();
		this.lblDecCap = new System.Windows.Forms.Label();
		this.txtDec = new System.Windows.Forms.TextBox();
		this.lblJerkCap = new System.Windows.Forms.Label();
		this.txtJerk = new System.Windows.Forms.TextBox();
		this.btnApplyProfile = new System.Windows.Forms.Button();
		this.btnReadProfile = new System.Windows.Forms.Button();
		this.lblTargetCap = new System.Windows.Forms.Label();
		this.txtTargetPosition = new System.Windows.Forms.TextBox();
		this.rbAbsolute = new System.Windows.Forms.RadioButton();
		this.rbRelative = new System.Windows.Forms.RadioButton();
		this.btnMove = new System.Windows.Forms.Button();
		this.btnStopDec = new System.Windows.Forms.Button();
		this.btnStopEmg = new System.Windows.Forms.Button();
		this.btnSetZero = new System.Windows.Forms.Button();
		this.lblPtpNote = new System.Windows.Forms.Label();
		this.grpQuickStatus = new System.Windows.Forms.GroupBox();
		this.grpCalib = new System.Windows.Forms.GroupBox();
		this.btnCalMark = new System.Windows.Forms.Button();
		this.lblCalStart = new System.Windows.Forms.Label();
		this.lblCalMoved = new System.Windows.Forms.Label();
		this.lblCalMeasuredCap = new System.Windows.Forms.Label();
		this.txtCalMeasured = new System.Windows.Forms.TextBox();
		this.btnCalCalc = new System.Windows.Forms.Button();
		this.btnCalApply = new System.Windows.Forms.Button();
		this.lblCalResult = new System.Windows.Forms.Label();
		this.lblQuickCmdCap = new System.Windows.Forms.Label();
		this.lblQuickCmd = new System.Windows.Forms.Label();
		this.lblQuickActCap = new System.Windows.Forms.Label();
		this.lblQuickAct = new System.Windows.Forms.Label();
		this.lblQuickStateCap = new System.Windows.Forms.Label();
		this.lblQuickState = new System.Windows.Forms.Label();
		this.tabHoming = new System.Windows.Forms.TabPage();
		this.grpHomingParams = new System.Windows.Forms.GroupBox();
		this.lblHomeMethodCap = new System.Windows.Forms.Label();
		this.cmbHomeMethod = new System.Windows.Forms.ComboBox();
		this.lblHomeDirCap = new System.Windows.Forms.Label();
		this.cmbHomeDir = new System.Windows.Forms.ComboBox();
		this.lblHomeVelHighCap = new System.Windows.Forms.Label();
		this.txtHomeVelHigh = new System.Windows.Forms.TextBox();
		this.lblHomeVelLowCap = new System.Windows.Forms.Label();
		this.txtHomeVelLow = new System.Windows.Forms.TextBox();
		this.lblHomeAccCap = new System.Windows.Forms.Label();
		this.txtHomeAcc = new System.Windows.Forms.TextBox();
		this.lblHomeOffsetCap = new System.Windows.Forms.Label();
		this.txtHomeOffset = new System.Windows.Forms.TextBox();
		this.btnApplyHoming = new System.Windows.Forms.Button();
		this.btnReadHomingSdo = new System.Windows.Forms.Button();
		this.lblHomingNote = new System.Windows.Forms.Label();
		this.grpHomingRun = new System.Windows.Forms.GroupBox();
		this.btnStartHoming = new System.Windows.Forms.Button();
		this.btnStopHoming = new System.Windows.Forms.Button();
		this.btnSetCurrentAsZero = new System.Windows.Forms.Button();
		this.lblHomingState = new System.Windows.Forms.Label();
		this.grpOrigin = new System.Windows.Forms.GroupBox();
		this.lblOrgLmtN = new System.Windows.Forms.Label();
		this.lblOrgHome = new System.Windows.Forms.Label();
		this.lblOrgLmtP = new System.Windows.Forms.Label();
		this.cmbOrgDiLmtN = new System.Windows.Forms.ComboBox();
		this.cmbOrgLogLmtN = new System.Windows.Forms.ComboBox();
		this.cmbOrgDiHome = new System.Windows.Forms.ComboBox();
		this.cmbOrgLogHome = new System.Windows.Forms.ComboBox();
		this.cmbOrgDiLmtP = new System.Windows.Forms.ComboBox();
		this.cmbOrgLogLmtP = new System.Windows.Forms.ComboBox();
		this.btnOrgReadDi = new System.Windows.Forms.Button();
		this.btnOrgWriteDi = new System.Windows.Forms.Button();
		this.btnOrgRead60FD = new System.Windows.Forms.Button();
		this.lblOrgNote = new System.Windows.Forms.Label();
		this.lblOrgSearchCap = new System.Windows.Forms.Label();
		this.cmbOrgSearch = new System.Windows.Forms.ComboBox();
		this.btnOrgHome = new System.Windows.Forms.Button();
		this.btnOrgGoZero = new System.Windows.Forms.Button();
		this.lblOrgStatus = new System.Windows.Forms.Label();
		this.tabSdo = new System.Windows.Forms.TabPage();
		this.grpSdoTarget = new System.Windows.Forms.GroupBox();
		this.lblSdoRingCap = new System.Windows.Forms.Label();
		this.numSdoRing = new System.Windows.Forms.NumericUpDown();
		this.lblSdoSlaveCap = new System.Windows.Forms.Label();
		this.numSdoSlaveId = new System.Windows.Forms.NumericUpDown();
		this.lblSdoHint = new System.Windows.Forms.Label();
		this.grpSdoObject = new System.Windows.Forms.GroupBox();
		this.lblQuickObjectCap = new System.Windows.Forms.Label();
		this.cmbQuickObject = new System.Windows.Forms.ComboBox();
		this.lblHGroupCap = new System.Windows.Forms.Label();
		this.numHGroup = new System.Windows.Forms.NumericUpDown();
		this.lblHDash = new System.Windows.Forms.Label();
		this.numHOffset = new System.Windows.Forms.NumericUpDown();
		this.btnFillFromHParam = new System.Windows.Forms.Button();
		this.lblHNote = new System.Windows.Forms.Label();
		this.lblIndexCap = new System.Windows.Forms.Label();
		this.txtIndex = new System.Windows.Forms.TextBox();
		this.lblSubIndexCap = new System.Windows.Forms.Label();
		this.txtSubIndex = new System.Windows.Forms.TextBox();
		this.lblTypeCap = new System.Windows.Forms.Label();
		this.cmbCoeType = new System.Windows.Forms.ComboBox();
		this.lblValueCap = new System.Windows.Forms.Label();
		this.txtValue = new System.Windows.Forms.TextBox();
		this.lblValueHint = new System.Windows.Forms.Label();
		this.grpSdoActions = new System.Windows.Forms.GroupBox();
		this.btnSdoRead = new System.Windows.Forms.Button();
		this.btnSdoWrite = new System.Windows.Forms.Button();
		this.btnPdoRead = new System.Windows.Forms.Button();
		this.btnPdoWrite = new System.Windows.Forms.Button();
		this.lblSdoResultCap = new System.Windows.Forms.Label();
		this.lblSdoResult = new System.Windows.Forms.Label();
		this.lvSdoHistory = new System.Windows.Forms.ListView();
		this.colHistTime = new System.Windows.Forms.ColumnHeader();
		this.colHistOp = new System.Windows.Forms.ColumnHeader();
		this.colHistIndex = new System.Windows.Forms.ColumnHeader();
		this.colHistSub = new System.Windows.Forms.ColumnHeader();
		this.colHistType = new System.Windows.Forms.ColumnHeader();
		this.colHistValue = new System.Windows.Forms.ColumnHeader();
		this.colHistResult = new System.Windows.Forms.ColumnHeader();
		this.tmrStatus = new System.Windows.Forms.Timer(this.components);
		this.dlgOpenConfig = new System.Windows.Forms.OpenFileDialog();
		this.panelTop.SuspendLayout();
		this.grpLog.SuspendLayout();
		this.panelLogTools.SuspendLayout();
		this.tabShell.SuspendLayout();
		this.pageSetting.SuspendLayout();
		this.tabMain.SuspendLayout();
		this.tabRing.SuspendLayout();
		this.grpRingControl.SuspendLayout();
		((System.ComponentModel.ISupportInitialize)this.numRing).BeginInit();
		this.grpSlaveState.SuspendLayout();
		((System.ComponentModel.ISupportInitialize)this.numSlaveId).BeginInit();
		this.grpEcatOpen.SuspendLayout();
		((System.ComponentModel.ISupportInitialize)this.numRing0Slaves).BeginInit();
		((System.ComponentModel.ISupportInitialize)this.numRing1Slaves).BeginInit();
		((System.ComponentModel.ISupportInitialize)this.numEcatTimeout).BeginInit();
		this.tabAxis.SuspendLayout();
		this.grpAxisOpen.SuspendLayout();
		((System.ComponentModel.ISupportInitialize)this.numPhysicalAxis).BeginInit();
		((System.ComponentModel.ISupportInitialize)this.numAxisSlaveId).BeginInit();
		((System.ComponentModel.ISupportInitialize)this.numAxisSubId).BeginInit();
		this.grpServo.SuspendLayout();
		this.grpAxisStatus.SuspendLayout();
		this.grpMotionIo.SuspendLayout();
		this.tabJogPtp.SuspendLayout();
		this.grpJog.SuspendLayout();
		this.grpPtp.SuspendLayout();
		this.grpQuickStatus.SuspendLayout();
		this.grpCalib.SuspendLayout();
		this.tabHoming.SuspendLayout();
		this.grpHomingParams.SuspendLayout();
		this.grpHomingRun.SuspendLayout();
		this.grpOrigin.SuspendLayout();
		this.tabSdo.SuspendLayout();
		this.grpSdoTarget.SuspendLayout();
		((System.ComponentModel.ISupportInitialize)this.numSdoRing).BeginInit();
		((System.ComponentModel.ISupportInitialize)this.numSdoSlaveId).BeginInit();
		this.grpSdoObject.SuspendLayout();
		((System.ComponentModel.ISupportInitialize)this.numHGroup).BeginInit();
		((System.ComponentModel.ISupportInitialize)this.numHOffset).BeginInit();
		this.grpSdoActions.SuspendLayout();
		base.SuspendLayout();
		this.panelTop.Controls.Add(this.lblDevice);
		this.panelTop.Controls.Add(this.cmbDevice);
		this.panelTop.Controls.Add(this.btnRefreshDevices);
		this.panelTop.Controls.Add(this.btnOpenDevice);
		this.panelTop.Controls.Add(this.btnCloseDevice);
		this.panelTop.Controls.Add(this.lblConnState);
		this.panelTop.Dock = System.Windows.Forms.DockStyle.Top;
		this.panelTop.Location = new System.Drawing.Point(0, 0);
		this.panelTop.Name = "panelTop";
		this.panelTop.Size = new System.Drawing.Size(1024, 44);
		this.panelTop.TabIndex = 0;
		this.lblDevice.AutoSize = true;
		this.lblDevice.Location = new System.Drawing.Point(12, 14);
		this.lblDevice.Name = "lblDevice";
		this.lblDevice.Size = new System.Drawing.Size(50, 16);
		this.lblDevice.TabIndex = 0;
		this.lblDevice.Text = "Card:";
		this.cmbDevice.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
		this.cmbDevice.Location = new System.Drawing.Point(70, 10);
		this.cmbDevice.Name = "cmbDevice";
		this.cmbDevice.Size = new System.Drawing.Size(330, 24);
		this.cmbDevice.TabIndex = 1;
		this.btnRefreshDevices.Location = new System.Drawing.Point(408, 9);
		this.btnRefreshDevices.Name = "btnRefreshDevices";
		this.btnRefreshDevices.Size = new System.Drawing.Size(80, 26);
		this.btnRefreshDevices.TabIndex = 2;
		this.btnRefreshDevices.Text = "Refresh";
		this.btnRefreshDevices.UseVisualStyleBackColor = true;
		this.btnRefreshDevices.Click += new System.EventHandler(this.btnRefreshDevices_Click);
		this.btnOpenDevice.Location = new System.Drawing.Point(496, 9);
		this.btnOpenDevice.Name = "btnOpenDevice";
		this.btnOpenDevice.Size = new System.Drawing.Size(80, 26);
		this.btnOpenDevice.TabIndex = 3;
		this.btnOpenDevice.Text = "Open";
		this.btnOpenDevice.UseVisualStyleBackColor = true;
		this.btnOpenDevice.Click += new System.EventHandler(this.btnOpenDevice_Click);
		this.btnCloseDevice.Location = new System.Drawing.Point(582, 9);
		this.btnCloseDevice.Name = "btnCloseDevice";
		this.btnCloseDevice.Size = new System.Drawing.Size(80, 26);
		this.btnCloseDevice.TabIndex = 4;
		this.btnCloseDevice.Text = "Close";
		this.btnCloseDevice.UseVisualStyleBackColor = true;
		this.btnCloseDevice.Click += new System.EventHandler(this.btnCloseDevice_Click);
		this.lblConnState.AutoSize = true;
		this.lblConnState.Location = new System.Drawing.Point(676, 14);
		this.lblConnState.Name = "lblConnState";
		this.lblConnState.Size = new System.Drawing.Size(120, 16);
		this.lblConnState.TabIndex = 5;
		this.lblConnState.Text = "Not connected";
		this.grpLog.Controls.Add(this.txtLog);
		this.grpLog.Controls.Add(this.panelLogTools);
		this.grpLog.Dock = System.Windows.Forms.DockStyle.Bottom;
		this.grpLog.Location = new System.Drawing.Point(0, 610);
		this.grpLog.Name = "grpLog";
		this.grpLog.Padding = new System.Windows.Forms.Padding(6);
		this.grpLog.Size = new System.Drawing.Size(1024, 170);
		this.grpLog.TabIndex = 2;
		this.grpLog.TabStop = false;
		this.grpLog.Text = "Log";
		this.txtLog.Dock = System.Windows.Forms.DockStyle.Fill;
		this.txtLog.Font = new System.Drawing.Font("Consolas", 9f);
		this.txtLog.Location = new System.Drawing.Point(6, 22);
		this.txtLog.Multiline = true;
		this.txtLog.Name = "txtLog";
		this.txtLog.ReadOnly = true;
		this.txtLog.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
		this.txtLog.Size = new System.Drawing.Size(1012, 110);
		this.txtLog.TabIndex = 0;
		this.panelLogTools.Controls.Add(this.btnClearLog);
		this.panelLogTools.Controls.Add(this.btnCopyLog);
		this.panelLogTools.Dock = System.Windows.Forms.DockStyle.Bottom;
		this.panelLogTools.Location = new System.Drawing.Point(6, 132);
		this.panelLogTools.Name = "panelLogTools";
		this.panelLogTools.Size = new System.Drawing.Size(1012, 32);
		this.panelLogTools.TabIndex = 1;
		this.btnClearLog.Location = new System.Drawing.Point(0, 3);
		this.btnClearLog.Name = "btnClearLog";
		this.btnClearLog.Size = new System.Drawing.Size(100, 26);
		this.btnClearLog.TabIndex = 0;
		this.btnClearLog.Text = "Clear";
		this.btnClearLog.UseVisualStyleBackColor = true;
		this.btnClearLog.Click += new System.EventHandler(this.btnClearLog_Click);
		this.btnCopyLog.Location = new System.Drawing.Point(106, 3);
		this.btnCopyLog.Name = "btnCopyLog";
		this.btnCopyLog.Size = new System.Drawing.Size(100, 26);
		this.btnCopyLog.TabIndex = 1;
		this.btnCopyLog.Text = "Copy";
		this.btnCopyLog.UseVisualStyleBackColor = true;
		this.btnCopyLog.Click += new System.EventHandler(this.btnCopyLog_Click);
		this.tabShell.Controls.Add(this.pageMain);
		this.tabShell.Controls.Add(this.pageEdit);
		this.tabShell.Controls.Add(this.pageSetting);
		this.tabShell.Dock = System.Windows.Forms.DockStyle.Fill;
		this.tabShell.Location = new System.Drawing.Point(0, 44);
		this.tabShell.Name = "tabShell";
		this.tabShell.SelectedIndex = 0;
		this.tabShell.Size = new System.Drawing.Size(1024, 566);
		this.tabShell.TabIndex = 1;
		this.pageMain.Location = new System.Drawing.Point(4, 25);
		this.pageMain.Name = "pageMain";
		this.pageMain.Padding = new System.Windows.Forms.Padding(3);
		this.pageMain.Size = new System.Drawing.Size(1016, 537);
		this.pageMain.TabIndex = 0;
		this.pageMain.Text = "MAIN";
		this.pageMain.UseVisualStyleBackColor = true;
		this.pageEdit.Location = new System.Drawing.Point(4, 25);
		this.pageEdit.Name = "pageEdit";
		this.pageEdit.Padding = new System.Windows.Forms.Padding(3);
		this.pageEdit.Size = new System.Drawing.Size(1016, 537);
		this.pageEdit.TabIndex = 1;
		this.pageEdit.Text = "EDIT";
		this.pageEdit.UseVisualStyleBackColor = true;
		this.pageSetting.Controls.Add(this.tabMain);
		this.pageSetting.Location = new System.Drawing.Point(4, 25);
		this.pageSetting.Name = "pageSetting";
		this.pageSetting.Size = new System.Drawing.Size(1016, 537);
		this.pageSetting.TabIndex = 2;
		this.pageSetting.Text = "SETTING";
		this.pageSetting.UseVisualStyleBackColor = true;
		this.tabMain.Controls.Add(this.tabRing);
		this.tabMain.Controls.Add(this.tabAxis);
		this.tabMain.Controls.Add(this.tabJogPtp);
		this.tabMain.Controls.Add(this.tabHoming);
		this.tabMain.Controls.Add(this.tabSdo);
		this.tabMain.Dock = System.Windows.Forms.DockStyle.Fill;
		this.tabMain.Location = new System.Drawing.Point(0, 44);
		this.tabMain.Name = "tabMain";
		this.tabMain.SelectedIndex = 0;
		this.tabMain.Size = new System.Drawing.Size(1024, 566);
		this.tabMain.TabIndex = 1;
		this.tabRing.Controls.Add(this.grpRingControl);
		this.tabRing.Controls.Add(this.lvSlaves);
		this.tabRing.Controls.Add(this.grpSlaveState);
		this.tabRing.Controls.Add(this.grpEcatOpen);
		this.tabRing.Location = new System.Drawing.Point(4, 25);
		this.tabRing.Name = "tabRing";
		this.tabRing.Size = new System.Drawing.Size(1016, 537);
		this.tabRing.TabIndex = 0;
		this.tabRing.Text = "1. Ring / Slave";
		this.tabRing.UseVisualStyleBackColor = true;
		this.grpRingControl.Controls.Add(this.lblRing);
		this.grpRingControl.Controls.Add(this.numRing);
		this.grpRingControl.Controls.Add(this.btnStartRing);
		this.grpRingControl.Controls.Add(this.btnStopRing);
		this.grpRingControl.Controls.Add(this.btnResetRing);
		this.grpRingControl.Controls.Add(this.btnScanSlaves);
		this.grpRingControl.Controls.Add(this.lblComStateCap);
		this.grpRingControl.Controls.Add(this.lblComState);
		this.grpRingControl.Controls.Add(this.lblCyclicCap);
		this.grpRingControl.Controls.Add(this.lblCyclic);
		this.grpRingControl.Controls.Add(this.btnLoadConfig);
		this.grpRingControl.Location = new System.Drawing.Point(12, 10);
		this.grpRingControl.Name = "grpRingControl";
		this.grpRingControl.Size = new System.Drawing.Size(986, 62);
		this.grpRingControl.TabIndex = 0;
		this.grpRingControl.TabStop = false;
		this.grpRingControl.Text = "EtherCAT ring";
		this.lblRing.AutoSize = true;
		this.lblRing.Location = new System.Drawing.Point(12, 27);
		this.lblRing.Name = "lblRing";
		this.lblRing.Size = new System.Drawing.Size(36, 16);
		this.lblRing.TabIndex = 0;
		this.lblRing.Text = "Ring:";
		this.numRing.Location = new System.Drawing.Point(52, 24);
		this.numRing.Maximum = new decimal(new int[4] { 1, 0, 0, 0 });
		this.numRing.Name = "numRing";
		this.numRing.Size = new System.Drawing.Size(45, 22);
		this.numRing.TabIndex = 1;
		this.btnStartRing.Location = new System.Drawing.Point(105, 22);
		this.btnStartRing.Name = "btnStartRing";
		this.btnStartRing.Size = new System.Drawing.Size(85, 26);
		this.btnStartRing.TabIndex = 2;
		this.btnStartRing.Text = "Start";
		this.btnStartRing.UseVisualStyleBackColor = true;
		this.btnStartRing.Click += new System.EventHandler(this.btnStartRing_Click);
		this.btnStopRing.Location = new System.Drawing.Point(196, 22);
		this.btnStopRing.Name = "btnStopRing";
		this.btnStopRing.Size = new System.Drawing.Size(85, 26);
		this.btnStopRing.TabIndex = 3;
		this.btnStopRing.Text = "Stop";
		this.btnStopRing.UseVisualStyleBackColor = true;
		this.btnStopRing.Click += new System.EventHandler(this.btnStopRing_Click);
		this.btnResetRing.Location = new System.Drawing.Point(287, 22);
		this.btnResetRing.Name = "btnResetRing";
		this.btnResetRing.Size = new System.Drawing.Size(85, 26);
		this.btnResetRing.TabIndex = 4;
		this.btnResetRing.Text = "Reset";
		this.btnResetRing.UseVisualStyleBackColor = true;
		this.btnResetRing.Click += new System.EventHandler(this.btnResetRing_Click);
		this.btnScanSlaves.Location = new System.Drawing.Point(378, 22);
		this.btnScanSlaves.Name = "btnScanSlaves";
		this.btnScanSlaves.Size = new System.Drawing.Size(110, 26);
		this.btnScanSlaves.TabIndex = 5;
		this.btnScanSlaves.Text = "Scan Slaves";
		this.btnScanSlaves.UseVisualStyleBackColor = true;
		this.btnScanSlaves.Click += new System.EventHandler(this.btnScanSlaves_Click);
		this.lblComStateCap.AutoSize = true;
		this.lblComStateCap.Location = new System.Drawing.Point(500, 27);
		this.lblComStateCap.Name = "lblComStateCap";
		this.lblComStateCap.Size = new System.Drawing.Size(80, 16);
		this.lblComStateCap.TabIndex = 6;
		this.lblComStateCap.Text = "Com status:";
		this.lblComState.AutoSize = true;
		this.lblComState.Location = new System.Drawing.Point(586, 27);
		this.lblComState.Name = "lblComState";
		this.lblComState.Size = new System.Drawing.Size(13, 16);
		this.lblComState.TabIndex = 7;
		this.lblComState.Text = "-";
		this.lblCyclicCap.AutoSize = true;
		this.lblCyclicCap.Location = new System.Drawing.Point(710, 27);
		this.lblCyclicCap.Name = "lblCyclicCap";
		this.lblCyclicCap.Size = new System.Drawing.Size(45, 16);
		this.lblCyclicCap.TabIndex = 8;
		this.lblCyclicCap.Text = "Cyclic:";
		this.lblCyclic.AutoSize = true;
		this.lblCyclic.Location = new System.Drawing.Point(760, 27);
		this.lblCyclic.Name = "lblCyclic";
		this.lblCyclic.Size = new System.Drawing.Size(13, 16);
		this.lblCyclic.TabIndex = 9;
		this.lblCyclic.Text = "-";
		this.btnLoadConfig.Location = new System.Drawing.Point(858, 22);
		this.btnLoadConfig.Name = "btnLoadConfig";
		this.btnLoadConfig.Size = new System.Drawing.Size(118, 26);
		this.btnLoadConfig.TabIndex = 10;
		this.btnLoadConfig.Text = "Load Config...";
		this.btnLoadConfig.UseVisualStyleBackColor = true;
		this.btnLoadConfig.Click += new System.EventHandler(this.btnLoadConfig_Click);
		this.lvSlaves.Columns.AddRange(new System.Windows.Forms.ColumnHeader[9] { this.colSlaveNo, this.colSlaveId, this.colSlavePosition, this.colSlaveName, this.colSlaveVendor, this.colSlaveProduct, this.colSlaveRevision, this.colSlaveSerial, this.colSlaveState });
		this.lvSlaves.FullRowSelect = true;
		this.lvSlaves.GridLines = true;
		this.lvSlaves.HideSelection = false;
		this.lvSlaves.Location = new System.Drawing.Point(12, 80);
		this.lvSlaves.MultiSelect = false;
		this.lvSlaves.Name = "lvSlaves";
		this.lvSlaves.Size = new System.Drawing.Size(986, 300);
		this.lvSlaves.TabIndex = 1;
		this.lvSlaves.UseCompatibleStateImageBehavior = false;
		this.lvSlaves.View = System.Windows.Forms.View.Details;
		this.lvSlaves.SelectedIndexChanged += new System.EventHandler(this.lvSlaves_SelectedIndexChanged);
		this.colSlaveNo.Text = "#";
		this.colSlaveNo.Width = 40;
		this.colSlaveId.Text = "Slave ID";
		this.colSlaveId.Width = 70;
		this.colSlavePosition.Text = "Position";
		this.colSlavePosition.Width = 70;
		this.colSlaveName.Text = "Device name";
		this.colSlaveName.Width = 210;
		this.colSlaveVendor.Text = "Vendor";
		this.colSlaveVendor.Width = 120;
		this.colSlaveProduct.Text = "Product code";
		this.colSlaveProduct.Width = 110;
		this.colSlaveRevision.Text = "Revision";
		this.colSlaveRevision.Width = 95;
		this.colSlaveSerial.Text = "Serial";
		this.colSlaveSerial.Width = 95;
		this.colSlaveState.Text = "State";
		this.colSlaveState.Width = 135;
		this.grpSlaveState.Controls.Add(this.lblSlaveIdCap);
		this.grpSlaveState.Controls.Add(this.numSlaveId);
		this.grpSlaveState.Controls.Add(this.lblTargetStateCap);
		this.grpSlaveState.Controls.Add(this.cmbSlaveState);
		this.grpSlaveState.Controls.Add(this.btnSetSlaveState);
		this.grpSlaveState.Controls.Add(this.btnReadSlaveState);
		this.grpSlaveState.Controls.Add(this.lblSlaveStateNow);
		this.grpSlaveState.Location = new System.Drawing.Point(12, 388);
		this.grpSlaveState.Name = "grpSlaveState";
		this.grpSlaveState.Size = new System.Drawing.Size(986, 62);
		this.grpSlaveState.TabIndex = 2;
		this.grpSlaveState.TabStop = false;
		this.grpSlaveState.Text = "Change slave state (INIT / PREOP / SAFEOP / OP)";
		this.lblSlaveIdCap.AutoSize = true;
		this.lblSlaveIdCap.Location = new System.Drawing.Point(12, 27);
		this.lblSlaveIdCap.Name = "lblSlaveIdCap";
		this.lblSlaveIdCap.Size = new System.Drawing.Size(60, 16);
		this.lblSlaveIdCap.TabIndex = 0;
		this.lblSlaveIdCap.Text = "Slave ID:";
		this.numSlaveId.Location = new System.Drawing.Point(78, 24);
		this.numSlaveId.Maximum = new decimal(new int[4] { 65535, 0, 0, 0 });
		this.numSlaveId.Name = "numSlaveId";
		this.numSlaveId.Size = new System.Drawing.Size(60, 22);
		this.numSlaveId.TabIndex = 1;
		this.lblTargetStateCap.AutoSize = true;
		this.lblTargetStateCap.Location = new System.Drawing.Point(152, 27);
		this.lblTargetStateCap.Name = "lblTargetStateCap";
		this.lblTargetStateCap.Size = new System.Drawing.Size(76, 16);
		this.lblTargetStateCap.TabIndex = 2;
		this.lblTargetStateCap.Text = "Go to:";
		this.cmbSlaveState.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
		this.cmbSlaveState.Location = new System.Drawing.Point(234, 24);
		this.cmbSlaveState.Name = "cmbSlaveState";
		this.cmbSlaveState.Size = new System.Drawing.Size(150, 24);
		this.cmbSlaveState.TabIndex = 3;
		this.btnSetSlaveState.Location = new System.Drawing.Point(394, 22);
		this.btnSetSlaveState.Name = "btnSetSlaveState";
		this.btnSetSlaveState.Size = new System.Drawing.Size(100, 26);
		this.btnSetSlaveState.TabIndex = 4;
		this.btnSetSlaveState.Text = "Set State";
		this.btnSetSlaveState.UseVisualStyleBackColor = true;
		this.btnSetSlaveState.Click += new System.EventHandler(this.btnSetSlaveState_Click);
		this.btnReadSlaveState.Location = new System.Drawing.Point(500, 22);
		this.btnReadSlaveState.Name = "btnReadSlaveState";
		this.btnReadSlaveState.Size = new System.Drawing.Size(100, 26);
		this.btnReadSlaveState.TabIndex = 5;
		this.btnReadSlaveState.Text = "Read State";
		this.btnReadSlaveState.UseVisualStyleBackColor = true;
		this.btnReadSlaveState.Click += new System.EventHandler(this.btnReadSlaveState_Click);
		this.lblSlaveStateNow.AutoSize = true;
		this.lblSlaveStateNow.Location = new System.Drawing.Point(612, 27);
		this.lblSlaveStateNow.Name = "lblSlaveStateNow";
		this.lblSlaveStateNow.Size = new System.Drawing.Size(13, 16);
		this.lblSlaveStateNow.TabIndex = 6;
		this.lblSlaveStateNow.Text = "-";
		this.grpEcatOpen.Controls.Add(this.lblRing0Cap);
		this.grpEcatOpen.Controls.Add(this.numRing0Slaves);
		this.grpEcatOpen.Controls.Add(this.lblRing1Cap);
		this.grpEcatOpen.Controls.Add(this.numRing1Slaves);
		this.grpEcatOpen.Controls.Add(this.lblEcatTimeoutCap);
		this.grpEcatOpen.Controls.Add(this.numEcatTimeout);
		this.grpEcatOpen.Controls.Add(this.btnEcatOpen);
		this.grpEcatOpen.Controls.Add(this.lblEcatOpenNote);
		this.grpEcatOpen.Location = new System.Drawing.Point(12, 458);
		this.grpEcatOpen.Name = "grpEcatOpen";
		this.grpEcatOpen.Size = new System.Drawing.Size(986, 66);
		this.grpEcatOpen.TabIndex = 3;
		this.grpEcatOpen.TabStop = false;
		this.grpEcatOpen.Text = "Open card and wait for slaves (use when no config is saved on the card)";
		this.lblRing0Cap.AutoSize = true;
		this.lblRing0Cap.Location = new System.Drawing.Point(12, 28);
		this.lblRing0Cap.Name = "lblRing0Cap";
		this.lblRing0Cap.Size = new System.Drawing.Size(110, 16);
		this.lblRing0Cap.TabIndex = 0;
		this.lblRing0Cap.Text = "Slaves on Ring0:";
		this.numRing0Slaves.Location = new System.Drawing.Point(128, 25);
		this.numRing0Slaves.Maximum = new decimal(new int[4] { 100, 0, 0, 0 });
		this.numRing0Slaves.Name = "numRing0Slaves";
		this.numRing0Slaves.Size = new System.Drawing.Size(50, 22);
		this.numRing0Slaves.TabIndex = 1;
		this.numRing0Slaves.Value = new decimal(new int[4] { 1, 0, 0, 0 });
		this.lblRing1Cap.AutoSize = true;
		this.lblRing1Cap.Location = new System.Drawing.Point(194, 28);
		this.lblRing1Cap.Name = "lblRing1Cap";
		this.lblRing1Cap.Size = new System.Drawing.Size(70, 16);
		this.lblRing1Cap.TabIndex = 2;
		this.lblRing1Cap.Text = "Ring1:";
		this.numRing1Slaves.Location = new System.Drawing.Point(258, 25);
		this.numRing1Slaves.Maximum = new decimal(new int[4] { 100, 0, 0, 0 });
		this.numRing1Slaves.Name = "numRing1Slaves";
		this.numRing1Slaves.Size = new System.Drawing.Size(50, 22);
		this.numRing1Slaves.TabIndex = 3;
		this.lblEcatTimeoutCap.AutoSize = true;
		this.lblEcatTimeoutCap.Location = new System.Drawing.Point(324, 28);
		this.lblEcatTimeoutCap.Name = "lblEcatTimeoutCap";
		this.lblEcatTimeoutCap.Size = new System.Drawing.Size(80, 16);
		this.lblEcatTimeoutCap.TabIndex = 4;
		this.lblEcatTimeoutCap.Text = "Timeout (ms):";
		this.numEcatTimeout.Increment = new decimal(new int[4] { 500, 0, 0, 0 });
		this.numEcatTimeout.Location = new System.Drawing.Point(414, 25);
		this.numEcatTimeout.Maximum = new decimal(new int[4] { 60000, 0, 0, 0 });
		this.numEcatTimeout.Name = "numEcatTimeout";
		this.numEcatTimeout.Size = new System.Drawing.Size(70, 22);
		this.numEcatTimeout.TabIndex = 5;
		this.numEcatTimeout.Value = new decimal(new int[4] { 5000, 0, 0, 0 });
		this.btnEcatOpen.Location = new System.Drawing.Point(496, 23);
		this.btnEcatOpen.Name = "btnEcatOpen";
		this.btnEcatOpen.Size = new System.Drawing.Size(130, 26);
		this.btnEcatOpen.TabIndex = 6;
		this.btnEcatOpen.Text = "ECAT Open";
		this.btnEcatOpen.UseVisualStyleBackColor = true;
		this.btnEcatOpen.Click += new System.EventHandler(this.btnEcatOpen_Click);
		this.lblEcatOpenNote.AutoSize = true;
		this.lblEcatOpenNote.ForeColor = System.Drawing.SystemColors.GrayText;
		this.lblEcatOpenNote.Location = new System.Drawing.Point(638, 28);
		this.lblEcatOpenNote.Name = "lblEcatOpenNote";
		this.lblEcatOpenNote.Size = new System.Drawing.Size(330, 16);
		this.lblEcatOpenNote.TabIndex = 7;
		this.lblEcatOpenNote.Text = "Alternative to Open at the top — card must be closed first";
		this.tabAxis.Controls.Add(this.grpAxisOpen);
		this.tabAxis.Controls.Add(this.grpServo);
		this.tabAxis.Controls.Add(this.grpAxisStatus);
		this.tabAxis.Controls.Add(this.grpMotionIo);
		this.tabAxis.Location = new System.Drawing.Point(4, 25);
		this.tabAxis.Name = "tabAxis";
		this.tabAxis.Size = new System.Drawing.Size(1016, 537);
		this.tabAxis.TabIndex = 1;
		this.tabAxis.Text = "2. Axis / Status";
		this.tabAxis.UseVisualStyleBackColor = true;
		this.grpAxisOpen.Controls.Add(this.rbByPhysical);
		this.grpAxisOpen.Controls.Add(this.numPhysicalAxis);
		this.grpAxisOpen.Controls.Add(this.rbBySlaveId);
		this.grpAxisOpen.Controls.Add(this.numAxisSlaveId);
		this.grpAxisOpen.Controls.Add(this.lblSubIdCap);
		this.grpAxisOpen.Controls.Add(this.numAxisSubId);
		this.grpAxisOpen.Controls.Add(this.btnOpenAxis);
		this.grpAxisOpen.Controls.Add(this.btnCloseAxis);
		this.grpAxisOpen.Controls.Add(this.lblPpuCap);
		this.grpAxisOpen.Controls.Add(this.txtPpu);
		this.grpAxisOpen.Controls.Add(this.lblPpuDenCap);
		this.grpAxisOpen.Controls.Add(this.txtPpuDenominator);
		this.grpAxisOpen.Controls.Add(this.btnApplyPpu);
		this.grpAxisOpen.Controls.Add(this.btnReadPpu);
		this.grpAxisOpen.Location = new System.Drawing.Point(12, 10);
		this.grpAxisOpen.Name = "grpAxisOpen";
		this.grpAxisOpen.Size = new System.Drawing.Size(986, 86);
		this.grpAxisOpen.TabIndex = 0;
		this.grpAxisOpen.TabStop = false;
		this.grpAxisOpen.Text = "Open axis and scaling";
		this.rbByPhysical.AutoSize = true;
		this.rbByPhysical.Checked = true;
		this.rbByPhysical.Location = new System.Drawing.Point(14, 24);
		this.rbByPhysical.Name = "rbByPhysical";
		this.rbByPhysical.Size = new System.Drawing.Size(180, 20);
		this.rbByPhysical.TabIndex = 0;
		this.rbByPhysical.TabStop = true;
		this.rbByPhysical.Text = "By axis number";
		this.rbByPhysical.UseVisualStyleBackColor = true;
		this.numPhysicalAxis.Location = new System.Drawing.Point(210, 23);
		this.numPhysicalAxis.Maximum = new decimal(new int[4] { 63, 0, 0, 0 });
		this.numPhysicalAxis.Name = "numPhysicalAxis";
		this.numPhysicalAxis.Size = new System.Drawing.Size(60, 22);
		this.numPhysicalAxis.TabIndex = 1;
		this.rbBySlaveId.AutoSize = true;
		this.rbBySlaveId.Location = new System.Drawing.Point(14, 52);
		this.rbBySlaveId.Name = "rbBySlaveId";
		this.rbBySlaveId.Size = new System.Drawing.Size(190, 20);
		this.rbBySlaveId.TabIndex = 2;
		this.rbBySlaveId.Text = "By EtherCAT Slave ID";
		this.rbBySlaveId.UseVisualStyleBackColor = true;
		this.numAxisSlaveId.Location = new System.Drawing.Point(210, 51);
		this.numAxisSlaveId.Maximum = new decimal(new int[4] { 65535, 0, 0, 0 });
		this.numAxisSlaveId.Name = "numAxisSlaveId";
		this.numAxisSlaveId.Size = new System.Drawing.Size(60, 22);
		this.numAxisSlaveId.TabIndex = 3;
		this.lblSubIdCap.AutoSize = true;
		this.lblSubIdCap.Location = new System.Drawing.Point(280, 54);
		this.lblSubIdCap.Name = "lblSubIdCap";
		this.lblSubIdCap.Size = new System.Drawing.Size(45, 16);
		this.lblSubIdCap.TabIndex = 4;
		this.lblSubIdCap.Text = "SubID:";
		this.numAxisSubId.Location = new System.Drawing.Point(330, 51);
		this.numAxisSubId.Maximum = new decimal(new int[4] { 255, 0, 0, 0 });
		this.numAxisSubId.Name = "numAxisSubId";
		this.numAxisSubId.Size = new System.Drawing.Size(50, 22);
		this.numAxisSubId.TabIndex = 5;
		this.btnOpenAxis.Location = new System.Drawing.Point(400, 22);
		this.btnOpenAxis.Name = "btnOpenAxis";
		this.btnOpenAxis.Size = new System.Drawing.Size(110, 26);
		this.btnOpenAxis.TabIndex = 6;
		this.btnOpenAxis.Text = "Open Axis";
		this.btnOpenAxis.UseVisualStyleBackColor = true;
		this.btnOpenAxis.Click += new System.EventHandler(this.btnOpenAxis_Click);
		this.btnCloseAxis.Location = new System.Drawing.Point(400, 50);
		this.btnCloseAxis.Name = "btnCloseAxis";
		this.btnCloseAxis.Size = new System.Drawing.Size(110, 26);
		this.btnCloseAxis.TabIndex = 7;
		this.btnCloseAxis.Text = "Close Axis";
		this.btnCloseAxis.UseVisualStyleBackColor = true;
		this.btnCloseAxis.Click += new System.EventHandler(this.btnCloseAxis_Click);
		this.lblPpuCap.AutoSize = true;
		this.lblPpuCap.Location = new System.Drawing.Point(536, 26);
		this.lblPpuCap.Name = "lblPpuCap";
		this.lblPpuCap.Size = new System.Drawing.Size(130, 16);
		this.lblPpuCap.TabIndex = 8;
		this.lblPpuCap.Text = "PPU (pulse/unit):";
		this.txtPpu.Location = new System.Drawing.Point(676, 23);
		this.txtPpu.Name = "txtPpu";
		this.txtPpu.Size = new System.Drawing.Size(120, 22);
		this.txtPpu.TabIndex = 9;
		this.txtPpu.Text = "8388608";
		this.lblPpuDenCap.AutoSize = true;
		this.lblPpuDenCap.Location = new System.Drawing.Point(536, 54);
		this.lblPpuDenCap.Name = "lblPpuDenCap";
		this.lblPpuDenCap.Size = new System.Drawing.Size(130, 16);
		this.lblPpuDenCap.TabIndex = 10;
		this.lblPpuDenCap.Text = "PPU denominator:";
		this.txtPpuDenominator.Location = new System.Drawing.Point(676, 51);
		this.txtPpuDenominator.Name = "txtPpuDenominator";
		this.txtPpuDenominator.Size = new System.Drawing.Size(120, 22);
		this.txtPpuDenominator.TabIndex = 11;
		this.txtPpuDenominator.Text = "1";
		this.btnApplyPpu.Location = new System.Drawing.Point(806, 22);
		this.btnApplyPpu.Name = "btnApplyPpu";
		this.btnApplyPpu.Size = new System.Drawing.Size(80, 26);
		this.btnApplyPpu.TabIndex = 12;
		this.btnApplyPpu.Text = "Apply";
		this.btnApplyPpu.UseVisualStyleBackColor = true;
		this.btnApplyPpu.Click += new System.EventHandler(this.btnApplyPpu_Click);
		this.btnReadPpu.Location = new System.Drawing.Point(806, 50);
		this.btnReadPpu.Name = "btnReadPpu";
		this.btnReadPpu.Size = new System.Drawing.Size(80, 26);
		this.btnReadPpu.TabIndex = 13;
		this.btnReadPpu.Text = "Read";
		this.btnReadPpu.UseVisualStyleBackColor = true;
		this.btnReadPpu.Click += new System.EventHandler(this.btnReadPpu_Click);
		this.grpServo.Controls.Add(this.btnServoOn);
		this.grpServo.Controls.Add(this.btnServoOff);
		this.grpServo.Controls.Add(this.btnResetAxisError);
		this.grpServo.Controls.Add(this.btnAxisStopEmergency);
		this.grpServo.Location = new System.Drawing.Point(12, 104);
		this.grpServo.Name = "grpServo";
		this.grpServo.Size = new System.Drawing.Size(480, 66);
		this.grpServo.TabIndex = 1;
		this.grpServo.TabStop = false;
		this.grpServo.Text = "Servo";
		this.btnServoOn.Location = new System.Drawing.Point(14, 24);
		this.btnServoOn.Name = "btnServoOn";
		this.btnServoOn.Size = new System.Drawing.Size(105, 30);
		this.btnServoOn.TabIndex = 0;
		this.btnServoOn.Text = "Servo ON";
		this.btnServoOn.UseVisualStyleBackColor = true;
		this.btnServoOn.Click += new System.EventHandler(this.btnServoOn_Click);
		this.btnServoOff.Location = new System.Drawing.Point(127, 24);
		this.btnServoOff.Name = "btnServoOff";
		this.btnServoOff.Size = new System.Drawing.Size(105, 30);
		this.btnServoOff.TabIndex = 1;
		this.btnServoOff.Text = "Servo OFF";
		this.btnServoOff.UseVisualStyleBackColor = true;
		this.btnServoOff.Click += new System.EventHandler(this.btnServoOff_Click);
		this.btnResetAxisError.Location = new System.Drawing.Point(240, 24);
		this.btnResetAxisError.Name = "btnResetAxisError";
		this.btnResetAxisError.Size = new System.Drawing.Size(110, 30);
		this.btnResetAxisError.TabIndex = 2;
		this.btnResetAxisError.Text = "Reset Error";
		this.btnResetAxisError.UseVisualStyleBackColor = true;
		this.btnResetAxisError.Click += new System.EventHandler(this.btnResetAxisError_Click);
		this.btnAxisStopEmergency.Location = new System.Drawing.Point(358, 24);
		this.btnAxisStopEmergency.Name = "btnAxisStopEmergency";
		this.btnAxisStopEmergency.Size = new System.Drawing.Size(108, 30);
		this.btnAxisStopEmergency.TabIndex = 3;
		this.btnAxisStopEmergency.Text = "E-Stop";
		this.btnAxisStopEmergency.UseVisualStyleBackColor = true;
		this.btnAxisStopEmergency.Click += new System.EventHandler(this.btnStopEmergency_Click);
		this.grpAxisStatus.Controls.Add(this.lblCmdPosCap);
		this.grpAxisStatus.Controls.Add(this.lblCmdPos);
		this.grpAxisStatus.Controls.Add(this.lblActPosCap);
		this.grpAxisStatus.Controls.Add(this.lblActPos);
		this.grpAxisStatus.Controls.Add(this.lblCmdVelCap);
		this.grpAxisStatus.Controls.Add(this.lblCmdVel);
		this.grpAxisStatus.Controls.Add(this.lblAxStateCap);
		this.grpAxisStatus.Controls.Add(this.lblAxState);
		this.grpAxisStatus.Controls.Add(this.lblSvOnCap);
		this.grpAxisStatus.Controls.Add(this.lblSvOn);
		this.grpAxisStatus.Controls.Add(this.lblStatusWordCap);
		this.grpAxisStatus.Controls.Add(this.lblStatusWord);
		this.grpAxisStatus.Controls.Add(this.lblCiaStateCap);
		this.grpAxisStatus.Controls.Add(this.lblCiaState);
		this.grpAxisStatus.Controls.Add(this.lblControlWordCap);
		this.grpAxisStatus.Controls.Add(this.lblControlWord);
		this.grpAxisStatus.Controls.Add(this.lblOpModeCap);
		this.grpAxisStatus.Controls.Add(this.lblOpMode);
		this.grpAxisStatus.Controls.Add(this.lblAxErrorCap);
		this.grpAxisStatus.Controls.Add(this.lblAxError);
		this.grpAxisStatus.Controls.Add(this.lblOpenedAsCap);
		this.grpAxisStatus.Controls.Add(this.lblOpenedAs);
		this.grpAxisStatus.Location = new System.Drawing.Point(12, 178);
		this.grpAxisStatus.Name = "grpAxisStatus";
		this.grpAxisStatus.Size = new System.Drawing.Size(480, 340);
		this.grpAxisStatus.TabIndex = 2;
		this.grpAxisStatus.TabStop = false;
		this.grpAxisStatus.Text = "Axis state";
		this.lblCmdPosCap.AutoSize = true;
		this.lblCmdPosCap.Location = new System.Drawing.Point(14, 30);
		this.lblCmdPosCap.Name = "lblCmdPosCap";
		this.lblCmdPosCap.Size = new System.Drawing.Size(110, 16);
		this.lblCmdPosCap.TabIndex = 0;
		this.lblCmdPosCap.Text = "Command position";
		this.lblCmdPos.AutoSize = true;
		this.lblCmdPos.Location = new System.Drawing.Point(170, 30);
		this.lblCmdPos.Name = "lblCmdPos";
		this.lblCmdPos.Size = new System.Drawing.Size(13, 16);
		this.lblCmdPos.TabIndex = 1;
		this.lblCmdPos.Text = "-";
		this.lblActPosCap.AutoSize = true;
		this.lblActPosCap.Location = new System.Drawing.Point(14, 58);
		this.lblActPosCap.Name = "lblActPosCap";
		this.lblActPosCap.Size = new System.Drawing.Size(110, 16);
		this.lblActPosCap.TabIndex = 2;
		this.lblActPosCap.Text = "Actual position";
		this.lblActPos.AutoSize = true;
		this.lblActPos.Location = new System.Drawing.Point(170, 58);
		this.lblActPos.Name = "lblActPos";
		this.lblActPos.Size = new System.Drawing.Size(13, 16);
		this.lblActPos.TabIndex = 3;
		this.lblActPos.Text = "-";
		this.lblCmdVelCap.AutoSize = true;
		this.lblCmdVelCap.Location = new System.Drawing.Point(14, 86);
		this.lblCmdVelCap.Name = "lblCmdVelCap";
		this.lblCmdVelCap.Size = new System.Drawing.Size(110, 16);
		this.lblCmdVelCap.TabIndex = 4;
		this.lblCmdVelCap.Text = "Command velocity";
		this.lblCmdVel.AutoSize = true;
		this.lblCmdVel.Location = new System.Drawing.Point(170, 86);
		this.lblCmdVel.Name = "lblCmdVel";
		this.lblCmdVel.Size = new System.Drawing.Size(13, 16);
		this.lblCmdVel.TabIndex = 5;
		this.lblCmdVel.Text = "-";
		this.lblAxStateCap.AutoSize = true;
		this.lblAxStateCap.Location = new System.Drawing.Point(14, 114);
		this.lblAxStateCap.Name = "lblAxStateCap";
		this.lblAxStateCap.Size = new System.Drawing.Size(110, 16);
		this.lblAxStateCap.TabIndex = 6;
		this.lblAxStateCap.Text = "Axis state";
		this.lblAxState.AutoSize = true;
		this.lblAxState.Location = new System.Drawing.Point(170, 114);
		this.lblAxState.Name = "lblAxState";
		this.lblAxState.Size = new System.Drawing.Size(13, 16);
		this.lblAxState.TabIndex = 7;
		this.lblAxState.Text = "-";
		this.lblSvOnCap.AutoSize = true;
		this.lblSvOnCap.Location = new System.Drawing.Point(14, 142);
		this.lblSvOnCap.Name = "lblSvOnCap";
		this.lblSvOnCap.Size = new System.Drawing.Size(110, 16);
		this.lblSvOnCap.TabIndex = 8;
		this.lblSvOnCap.Text = "Servo";
		this.lblSvOn.AutoSize = true;
		this.lblSvOn.Location = new System.Drawing.Point(170, 142);
		this.lblSvOn.Name = "lblSvOn";
		this.lblSvOn.Size = new System.Drawing.Size(13, 16);
		this.lblSvOn.TabIndex = 9;
		this.lblSvOn.Text = "-";
		this.lblStatusWordCap.AutoSize = true;
		this.lblStatusWordCap.Location = new System.Drawing.Point(14, 170);
		this.lblStatusWordCap.Name = "lblStatusWordCap";
		this.lblStatusWordCap.Size = new System.Drawing.Size(110, 16);
		this.lblStatusWordCap.TabIndex = 10;
		this.lblStatusWordCap.Text = "Statusword 0x6041";
		this.lblStatusWord.AutoSize = true;
		this.lblStatusWord.Location = new System.Drawing.Point(170, 170);
		this.lblStatusWord.Name = "lblStatusWord";
		this.lblStatusWord.Size = new System.Drawing.Size(13, 16);
		this.lblStatusWord.TabIndex = 11;
		this.lblStatusWord.Text = "-";
		this.lblCiaStateCap.AutoSize = true;
		this.lblCiaStateCap.Location = new System.Drawing.Point(14, 198);
		this.lblCiaStateCap.Name = "lblCiaStateCap";
		this.lblCiaStateCap.Size = new System.Drawing.Size(110, 16);
		this.lblCiaStateCap.TabIndex = 12;
		this.lblCiaStateCap.Text = "CiA402 state";
		this.lblCiaState.AutoSize = true;
		this.lblCiaState.Location = new System.Drawing.Point(170, 198);
		this.lblCiaState.Name = "lblCiaState";
		this.lblCiaState.Size = new System.Drawing.Size(13, 16);
		this.lblCiaState.TabIndex = 13;
		this.lblCiaState.Text = "-";
		this.lblControlWordCap.AutoSize = true;
		this.lblControlWordCap.Location = new System.Drawing.Point(14, 226);
		this.lblControlWordCap.Name = "lblControlWordCap";
		this.lblControlWordCap.Size = new System.Drawing.Size(110, 16);
		this.lblControlWordCap.TabIndex = 14;
		this.lblControlWordCap.Text = "Controlword 0x6040";
		this.lblControlWord.AutoSize = true;
		this.lblControlWord.Location = new System.Drawing.Point(170, 226);
		this.lblControlWord.Name = "lblControlWord";
		this.lblControlWord.Size = new System.Drawing.Size(13, 16);
		this.lblControlWord.TabIndex = 15;
		this.lblControlWord.Text = "-";
		this.lblOpModeCap.AutoSize = true;
		this.lblOpModeCap.Location = new System.Drawing.Point(14, 254);
		this.lblOpModeCap.Name = "lblOpModeCap";
		this.lblOpModeCap.Size = new System.Drawing.Size(110, 16);
		this.lblOpModeCap.TabIndex = 16;
		this.lblOpModeCap.Text = "Operation mode";
		this.lblOpMode.AutoSize = true;
		this.lblOpMode.Location = new System.Drawing.Point(170, 254);
		this.lblOpMode.Name = "lblOpMode";
		this.lblOpMode.Size = new System.Drawing.Size(13, 16);
		this.lblOpMode.TabIndex = 17;
		this.lblOpMode.Text = "-";
		this.lblAxErrorCap.AutoSize = true;
		this.lblAxErrorCap.Location = new System.Drawing.Point(14, 282);
		this.lblAxErrorCap.Name = "lblAxErrorCap";
		this.lblAxErrorCap.Size = new System.Drawing.Size(110, 16);
		this.lblAxErrorCap.TabIndex = 18;
		this.lblAxErrorCap.Text = "Axis error code";
		this.lblAxError.AutoSize = true;
		this.lblAxError.Location = new System.Drawing.Point(170, 282);
		this.lblAxError.Name = "lblAxError";
		this.lblAxError.Size = new System.Drawing.Size(13, 16);
		this.lblAxError.TabIndex = 19;
		this.lblAxError.Text = "-";
		this.lblOpenedAsCap.AutoSize = true;
		this.lblOpenedAsCap.Location = new System.Drawing.Point(14, 310);
		this.lblOpenedAsCap.Name = "lblOpenedAsCap";
		this.lblOpenedAsCap.Size = new System.Drawing.Size(110, 16);
		this.lblOpenedAsCap.TabIndex = 20;
		this.lblOpenedAsCap.Text = "Opened as";
		this.lblOpenedAs.AutoSize = true;
		this.lblOpenedAs.Location = new System.Drawing.Point(170, 310);
		this.lblOpenedAs.Name = "lblOpenedAs";
		this.lblOpenedAs.Size = new System.Drawing.Size(13, 16);
		this.lblOpenedAs.TabIndex = 21;
		this.lblOpenedAs.Text = "-";
		this.grpMotionIo.Controls.Add(this.lblIoRdy);
		this.grpMotionIo.Controls.Add(this.lblIoAlm);
		this.grpMotionIo.Controls.Add(this.lblIoLmtP);
		this.grpMotionIo.Controls.Add(this.lblIoLmtN);
		this.grpMotionIo.Controls.Add(this.lblIoOrg);
		this.grpMotionIo.Controls.Add(this.lblIoEmg);
		this.grpMotionIo.Controls.Add(this.lblIoInp);
		this.grpMotionIo.Controls.Add(this.lblIoSvOn);
		this.grpMotionIo.Controls.Add(this.lblIoAlrm);
		this.grpMotionIo.Controls.Add(this.lblIoSLmtP);
		this.grpMotionIo.Controls.Add(this.lblIoSLmtN);
		this.grpMotionIo.Controls.Add(this.lblIoSd);
		this.grpMotionIo.Controls.Add(this.chkAutoRefresh);
		this.grpMotionIo.Controls.Add(this.lblMotionIoNote);
		this.grpMotionIo.Location = new System.Drawing.Point(504, 104);
		this.grpMotionIo.Name = "grpMotionIo";
		this.grpMotionIo.Size = new System.Drawing.Size(494, 414);
		this.grpMotionIo.TabIndex = 3;
		this.grpMotionIo.TabStop = false;
		this.grpMotionIo.Text = "Motion I/O";
		this.lblIoRdy.BorderStyle = System.Windows.Forms.BorderStyle.Fixed3D;
		this.lblIoRdy.Location = new System.Drawing.Point(16, 30);
		this.lblIoRdy.Name = "lblIoRdy";
		this.lblIoRdy.Size = new System.Drawing.Size(145, 34);
		this.lblIoRdy.TabIndex = 0;
		this.lblIoRdy.Text = "RDY";
		this.lblIoRdy.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
		this.lblIoAlm.BorderStyle = System.Windows.Forms.BorderStyle.Fixed3D;
		this.lblIoAlm.Location = new System.Drawing.Point(171, 30);
		this.lblIoAlm.Name = "lblIoAlm";
		this.lblIoAlm.Size = new System.Drawing.Size(145, 34);
		this.lblIoAlm.TabIndex = 1;
		this.lblIoAlm.Text = "ALM";
		this.lblIoAlm.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
		this.lblIoLmtP.BorderStyle = System.Windows.Forms.BorderStyle.Fixed3D;
		this.lblIoLmtP.Location = new System.Drawing.Point(326, 30);
		this.lblIoLmtP.Name = "lblIoLmtP";
		this.lblIoLmtP.Size = new System.Drawing.Size(145, 34);
		this.lblIoLmtP.TabIndex = 2;
		this.lblIoLmtP.Text = "LMT +";
		this.lblIoLmtP.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
		this.lblIoLmtN.BorderStyle = System.Windows.Forms.BorderStyle.Fixed3D;
		this.lblIoLmtN.Location = new System.Drawing.Point(16, 72);
		this.lblIoLmtN.Name = "lblIoLmtN";
		this.lblIoLmtN.Size = new System.Drawing.Size(145, 34);
		this.lblIoLmtN.TabIndex = 3;
		this.lblIoLmtN.Text = "LMT −";
		this.lblIoLmtN.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
		this.lblIoOrg.BorderStyle = System.Windows.Forms.BorderStyle.Fixed3D;
		this.lblIoOrg.Location = new System.Drawing.Point(171, 72);
		this.lblIoOrg.Name = "lblIoOrg";
		this.lblIoOrg.Size = new System.Drawing.Size(145, 34);
		this.lblIoOrg.TabIndex = 4;
		this.lblIoOrg.Text = "ORG";
		this.lblIoOrg.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
		this.lblIoEmg.BorderStyle = System.Windows.Forms.BorderStyle.Fixed3D;
		this.lblIoEmg.Location = new System.Drawing.Point(326, 72);
		this.lblIoEmg.Name = "lblIoEmg";
		this.lblIoEmg.Size = new System.Drawing.Size(145, 34);
		this.lblIoEmg.TabIndex = 5;
		this.lblIoEmg.Text = "EMG";
		this.lblIoEmg.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
		this.lblIoInp.BorderStyle = System.Windows.Forms.BorderStyle.Fixed3D;
		this.lblIoInp.Location = new System.Drawing.Point(16, 114);
		this.lblIoInp.Name = "lblIoInp";
		this.lblIoInp.Size = new System.Drawing.Size(145, 34);
		this.lblIoInp.TabIndex = 6;
		this.lblIoInp.Text = "INP";
		this.lblIoInp.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
		this.lblIoSvOn.BorderStyle = System.Windows.Forms.BorderStyle.Fixed3D;
		this.lblIoSvOn.Location = new System.Drawing.Point(171, 114);
		this.lblIoSvOn.Name = "lblIoSvOn";
		this.lblIoSvOn.Size = new System.Drawing.Size(145, 34);
		this.lblIoSvOn.TabIndex = 7;
		this.lblIoSvOn.Text = "SVON";
		this.lblIoSvOn.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
		this.lblIoAlrm.BorderStyle = System.Windows.Forms.BorderStyle.Fixed3D;
		this.lblIoAlrm.Location = new System.Drawing.Point(326, 114);
		this.lblIoAlrm.Name = "lblIoAlrm";
		this.lblIoAlrm.Size = new System.Drawing.Size(145, 34);
		this.lblIoAlrm.TabIndex = 8;
		this.lblIoAlrm.Text = "ALRM";
		this.lblIoAlrm.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
		this.lblIoSLmtP.BorderStyle = System.Windows.Forms.BorderStyle.Fixed3D;
		this.lblIoSLmtP.Location = new System.Drawing.Point(16, 156);
		this.lblIoSLmtP.Name = "lblIoSLmtP";
		this.lblIoSLmtP.Size = new System.Drawing.Size(145, 34);
		this.lblIoSLmtP.TabIndex = 9;
		this.lblIoSLmtP.Text = "SLMT +";
		this.lblIoSLmtP.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
		this.lblIoSLmtN.BorderStyle = System.Windows.Forms.BorderStyle.Fixed3D;
		this.lblIoSLmtN.Location = new System.Drawing.Point(171, 156);
		this.lblIoSLmtN.Name = "lblIoSLmtN";
		this.lblIoSLmtN.Size = new System.Drawing.Size(145, 34);
		this.lblIoSLmtN.TabIndex = 10;
		this.lblIoSLmtN.Text = "SLMT −";
		this.lblIoSLmtN.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
		this.lblIoSd.BorderStyle = System.Windows.Forms.BorderStyle.Fixed3D;
		this.lblIoSd.Location = new System.Drawing.Point(326, 156);
		this.lblIoSd.Name = "lblIoSd";
		this.lblIoSd.Size = new System.Drawing.Size(145, 34);
		this.lblIoSd.TabIndex = 11;
		this.lblIoSd.Text = "SD";
		this.lblIoSd.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
		this.chkAutoRefresh.AutoSize = true;
		this.chkAutoRefresh.Checked = true;
		this.chkAutoRefresh.CheckState = System.Windows.Forms.CheckState.Checked;
		this.chkAutoRefresh.Location = new System.Drawing.Point(16, 206);
		this.chkAutoRefresh.Name = "chkAutoRefresh";
		this.chkAutoRefresh.Size = new System.Drawing.Size(250, 20);
		this.chkAutoRefresh.TabIndex = 12;
		this.chkAutoRefresh.Text = "Auto-refresh status every 100 ms";
		this.chkAutoRefresh.UseVisualStyleBackColor = true;
		this.chkAutoRefresh.CheckedChanged += new System.EventHandler(this.chkAutoRefresh_CheckedChanged);
		this.lblMotionIoNote.ForeColor = System.Drawing.SystemColors.GrayText;
		this.lblMotionIoNote.Location = new System.Drawing.Point(16, 236);
		this.lblMotionIoNote.Name = "lblMotionIoNote";
		this.lblMotionIoNote.Size = new System.Drawing.Size(460, 164);
		this.lblMotionIoNote.TabIndex = 13;
		this.lblMotionIoNote.Text = "These signals come from mAcm_AxGetMotionIO and reflect what the SV630N drive reports over EtherCAT (drive DIs, limit switches, home switch, in-position, etc.) — not the I/O of the PCI-1203 card itself.\r\n\r\nSVON = drive is in Operation enabled\r\nALM / ALRM = drive fault — press Reset Error to clear\r\nINP = in position\r\nSLMT = driver software position limit";
		this.tabJogPtp.Controls.Add(this.grpJog);
		this.tabJogPtp.Controls.Add(this.grpPtp);
		this.tabJogPtp.Controls.Add(this.grpQuickStatus);
		this.tabJogPtp.Controls.Add(this.grpCalib);
		this.tabJogPtp.Location = new System.Drawing.Point(4, 25);
		this.tabJogPtp.Name = "tabJogPtp";
		this.tabJogPtp.Size = new System.Drawing.Size(1016, 537);
		this.tabJogPtp.TabIndex = 2;
		this.tabJogPtp.Text = "3. Jog / PTP";
		this.tabJogPtp.UseVisualStyleBackColor = true;
		this.grpJog.Controls.Add(this.lblJogVelCap);
		this.grpJog.Controls.Add(this.txtJogVel);
		this.grpJog.Controls.Add(this.lblJogAccCap);
		this.grpJog.Controls.Add(this.txtJogAcc);
		this.grpJog.Controls.Add(this.lblJogDecCap);
		this.grpJog.Controls.Add(this.txtJogDec);
		this.grpJog.Controls.Add(this.btnApplyJog);
		this.grpJog.Controls.Add(this.lblJogModeCap);
		this.grpJog.Controls.Add(this.rbJogStep);
		this.grpJog.Controls.Add(this.rbJogContinuous);
		this.grpJog.Controls.Add(this.lblJogStepCap);
		this.grpJog.Controls.Add(this.txtJogStep);
		this.grpJog.Controls.Add(this.btnJogNeg);
		this.grpJog.Controls.Add(this.btnJogPos);
		this.grpJog.Controls.Add(this.btnJogStop);
		this.grpJog.Controls.Add(this.lblJogHint);
		this.grpJog.Location = new System.Drawing.Point(12, 10);
		this.grpJog.Name = "grpJog";
		this.grpJog.Size = new System.Drawing.Size(986, 150);
		this.grpJog.TabIndex = 0;
		this.grpJog.TabStop = false;
		this.grpJog.Text = "Jog — step / continuous";
		this.lblJogVelCap.AutoSize = true;
		this.lblJogVelCap.Location = new System.Drawing.Point(14, 29);
		this.lblJogVelCap.Name = "lblJogVelCap";
		this.lblJogVelCap.Size = new System.Drawing.Size(110, 16);
		this.lblJogVelCap.TabIndex = 0;
		this.lblJogVelCap.Text = "Velocity:";
		this.txtJogVel.Location = new System.Drawing.Point(128, 26);
		this.txtJogVel.Name = "txtJogVel";
		this.txtJogVel.Size = new System.Drawing.Size(110, 22);
		this.txtJogVel.TabIndex = 1;
		this.txtJogVel.Text = "1";
		this.lblJogAccCap.AutoSize = true;
		this.lblJogAccCap.Location = new System.Drawing.Point(252, 29);
		this.lblJogAccCap.Name = "lblJogAccCap";
		this.lblJogAccCap.Size = new System.Drawing.Size(40, 16);
		this.lblJogAccCap.TabIndex = 2;
		this.lblJogAccCap.Text = "Acc:";
		this.txtJogAcc.Location = new System.Drawing.Point(312, 26);
		this.txtJogAcc.Name = "txtJogAcc";
		this.txtJogAcc.Size = new System.Drawing.Size(110, 22);
		this.txtJogAcc.TabIndex = 3;
		this.txtJogAcc.Text = "10";
		this.lblJogDecCap.AutoSize = true;
		this.lblJogDecCap.Location = new System.Drawing.Point(436, 29);
		this.lblJogDecCap.Name = "lblJogDecCap";
		this.lblJogDecCap.Size = new System.Drawing.Size(40, 16);
		this.lblJogDecCap.TabIndex = 4;
		this.lblJogDecCap.Text = "Dec:";
		this.txtJogDec.Location = new System.Drawing.Point(496, 26);
		this.txtJogDec.Name = "txtJogDec";
		this.txtJogDec.Size = new System.Drawing.Size(110, 22);
		this.txtJogDec.TabIndex = 5;
		this.txtJogDec.Text = "10";
		this.btnApplyJog.Location = new System.Drawing.Point(620, 25);
		this.btnApplyJog.Name = "btnApplyJog";
		this.btnApplyJog.Size = new System.Drawing.Size(110, 26);
		this.btnApplyJog.TabIndex = 6;
		this.btnApplyJog.Text = "Apply Jog";
		this.btnApplyJog.UseVisualStyleBackColor = true;
		this.btnApplyJog.Click += new System.EventHandler(this.btnApplyJog_Click);
		this.lblJogModeCap.AutoSize = true;
		this.lblJogModeCap.Location = new System.Drawing.Point(14, 65);
		this.lblJogModeCap.Name = "lblJogModeCap";
		this.lblJogModeCap.Size = new System.Drawing.Size(110, 16);
		this.lblJogModeCap.TabIndex = 7;
		this.lblJogModeCap.Text = "Mode:";
		this.rbJogStep.AutoSize = true;
		this.rbJogStep.Checked = true;
		this.rbJogStep.Location = new System.Drawing.Point(128, 63);
		this.rbJogStep.Name = "rbJogStep";
		this.rbJogStep.Size = new System.Drawing.Size(110, 20);
		this.rbJogStep.TabIndex = 8;
		this.rbJogStep.TabStop = true;
		this.rbJogStep.Text = "Step (fixed distance)";
		this.rbJogStep.UseVisualStyleBackColor = true;
		this.rbJogStep.CheckedChanged += new System.EventHandler(this.rbJogMode_CheckedChanged);
		this.rbJogContinuous.AutoSize = true;
		this.rbJogContinuous.Location = new System.Drawing.Point(312, 63);
		this.rbJogContinuous.Name = "rbJogContinuous";
		this.rbJogContinuous.Size = new System.Drawing.Size(110, 20);
		this.rbJogContinuous.TabIndex = 9;
		this.rbJogContinuous.Text = "Continuous (hold)";
		this.rbJogContinuous.UseVisualStyleBackColor = true;
		this.lblJogStepCap.AutoSize = false;
		this.lblJogStepCap.Location = new System.Drawing.Point(446, 64);
		this.lblJogStepCap.Name = "lblJogStepCap";
		this.lblJogStepCap.Size = new System.Drawing.Size(108, 18);
		this.lblJogStepCap.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
		this.lblJogStepCap.TabIndex = 10;
		this.lblJogStepCap.Text = "Step:";
		this.txtJogStep.Location = new System.Drawing.Point(560, 62);
		this.txtJogStep.Name = "txtJogStep";
		this.txtJogStep.Size = new System.Drawing.Size(110, 22);
		this.txtJogStep.TabIndex = 11;
		this.txtJogStep.Text = "0.1";
		this.btnJogNeg.Location = new System.Drawing.Point(14, 98);
		this.btnJogNeg.Name = "btnJogNeg";
		this.btnJogNeg.Size = new System.Drawing.Size(150, 38);
		this.btnJogNeg.TabIndex = 12;
		this.btnJogNeg.Text = "◀  Jog −";
		this.btnJogNeg.UseVisualStyleBackColor = true;
		this.btnJogNeg.MouseDown += new System.Windows.Forms.MouseEventHandler(this.btnJogNeg_MouseDown);
		this.btnJogNeg.MouseUp += new System.Windows.Forms.MouseEventHandler(this.btnJog_MouseUp);
		this.btnJogPos.Location = new System.Drawing.Point(172, 98);
		this.btnJogPos.Name = "btnJogPos";
		this.btnJogPos.Size = new System.Drawing.Size(150, 38);
		this.btnJogPos.TabIndex = 13;
		this.btnJogPos.Text = "Jog +  ▶";
		this.btnJogPos.UseVisualStyleBackColor = true;
		this.btnJogPos.MouseDown += new System.Windows.Forms.MouseEventHandler(this.btnJogPos_MouseDown);
		this.btnJogPos.MouseUp += new System.Windows.Forms.MouseEventHandler(this.btnJog_MouseUp);
		this.btnJogStop.Location = new System.Drawing.Point(330, 98);
		this.btnJogStop.Name = "btnJogStop";
		this.btnJogStop.Size = new System.Drawing.Size(150, 38);
		this.btnJogStop.TabIndex = 14;
		this.btnJogStop.Text = "Stop";
		this.btnJogStop.UseVisualStyleBackColor = true;
		this.btnJogStop.Click += new System.EventHandler(this.btnJogStop_Click);
		this.lblJogHint.ForeColor = System.Drawing.SystemColors.GrayText;
		this.lblJogHint.Location = new System.Drawing.Point(496, 98);
		this.lblJogHint.Name = "lblJogHint";
		this.lblJogHint.Size = new System.Drawing.Size(474, 40);
		this.lblJogHint.TabIndex = 15;
		this.lblJogHint.Text = "Each click moves exactly one Step (relative to the command position).\r\nJog shares Vel high / Acc / Dec with PTP.";
		this.grpPtp.Controls.Add(this.lblVelHighCap);
		this.grpPtp.Controls.Add(this.txtVelHigh);
		this.grpPtp.Controls.Add(this.lblVelLowCap);
		this.grpPtp.Controls.Add(this.txtVelLow);
		this.grpPtp.Controls.Add(this.lblAccCap);
		this.grpPtp.Controls.Add(this.txtAcc);
		this.grpPtp.Controls.Add(this.lblDecCap);
		this.grpPtp.Controls.Add(this.txtDec);
		this.grpPtp.Controls.Add(this.lblJerkCap);
		this.grpPtp.Controls.Add(this.txtJerk);
		this.grpPtp.Controls.Add(this.btnApplyProfile);
		this.grpPtp.Controls.Add(this.btnReadProfile);
		this.grpPtp.Controls.Add(this.lblTargetCap);
		this.grpPtp.Controls.Add(this.txtTargetPosition);
		this.grpPtp.Controls.Add(this.rbAbsolute);
		this.grpPtp.Controls.Add(this.rbRelative);
		this.grpPtp.Controls.Add(this.btnMove);
		this.grpPtp.Controls.Add(this.btnStopDec);
		this.grpPtp.Controls.Add(this.btnStopEmg);
		this.grpPtp.Controls.Add(this.btnSetZero);
		this.grpPtp.Controls.Add(this.lblPtpNote);
		this.grpPtp.Location = new System.Drawing.Point(12, 168);
		this.grpPtp.Name = "grpPtp";
		this.grpPtp.Size = new System.Drawing.Size(986, 186);
		this.grpPtp.TabIndex = 1;
		this.grpPtp.TabStop = false;
		this.grpPtp.Text = "PTP — move to position";
		this.lblVelHighCap.AutoSize = true;
		this.lblVelHighCap.Location = new System.Drawing.Point(14, 29);
		this.lblVelHighCap.Name = "lblVelHighCap";
		this.lblVelHighCap.Size = new System.Drawing.Size(70, 16);
		this.lblVelHighCap.TabIndex = 0;
		this.lblVelHighCap.Text = "Vel high:";
		this.txtVelHigh.Location = new System.Drawing.Point(128, 26);
		this.txtVelHigh.Name = "txtVelHigh";
		this.txtVelHigh.Size = new System.Drawing.Size(110, 22);
		this.txtVelHigh.TabIndex = 1;
		this.txtVelHigh.Text = "5";
		this.lblVelLowCap.AutoSize = true;
		this.lblVelLowCap.Location = new System.Drawing.Point(252, 29);
		this.lblVelLowCap.Name = "lblVelLowCap";
		this.lblVelLowCap.Size = new System.Drawing.Size(64, 16);
		this.lblVelLowCap.TabIndex = 2;
		this.lblVelLowCap.Text = "Vel low:";
		this.txtVelLow.Location = new System.Drawing.Point(322, 26);
		this.txtVelLow.Name = "txtVelLow";
		this.txtVelLow.Size = new System.Drawing.Size(110, 22);
		this.txtVelLow.TabIndex = 3;
		this.txtVelLow.Text = "0.5";
		this.lblAccCap.AutoSize = true;
		this.lblAccCap.Location = new System.Drawing.Point(446, 29);
		this.lblAccCap.Name = "lblAccCap";
		this.lblAccCap.Size = new System.Drawing.Size(40, 16);
		this.lblAccCap.TabIndex = 4;
		this.lblAccCap.Text = "Acc:";
		this.txtAcc.Location = new System.Drawing.Point(496, 26);
		this.txtAcc.Name = "txtAcc";
		this.txtAcc.Size = new System.Drawing.Size(110, 22);
		this.txtAcc.TabIndex = 5;
		this.txtAcc.Text = "50";
		this.lblDecCap.AutoSize = true;
		this.lblDecCap.Location = new System.Drawing.Point(620, 29);
		this.lblDecCap.Name = "lblDecCap";
		this.lblDecCap.Size = new System.Drawing.Size(40, 16);
		this.lblDecCap.TabIndex = 6;
		this.lblDecCap.Text = "Dec:";
		this.txtDec.Location = new System.Drawing.Point(670, 26);
		this.txtDec.Name = "txtDec";
		this.txtDec.Size = new System.Drawing.Size(110, 22);
		this.txtDec.TabIndex = 7;
		this.txtDec.Text = "50";
		this.lblJerkCap.AutoSize = true;
		this.lblJerkCap.Location = new System.Drawing.Point(794, 29);
		this.lblJerkCap.Name = "lblJerkCap";
		this.lblJerkCap.Size = new System.Drawing.Size(44, 16);
		this.lblJerkCap.TabIndex = 8;
		this.lblJerkCap.Text = "Jerk:";
		this.txtJerk.Location = new System.Drawing.Point(844, 26);
		this.txtJerk.Name = "txtJerk";
		this.txtJerk.Size = new System.Drawing.Size(110, 22);
		this.txtJerk.TabIndex = 9;
		this.txtJerk.Text = "0";
		this.btnApplyProfile.Location = new System.Drawing.Point(128, 58);
		this.btnApplyProfile.Name = "btnApplyProfile";
		this.btnApplyProfile.Size = new System.Drawing.Size(120, 26);
		this.btnApplyProfile.TabIndex = 10;
		this.btnApplyProfile.Text = "Apply Profile";
		this.btnApplyProfile.UseVisualStyleBackColor = true;
		this.btnApplyProfile.Click += new System.EventHandler(this.btnApplyProfile_Click);
		this.btnReadProfile.Location = new System.Drawing.Point(256, 58);
		this.btnReadProfile.Name = "btnReadProfile";
		this.btnReadProfile.Size = new System.Drawing.Size(120, 26);
		this.btnReadProfile.TabIndex = 11;
		this.btnReadProfile.Text = "Read Profile";
		this.btnReadProfile.UseVisualStyleBackColor = true;
		this.btnReadProfile.Click += new System.EventHandler(this.btnReadProfile_Click);
		this.lblTargetCap.AutoSize = true;
		this.lblTargetCap.Location = new System.Drawing.Point(14, 104);
		this.lblTargetCap.Name = "lblTargetCap";
		this.lblTargetCap.Size = new System.Drawing.Size(110, 16);
		this.lblTargetCap.TabIndex = 12;
		this.lblTargetCap.Text = "Target position:";
		this.txtTargetPosition.Location = new System.Drawing.Point(128, 101);
		this.txtTargetPosition.Name = "txtTargetPosition";
		this.txtTargetPosition.Size = new System.Drawing.Size(140, 22);
		this.txtTargetPosition.TabIndex = 13;
		this.txtTargetPosition.Text = "1";
		this.rbAbsolute.AutoSize = true;
		this.rbAbsolute.Checked = true;
		this.rbAbsolute.Location = new System.Drawing.Point(284, 103);
		this.rbAbsolute.Name = "rbAbsolute";
		this.rbAbsolute.Size = new System.Drawing.Size(90, 20);
		this.rbAbsolute.TabIndex = 14;
		this.rbAbsolute.TabStop = true;
		this.rbAbsolute.Text = "Absolute";
		this.rbAbsolute.UseVisualStyleBackColor = true;
		this.rbRelative.AutoSize = true;
		this.rbRelative.Location = new System.Drawing.Point(380, 103);
		this.rbRelative.Name = "rbRelative";
		this.rbRelative.Size = new System.Drawing.Size(90, 20);
		this.rbRelative.TabIndex = 15;
		this.rbRelative.Text = "Relative";
		this.rbRelative.UseVisualStyleBackColor = true;
		this.btnMove.Location = new System.Drawing.Point(486, 97);
		this.btnMove.Name = "btnMove";
		this.btnMove.Size = new System.Drawing.Size(110, 32);
		this.btnMove.TabIndex = 16;
		this.btnMove.Text = "Move";
		this.btnMove.UseVisualStyleBackColor = true;
		this.btnMove.Click += new System.EventHandler(this.btnMove_Click);
		this.btnStopDec.Location = new System.Drawing.Point(604, 97);
		this.btnStopDec.Name = "btnStopDec";
		this.btnStopDec.Size = new System.Drawing.Size(110, 32);
		this.btnStopDec.TabIndex = 17;
		this.btnStopDec.Text = "Stop (decel)";
		this.btnStopDec.UseVisualStyleBackColor = true;
		this.btnStopDec.Click += new System.EventHandler(this.btnStopDec_Click);
		this.btnStopEmg.Location = new System.Drawing.Point(722, 97);
		this.btnStopEmg.Name = "btnStopEmg";
		this.btnStopEmg.Size = new System.Drawing.Size(110, 32);
		this.btnStopEmg.TabIndex = 18;
		this.btnStopEmg.Text = "Emergency Stop";
		this.btnStopEmg.UseVisualStyleBackColor = true;
		this.btnStopEmg.Click += new System.EventHandler(this.btnStopEmergency_Click);
		this.btnSetZero.Location = new System.Drawing.Point(840, 97);
		this.btnSetZero.Name = "btnSetZero";
		this.btnSetZero.Size = new System.Drawing.Size(120, 32);
		this.btnSetZero.TabIndex = 19;
		this.btnSetZero.Text = "Set Zero";
		this.btnSetZero.UseVisualStyleBackColor = true;
		this.btnSetZero.Click += new System.EventHandler(this.btnSetZero_Click);
		this.lblPtpNote.ForeColor = System.Drawing.SystemColors.GrayText;
		this.lblPtpNote.Location = new System.Drawing.Point(14, 140);
		this.lblPtpNote.Name = "lblPtpNote";
		this.lblPtpNote.Size = new System.Drawing.Size(956, 38);
		this.lblPtpNote.TabIndex = 20;
		this.lblPtpNote.Text = "All values are in user units set by PPU on the \"Axis / Status\" tab. With PPU = 8388608, 1 unit = 1 motor revolution and velocity 1 = 1 rev/s.\r\nServo must be ON before moving.";
		this.grpQuickStatus.Controls.Add(this.lblQuickCmdCap);
		this.grpQuickStatus.Controls.Add(this.lblQuickCmd);
		this.grpQuickStatus.Controls.Add(this.lblQuickActCap);
		this.grpQuickStatus.Controls.Add(this.lblQuickAct);
		this.grpQuickStatus.Controls.Add(this.lblQuickStateCap);
		this.grpQuickStatus.Controls.Add(this.lblQuickState);
		this.grpQuickStatus.Location = new System.Drawing.Point(12, 362);
		this.grpQuickStatus.Name = "grpQuickStatus";
		this.grpQuickStatus.Size = new System.Drawing.Size(986, 66);
		this.grpQuickStatus.TabIndex = 2;
		this.grpQuickStatus.TabStop = false;
		this.grpQuickStatus.Text = "Current status";
		this.lblQuickCmdCap.AutoSize = true;
		this.lblQuickCmdCap.Location = new System.Drawing.Point(14, 30);
		this.lblQuickCmdCap.Name = "lblQuickCmdCap";
		this.lblQuickCmdCap.Size = new System.Drawing.Size(110, 16);
		this.lblQuickCmdCap.TabIndex = 0;
		this.lblQuickCmdCap.Text = "Command pos:";
		this.lblQuickCmd.AutoSize = true;
		this.lblQuickCmd.Location = new System.Drawing.Point(130, 30);
		this.lblQuickCmd.Name = "lblQuickCmd";
		this.lblQuickCmd.Size = new System.Drawing.Size(13, 16);
		this.lblQuickCmd.TabIndex = 1;
		this.lblQuickCmd.Text = "-";
		this.lblQuickActCap.AutoSize = true;
		this.lblQuickActCap.Location = new System.Drawing.Point(300, 30);
		this.lblQuickActCap.Name = "lblQuickActCap";
		this.lblQuickActCap.Size = new System.Drawing.Size(110, 16);
		this.lblQuickActCap.TabIndex = 2;
		this.lblQuickActCap.Text = "Actual pos:";
		this.lblQuickAct.AutoSize = true;
		this.lblQuickAct.Location = new System.Drawing.Point(416, 30);
		this.lblQuickAct.Name = "lblQuickAct";
		this.lblQuickAct.Size = new System.Drawing.Size(13, 16);
		this.lblQuickAct.TabIndex = 3;
		this.lblQuickAct.Text = "-";
		this.lblQuickStateCap.AutoSize = true;
		this.lblQuickStateCap.Location = new System.Drawing.Point(586, 30);
		this.lblQuickStateCap.Name = "lblQuickStateCap";
		this.lblQuickStateCap.Size = new System.Drawing.Size(60, 16);
		this.lblQuickStateCap.TabIndex = 4;
		this.lblQuickStateCap.Text = "State:";
		this.lblQuickState.AutoSize = true;
		this.lblQuickState.Location = new System.Drawing.Point(652, 30);
		this.lblQuickState.Name = "lblQuickState";
		this.lblQuickState.Size = new System.Drawing.Size(13, 16);
		this.lblQuickState.TabIndex = 5;
		this.lblQuickState.Text = "-";
		this.grpCalib.Controls.Add(this.btnCalMark);
		this.grpCalib.Controls.Add(this.lblCalStart);
		this.grpCalib.Controls.Add(this.lblCalMoved);
		this.grpCalib.Controls.Add(this.lblCalMeasuredCap);
		this.grpCalib.Controls.Add(this.txtCalMeasured);
		this.grpCalib.Controls.Add(this.btnCalCalc);
		this.grpCalib.Controls.Add(this.btnCalApply);
		this.grpCalib.Controls.Add(this.lblCalResult);
		this.grpCalib.Location = new System.Drawing.Point(12, 436);
		this.grpCalib.Name = "grpCalib";
		this.grpCalib.Size = new System.Drawing.Size(986, 96);
		this.grpCalib.TabIndex = 3;
		this.grpCalib.TabStop = false;
		this.grpCalib.Text = "Distance calibration — measure real travel, compute mm/rev and PPU";
		this.btnCalMark.Location = new System.Drawing.Point(14, 24);
		this.btnCalMark.Name = "btnCalMark";
		this.btnCalMark.Size = new System.Drawing.Size(130, 28);
		this.btnCalMark.TabIndex = 0;
		this.btnCalMark.Text = "1. Mark start";
		this.btnCalMark.UseVisualStyleBackColor = true;
		this.btnCalMark.Click += new System.EventHandler(this.btnCalMark_Click);
		this.lblCalStart.AutoSize = true;
		this.lblCalStart.Location = new System.Drawing.Point(156, 30);
		this.lblCalStart.Name = "lblCalStart";
		this.lblCalStart.Size = new System.Drawing.Size(60, 16);
		this.lblCalStart.TabIndex = 1;
		this.lblCalStart.Text = "Start: -";
		this.lblCalMoved.AutoSize = true;
		this.lblCalMoved.Location = new System.Drawing.Point(334, 30);
		this.lblCalMoved.Name = "lblCalMoved";
		this.lblCalMoved.Size = new System.Drawing.Size(60, 16);
		this.lblCalMoved.TabIndex = 2;
		this.lblCalMoved.Text = "Moved: -";
		this.lblCalMeasuredCap.AutoSize = true;
		this.lblCalMeasuredCap.Location = new System.Drawing.Point(14, 65);
		this.lblCalMeasuredCap.Name = "lblCalMeasuredCap";
		this.lblCalMeasuredCap.Size = new System.Drawing.Size(180, 16);
		this.lblCalMeasuredCap.TabIndex = 3;
		this.lblCalMeasuredCap.Text = "2. Measured (mm):";
		this.txtCalMeasured.Location = new System.Drawing.Point(156, 62);
		this.txtCalMeasured.Name = "txtCalMeasured";
		this.txtCalMeasured.Size = new System.Drawing.Size(110, 22);
		this.txtCalMeasured.TabIndex = 4;
		this.btnCalCalc.Location = new System.Drawing.Point(276, 59);
		this.btnCalCalc.Name = "btnCalCalc";
		this.btnCalCalc.Size = new System.Drawing.Size(110, 28);
		this.btnCalCalc.TabIndex = 5;
		this.btnCalCalc.Text = "3. Calculate";
		this.btnCalCalc.UseVisualStyleBackColor = true;
		this.btnCalCalc.Click += new System.EventHandler(this.btnCalCalc_Click);
		this.btnCalApply.Enabled = false;
		this.btnCalApply.Location = new System.Drawing.Point(394, 59);
		this.btnCalApply.Name = "btnCalApply";
		this.btnCalApply.Size = new System.Drawing.Size(120, 28);
		this.btnCalApply.TabIndex = 6;
		this.btnCalApply.Text = "4. Apply PPU";
		this.btnCalApply.UseVisualStyleBackColor = true;
		this.btnCalApply.Click += new System.EventHandler(this.btnCalApply_Click);
		this.lblCalResult.ForeColor = System.Drawing.SystemColors.GrayText;
		this.lblCalResult.Location = new System.Drawing.Point(530, 20);
		this.lblCalResult.Name = "lblCalResult";
		this.lblCalResult.Size = new System.Drawing.Size(446, 70);
		this.lblCalResult.TabIndex = 7;
		this.lblCalResult.Text = "Mark start → move with Step/PTP in ONE direction (the longer the better) → measure the real travel with a dial gauge / ruler → type it in mm → Calculate.";
		this.tabHoming.Controls.Add(this.grpHomingParams);
		this.tabHoming.Controls.Add(this.grpHomingRun);
		this.tabHoming.Controls.Add(this.grpOrigin);
		this.tabHoming.Location = new System.Drawing.Point(4, 25);
		this.tabHoming.Name = "tabHoming";
		this.tabHoming.Size = new System.Drawing.Size(1016, 537);
		this.tabHoming.TabIndex = 3;
		this.tabHoming.Text = "4. Homing";
		this.tabHoming.UseVisualStyleBackColor = true;
		this.grpHomingParams.Controls.Add(this.lblHomeMethodCap);
		this.grpHomingParams.Controls.Add(this.cmbHomeMethod);
		this.grpHomingParams.Controls.Add(this.lblHomeDirCap);
		this.grpHomingParams.Controls.Add(this.cmbHomeDir);
		this.grpHomingParams.Controls.Add(this.lblHomeVelHighCap);
		this.grpHomingParams.Controls.Add(this.txtHomeVelHigh);
		this.grpHomingParams.Controls.Add(this.lblHomeVelLowCap);
		this.grpHomingParams.Controls.Add(this.txtHomeVelLow);
		this.grpHomingParams.Controls.Add(this.lblHomeAccCap);
		this.grpHomingParams.Controls.Add(this.txtHomeAcc);
		this.grpHomingParams.Controls.Add(this.lblHomeOffsetCap);
		this.grpHomingParams.Controls.Add(this.txtHomeOffset);
		this.grpHomingParams.Controls.Add(this.btnApplyHoming);
		this.grpHomingParams.Controls.Add(this.btnReadHomingSdo);
		this.grpHomingParams.Controls.Add(this.lblHomingNote);
		this.grpHomingParams.Location = new System.Drawing.Point(12, 10);
		this.grpHomingParams.Name = "grpHomingParams";
		this.grpHomingParams.Size = new System.Drawing.Size(986, 200);
		this.grpHomingParams.TabIndex = 0;
		this.grpHomingParams.TabStop = false;
		this.grpHomingParams.Text = "Homing parameters (CiA402)";
		this.lblHomeMethodCap.AutoSize = true;
		this.lblHomeMethodCap.Location = new System.Drawing.Point(14, 29);
		this.lblHomeMethodCap.Name = "lblHomeMethodCap";
		this.lblHomeMethodCap.Size = new System.Drawing.Size(130, 16);
		this.lblHomeMethodCap.TabIndex = 0;
		this.lblHomeMethodCap.Text = "Homing method:";
		this.cmbHomeMethod.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
		this.cmbHomeMethod.Location = new System.Drawing.Point(150, 26);
		this.cmbHomeMethod.Name = "cmbHomeMethod";
		this.cmbHomeMethod.Size = new System.Drawing.Size(430, 24);
		this.cmbHomeMethod.TabIndex = 1;
		this.lblHomeDirCap.AutoSize = true;
		this.lblHomeDirCap.Location = new System.Drawing.Point(600, 29);
		this.lblHomeDirCap.Name = "lblHomeDirCap";
		this.lblHomeDirCap.Size = new System.Drawing.Size(40, 16);
		this.lblHomeDirCap.TabIndex = 2;
		this.lblHomeDirCap.Text = "Dir:";
		this.cmbHomeDir.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
		this.cmbHomeDir.Location = new System.Drawing.Point(646, 26);
		this.cmbHomeDir.Name = "cmbHomeDir";
		this.cmbHomeDir.Size = new System.Drawing.Size(170, 24);
		this.cmbHomeDir.TabIndex = 3;
		this.lblHomeVelHighCap.AutoSize = true;
		this.lblHomeVelHighCap.Location = new System.Drawing.Point(14, 63);
		this.lblHomeVelHighCap.Name = "lblHomeVelHighCap";
		this.lblHomeVelHighCap.Size = new System.Drawing.Size(130, 16);
		this.lblHomeVelHighCap.TabIndex = 4;
		this.lblHomeVelHighCap.Text = "Switch search vel:";
		this.txtHomeVelHigh.Location = new System.Drawing.Point(150, 60);
		this.txtHomeVelHigh.Name = "txtHomeVelHigh";
		this.txtHomeVelHigh.Size = new System.Drawing.Size(130, 22);
		this.txtHomeVelHigh.TabIndex = 5;
		this.txtHomeVelHigh.Text = "1";
		this.lblHomeVelLowCap.AutoSize = true;
		this.lblHomeVelLowCap.Location = new System.Drawing.Point(300, 63);
		this.lblHomeVelLowCap.Name = "lblHomeVelLowCap";
		this.lblHomeVelLowCap.Size = new System.Drawing.Size(130, 16);
		this.lblHomeVelLowCap.TabIndex = 6;
		this.lblHomeVelLowCap.Text = "Zero search vel:";
		this.txtHomeVelLow.Location = new System.Drawing.Point(436, 60);
		this.txtHomeVelLow.Name = "txtHomeVelLow";
		this.txtHomeVelLow.Size = new System.Drawing.Size(130, 22);
		this.txtHomeVelLow.TabIndex = 7;
		this.txtHomeVelLow.Text = "0.2";
		this.lblHomeAccCap.AutoSize = true;
		this.lblHomeAccCap.Location = new System.Drawing.Point(600, 63);
		this.lblHomeAccCap.Name = "lblHomeAccCap";
		this.lblHomeAccCap.Size = new System.Drawing.Size(40, 16);
		this.lblHomeAccCap.TabIndex = 8;
		this.lblHomeAccCap.Text = "Acc:";
		this.txtHomeAcc.Location = new System.Drawing.Point(646, 60);
		this.txtHomeAcc.Name = "txtHomeAcc";
		this.txtHomeAcc.Size = new System.Drawing.Size(130, 22);
		this.txtHomeAcc.TabIndex = 9;
		this.txtHomeAcc.Text = "20";
		this.lblHomeOffsetCap.AutoSize = true;
		this.lblHomeOffsetCap.Location = new System.Drawing.Point(14, 97);
		this.lblHomeOffsetCap.Name = "lblHomeOffsetCap";
		this.lblHomeOffsetCap.Size = new System.Drawing.Size(130, 16);
		this.lblHomeOffsetCap.TabIndex = 10;
		this.lblHomeOffsetCap.Text = "Home offset (pulse):";
		this.txtHomeOffset.Location = new System.Drawing.Point(150, 94);
		this.txtHomeOffset.Name = "txtHomeOffset";
		this.txtHomeOffset.Size = new System.Drawing.Size(130, 22);
		this.txtHomeOffset.TabIndex = 11;
		this.txtHomeOffset.Text = "0";
		this.btnApplyHoming.Location = new System.Drawing.Point(300, 93);
		this.btnApplyHoming.Name = "btnApplyHoming";
		this.btnApplyHoming.Size = new System.Drawing.Size(150, 26);
		this.btnApplyHoming.TabIndex = 12;
		this.btnApplyHoming.Text = "Write to Drive";
		this.btnApplyHoming.UseVisualStyleBackColor = true;
		this.btnApplyHoming.Click += new System.EventHandler(this.btnApplyHoming_Click);
		this.btnReadHomingSdo.Location = new System.Drawing.Point(460, 93);
		this.btnReadHomingSdo.Name = "btnReadHomingSdo";
		this.btnReadHomingSdo.Size = new System.Drawing.Size(180, 26);
		this.btnReadHomingSdo.TabIndex = 13;
		this.btnReadHomingSdo.Text = "Read from Drive (SDO)";
		this.btnReadHomingSdo.UseVisualStyleBackColor = true;
		this.btnReadHomingSdo.Click += new System.EventHandler(this.btnReadHomingSdo_Click);
		this.lblHomingNote.ForeColor = System.Drawing.SystemColors.GrayText;
		this.lblHomingNote.Location = new System.Drawing.Point(14, 130);
		this.lblHomingNote.Name = "lblHomingNote";
		this.lblHomingNote.Size = new System.Drawing.Size(956, 62);
		this.lblHomingNote.TabIndex = 14;
		this.lblHomingNote.Text = "These values are written to the drive as 0x6098 (method), 0x6099:01/:02 (speeds), 0x609A (acc) and 0x607C (offset).\r\nSpeeds and acc are in user units (PPU); home offset is in raw pulses, as defined by CiA402.\r\nMethods 35 and 37 set the current position as home — no limit switch or home switch needed.";
		this.grpHomingRun.Controls.Add(this.btnStartHoming);
		this.grpHomingRun.Controls.Add(this.btnStopHoming);
		this.grpHomingRun.Controls.Add(this.btnSetCurrentAsZero);
		this.grpHomingRun.Controls.Add(this.lblHomingState);
		this.grpHomingRun.Location = new System.Drawing.Point(12, 218);
		this.grpHomingRun.Name = "grpHomingRun";
		this.grpHomingRun.Size = new System.Drawing.Size(986, 96);
		this.grpHomingRun.TabIndex = 1;
		this.grpHomingRun.TabStop = false;
		this.grpHomingRun.Text = "Start Homing";
		this.btnStartHoming.Location = new System.Drawing.Point(14, 28);
		this.btnStartHoming.Name = "btnStartHoming";
		this.btnStartHoming.Size = new System.Drawing.Size(150, 40);
		this.btnStartHoming.TabIndex = 0;
		this.btnStartHoming.Text = "Start Homing";
		this.btnStartHoming.UseVisualStyleBackColor = true;
		this.btnStartHoming.Click += new System.EventHandler(this.btnStartHoming_Click);
		this.btnStopHoming.Location = new System.Drawing.Point(172, 28);
		this.btnStopHoming.Name = "btnStopHoming";
		this.btnStopHoming.Size = new System.Drawing.Size(150, 40);
		this.btnStopHoming.TabIndex = 1;
		this.btnStopHoming.Text = "Stop";
		this.btnStopHoming.UseVisualStyleBackColor = true;
		this.btnStopHoming.Click += new System.EventHandler(this.btnStopDec_Click);
		this.btnSetCurrentAsZero.Location = new System.Drawing.Point(330, 28);
		this.btnSetCurrentAsZero.Name = "btnSetCurrentAsZero";
		this.btnSetCurrentAsZero.Size = new System.Drawing.Size(290, 40);
		this.btnSetCurrentAsZero.TabIndex = 2;
		this.btnSetCurrentAsZero.Text = "Set current position = 0 (software)";
		this.btnSetCurrentAsZero.UseVisualStyleBackColor = true;
		this.btnSetCurrentAsZero.Click += new System.EventHandler(this.btnSetZero_Click);
		this.lblHomingState.AutoSize = true;
		this.lblHomingState.Location = new System.Drawing.Point(636, 40);
		this.lblHomingState.Name = "lblHomingState";
		this.lblHomingState.Size = new System.Drawing.Size(13, 16);
		this.lblHomingState.TabIndex = 3;
		this.lblHomingState.Text = "-";
		this.grpOrigin.Controls.Add(this.lblOrgLmtN);
		this.grpOrigin.Controls.Add(this.lblOrgHome);
		this.grpOrigin.Controls.Add(this.lblOrgLmtP);
		this.grpOrigin.Controls.Add(this.cmbOrgDiLmtN);
		this.grpOrigin.Controls.Add(this.cmbOrgLogLmtN);
		this.grpOrigin.Controls.Add(this.cmbOrgDiHome);
		this.grpOrigin.Controls.Add(this.cmbOrgLogHome);
		this.grpOrigin.Controls.Add(this.cmbOrgDiLmtP);
		this.grpOrigin.Controls.Add(this.cmbOrgLogLmtP);
		this.grpOrigin.Controls.Add(this.btnOrgReadDi);
		this.grpOrigin.Controls.Add(this.btnOrgWriteDi);
		this.grpOrigin.Controls.Add(this.btnOrgRead60FD);
		this.grpOrigin.Controls.Add(this.lblOrgNote);
		this.grpOrigin.Controls.Add(this.lblOrgSearchCap);
		this.grpOrigin.Controls.Add(this.cmbOrgSearch);
		this.grpOrigin.Controls.Add(this.btnOrgHome);
		this.grpOrigin.Controls.Add(this.btnOrgGoZero);
		this.grpOrigin.Controls.Add(this.lblOrgStatus);
		this.grpOrigin.Location = new System.Drawing.Point(12, 322);
		this.grpOrigin.Name = "grpOrigin";
		this.grpOrigin.Size = new System.Drawing.Size(986, 208);
		this.grpOrigin.TabIndex = 2;
		this.grpOrigin.TabStop = false;
		this.grpOrigin.Text = "Origin — Limit− / Home sensor / Limit+ (sensors wired to drive DI)";
		this.lblOrgLmtN.BorderStyle = System.Windows.Forms.BorderStyle.Fixed3D;
		this.lblOrgLmtN.Location = new System.Drawing.Point(14, 24);
		this.lblOrgLmtN.Name = "lblOrgLmtN";
		this.lblOrgLmtN.Size = new System.Drawing.Size(300, 26);
		this.lblOrgLmtN.TabIndex = 0;
		this.lblOrgLmtN.Text = "◀ Limit −  (N-OT)";
		this.lblOrgLmtN.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
		this.lblOrgHome.BorderStyle = System.Windows.Forms.BorderStyle.Fixed3D;
		this.lblOrgHome.Location = new System.Drawing.Point(340, 24);
		this.lblOrgHome.Name = "lblOrgHome";
		this.lblOrgHome.Size = new System.Drawing.Size(300, 26);
		this.lblOrgHome.TabIndex = 1;
		this.lblOrgHome.Text = "Home sensor  (ORG)";
		this.lblOrgHome.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
		this.lblOrgLmtP.BorderStyle = System.Windows.Forms.BorderStyle.Fixed3D;
		this.lblOrgLmtP.Location = new System.Drawing.Point(666, 24);
		this.lblOrgLmtP.Name = "lblOrgLmtP";
		this.lblOrgLmtP.Size = new System.Drawing.Size(300, 26);
		this.lblOrgLmtP.TabIndex = 2;
		this.lblOrgLmtP.Text = "Limit +  (P-OT) ▶";
		this.lblOrgLmtP.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
		this.cmbOrgDiLmtN.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
		this.cmbOrgDiLmtN.Location = new System.Drawing.Point(14, 58);
		this.cmbOrgDiLmtN.Name = "cmbOrgDiLmtN";
		this.cmbOrgDiLmtN.Size = new System.Drawing.Size(90, 24);
		this.cmbOrgDiLmtN.TabIndex = 3;
		this.cmbOrgLogLmtN.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
		this.cmbOrgLogLmtN.Location = new System.Drawing.Point(112, 58);
		this.cmbOrgLogLmtN.Name = "cmbOrgLogLmtN";
		this.cmbOrgLogLmtN.Size = new System.Drawing.Size(202, 24);
		this.cmbOrgLogLmtN.TabIndex = 4;
		this.cmbOrgDiHome.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
		this.cmbOrgDiHome.Location = new System.Drawing.Point(340, 58);
		this.cmbOrgDiHome.Name = "cmbOrgDiHome";
		this.cmbOrgDiHome.Size = new System.Drawing.Size(90, 24);
		this.cmbOrgDiHome.TabIndex = 5;
		this.cmbOrgLogHome.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
		this.cmbOrgLogHome.Location = new System.Drawing.Point(438, 58);
		this.cmbOrgLogHome.Name = "cmbOrgLogHome";
		this.cmbOrgLogHome.Size = new System.Drawing.Size(202, 24);
		this.cmbOrgLogHome.TabIndex = 6;
		this.cmbOrgDiLmtP.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
		this.cmbOrgDiLmtP.Location = new System.Drawing.Point(666, 58);
		this.cmbOrgDiLmtP.Name = "cmbOrgDiLmtP";
		this.cmbOrgDiLmtP.Size = new System.Drawing.Size(90, 24);
		this.cmbOrgDiLmtP.TabIndex = 7;
		this.cmbOrgLogLmtP.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
		this.cmbOrgLogLmtP.Location = new System.Drawing.Point(764, 58);
		this.cmbOrgLogLmtP.Name = "cmbOrgLogLmtP";
		this.cmbOrgLogLmtP.Size = new System.Drawing.Size(202, 24);
		this.cmbOrgLogLmtP.TabIndex = 8;
		this.btnOrgReadDi.Location = new System.Drawing.Point(14, 92);
		this.btnOrgReadDi.Name = "btnOrgReadDi";
		this.btnOrgReadDi.Size = new System.Drawing.Size(170, 28);
		this.btnOrgReadDi.TabIndex = 9;
		this.btnOrgReadDi.Text = "Read DI setup";
		this.btnOrgReadDi.UseVisualStyleBackColor = true;
		this.btnOrgReadDi.Click += new System.EventHandler(this.btnOrgReadDi_Click);
		this.btnOrgWriteDi.Location = new System.Drawing.Point(192, 92);
		this.btnOrgWriteDi.Name = "btnOrgWriteDi";
		this.btnOrgWriteDi.Size = new System.Drawing.Size(170, 28);
		this.btnOrgWriteDi.TabIndex = 10;
		this.btnOrgWriteDi.Text = "Write DI setup";
		this.btnOrgWriteDi.UseVisualStyleBackColor = true;
		this.btnOrgWriteDi.Click += new System.EventHandler(this.btnOrgWriteDi_Click);
		this.btnOrgRead60FD.Location = new System.Drawing.Point(370, 92);
		this.btnOrgRead60FD.Name = "btnOrgRead60FD";
		this.btnOrgRead60FD.Size = new System.Drawing.Size(170, 28);
		this.btnOrgRead60FD.TabIndex = 11;
		this.btnOrgRead60FD.Text = "Read 0x60FD";
		this.btnOrgRead60FD.UseVisualStyleBackColor = true;
		this.btnOrgRead60FD.Click += new System.EventHandler(this.btnOrgRead60FD_Click);
		this.lblOrgNote.ForeColor = System.Drawing.SystemColors.GrayText;
		this.lblOrgNote.Location = new System.Drawing.Point(550, 88);
		this.lblOrgNote.Name = "lblOrgNote";
		this.lblOrgNote.Size = new System.Drawing.Size(426, 40);
		this.lblOrgNote.TabIndex = 12;
		this.lblOrgNote.Text = "Block each sensor by hand: only its lamp should light. If it is lit when free,\r\nflip its logic and Write DI setup again.";
		this.lblOrgSearchCap.AutoSize = true;
		this.lblOrgSearchCap.Location = new System.Drawing.Point(14, 139);
		this.lblOrgSearchCap.Name = "lblOrgSearchCap";
		this.lblOrgSearchCap.Size = new System.Drawing.Size(60, 16);
		this.lblOrgSearchCap.TabIndex = 13;
		this.lblOrgSearchCap.Text = "Search:";
		this.cmbOrgSearch.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
		this.cmbOrgSearch.Location = new System.Drawing.Point(80, 136);
		this.cmbOrgSearch.Name = "cmbOrgSearch";
		this.cmbOrgSearch.Size = new System.Drawing.Size(460, 24);
		this.cmbOrgSearch.TabIndex = 14;
		this.btnOrgHome.Location = new System.Drawing.Point(14, 166);
		this.btnOrgHome.Name = "btnOrgHome";
		this.btnOrgHome.Size = new System.Drawing.Size(200, 34);
		this.btnOrgHome.TabIndex = 15;
		this.btnOrgHome.Text = "⌂  Go Origin";
		this.btnOrgHome.UseVisualStyleBackColor = true;
		this.btnOrgHome.Click += new System.EventHandler(this.btnOrgHome_Click);
		this.btnOrgGoZero.Location = new System.Drawing.Point(222, 166);
		this.btnOrgGoZero.Name = "btnOrgGoZero";
		this.btnOrgGoZero.Size = new System.Drawing.Size(160, 34);
		this.btnOrgGoZero.TabIndex = 16;
		this.btnOrgGoZero.Text = "Move to 0";
		this.btnOrgGoZero.UseVisualStyleBackColor = true;
		this.btnOrgGoZero.Click += new System.EventHandler(this.btnOrgGoZero_Click);
		this.lblOrgStatus.AutoSize = true;
		this.lblOrgStatus.Location = new System.Drawing.Point(394, 175);
		this.lblOrgStatus.Name = "lblOrgStatus";
		this.lblOrgStatus.Size = new System.Drawing.Size(13, 16);
		this.lblOrgStatus.TabIndex = 17;
		this.lblOrgStatus.Text = "Origin not found yet";
		this.tabSdo.Controls.Add(this.grpSdoTarget);
		this.tabSdo.Controls.Add(this.grpSdoObject);
		this.tabSdo.Controls.Add(this.grpSdoActions);
		this.tabSdo.Controls.Add(this.lvSdoHistory);
		this.tabSdo.Location = new System.Drawing.Point(4, 25);
		this.tabSdo.Name = "tabSdo";
		this.tabSdo.Size = new System.Drawing.Size(1016, 537);
		this.tabSdo.TabIndex = 4;
		this.tabSdo.Text = "5. SDO / PDO";
		this.tabSdo.UseVisualStyleBackColor = true;
		this.grpSdoTarget.Controls.Add(this.lblSdoRingCap);
		this.grpSdoTarget.Controls.Add(this.numSdoRing);
		this.grpSdoTarget.Controls.Add(this.lblSdoSlaveCap);
		this.grpSdoTarget.Controls.Add(this.numSdoSlaveId);
		this.grpSdoTarget.Controls.Add(this.lblSdoHint);
		this.grpSdoTarget.Location = new System.Drawing.Point(12, 10);
		this.grpSdoTarget.Name = "grpSdoTarget";
		this.grpSdoTarget.Size = new System.Drawing.Size(986, 62);
		this.grpSdoTarget.TabIndex = 0;
		this.grpSdoTarget.TabStop = false;
		this.grpSdoTarget.Text = "Target";
		this.lblSdoRingCap.AutoSize = true;
		this.lblSdoRingCap.Location = new System.Drawing.Point(14, 27);
		this.lblSdoRingCap.Name = "lblSdoRingCap";
		this.lblSdoRingCap.Size = new System.Drawing.Size(36, 16);
		this.lblSdoRingCap.TabIndex = 0;
		this.lblSdoRingCap.Text = "Ring:";
		this.numSdoRing.Location = new System.Drawing.Point(56, 24);
		this.numSdoRing.Maximum = new decimal(new int[4] { 1, 0, 0, 0 });
		this.numSdoRing.Name = "numSdoRing";
		this.numSdoRing.Size = new System.Drawing.Size(45, 22);
		this.numSdoRing.TabIndex = 1;
		this.lblSdoSlaveCap.AutoSize = true;
		this.lblSdoSlaveCap.Location = new System.Drawing.Point(120, 27);
		this.lblSdoSlaveCap.Name = "lblSdoSlaveCap";
		this.lblSdoSlaveCap.Size = new System.Drawing.Size(60, 16);
		this.lblSdoSlaveCap.TabIndex = 2;
		this.lblSdoSlaveCap.Text = "Slave ID:";
		this.numSdoSlaveId.Location = new System.Drawing.Point(186, 24);
		this.numSdoSlaveId.Maximum = new decimal(new int[4] { 65535, 0, 0, 0 });
		this.numSdoSlaveId.Name = "numSdoSlaveId";
		this.numSdoSlaveId.Size = new System.Drawing.Size(60, 22);
		this.numSdoSlaveId.TabIndex = 3;
		this.lblSdoHint.ForeColor = System.Drawing.SystemColors.GrayText;
		this.lblSdoHint.Location = new System.Drawing.Point(266, 27);
		this.lblSdoHint.Name = "lblSdoHint";
		this.lblSdoHint.Size = new System.Drawing.Size(700, 20);
		this.lblSdoHint.TabIndex = 4;
		this.lblSdoHint.Text = "SDO works from PREOP upward — PDO requires OP and the object must be mapped in process data";
		this.grpSdoObject.Controls.Add(this.lblQuickObjectCap);
		this.grpSdoObject.Controls.Add(this.cmbQuickObject);
		this.grpSdoObject.Controls.Add(this.lblHGroupCap);
		this.grpSdoObject.Controls.Add(this.numHGroup);
		this.grpSdoObject.Controls.Add(this.lblHDash);
		this.grpSdoObject.Controls.Add(this.numHOffset);
		this.grpSdoObject.Controls.Add(this.btnFillFromHParam);
		this.grpSdoObject.Controls.Add(this.lblHNote);
		this.grpSdoObject.Controls.Add(this.lblIndexCap);
		this.grpSdoObject.Controls.Add(this.txtIndex);
		this.grpSdoObject.Controls.Add(this.lblSubIndexCap);
		this.grpSdoObject.Controls.Add(this.txtSubIndex);
		this.grpSdoObject.Controls.Add(this.lblTypeCap);
		this.grpSdoObject.Controls.Add(this.cmbCoeType);
		this.grpSdoObject.Controls.Add(this.lblValueCap);
		this.grpSdoObject.Controls.Add(this.txtValue);
		this.grpSdoObject.Controls.Add(this.lblValueHint);
		this.grpSdoObject.Location = new System.Drawing.Point(12, 80);
		this.grpSdoObject.Name = "grpSdoObject";
		this.grpSdoObject.Size = new System.Drawing.Size(986, 140);
		this.grpSdoObject.TabIndex = 1;
		this.grpSdoObject.TabStop = false;
		this.grpSdoObject.Text = "Object";
		this.lblQuickObjectCap.AutoSize = true;
		this.lblQuickObjectCap.Location = new System.Drawing.Point(14, 29);
		this.lblQuickObjectCap.Name = "lblQuickObjectCap";
		this.lblQuickObjectCap.Size = new System.Drawing.Size(60, 16);
		this.lblQuickObjectCap.TabIndex = 0;
		this.lblQuickObjectCap.Text = "Preset:";
		this.cmbQuickObject.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
		this.cmbQuickObject.Location = new System.Drawing.Point(98, 26);
		this.cmbQuickObject.Name = "cmbQuickObject";
		this.cmbQuickObject.Size = new System.Drawing.Size(600, 24);
		this.cmbQuickObject.TabIndex = 1;
		this.cmbQuickObject.SelectedIndexChanged += new System.EventHandler(this.cmbQuickObject_SelectedIndexChanged);
		this.lblHGroupCap.AutoSize = true;
		this.lblHGroupCap.Location = new System.Drawing.Point(14, 63);
		this.lblHGroupCap.Name = "lblHGroupCap";
		this.lblHGroupCap.Size = new System.Drawing.Size(80, 16);
		this.lblHGroupCap.TabIndex = 2;
		this.lblHGroupCap.Text = "H parameter";
		this.numHGroup.Location = new System.Drawing.Point(98, 60);
		this.numHGroup.Maximum = new decimal(new int[4] { 255, 0, 0, 0 });
		this.numHGroup.Name = "numHGroup";
		this.numHGroup.Size = new System.Drawing.Size(55, 22);
		this.numHGroup.TabIndex = 3;
		this.numHGroup.Value = new decimal(new int[4] { 2, 0, 0, 0 });
		this.lblHDash.AutoSize = true;
		this.lblHDash.Location = new System.Drawing.Point(159, 63);
		this.lblHDash.Name = "lblHDash";
		this.lblHDash.Size = new System.Drawing.Size(13, 16);
		this.lblHDash.TabIndex = 4;
		this.lblHDash.Text = "-";
		this.numHOffset.Location = new System.Drawing.Point(178, 60);
		this.numHOffset.Maximum = new decimal(new int[4] { 254, 0, 0, 0 });
		this.numHOffset.Name = "numHOffset";
		this.numHOffset.Size = new System.Drawing.Size(55, 22);
		this.numHOffset.TabIndex = 5;
		this.btnFillFromHParam.Location = new System.Drawing.Point(242, 59);
		this.btnFillFromHParam.Name = "btnFillFromHParam";
		this.btnFillFromHParam.Size = new System.Drawing.Size(120, 26);
		this.btnFillFromHParam.TabIndex = 6;
		this.btnFillFromHParam.Text = "Fill Index";
		this.btnFillFromHParam.UseVisualStyleBackColor = true;
		this.btnFillFromHParam.Click += new System.EventHandler(this.btnFillFromHParam_Click);
		this.lblHNote.ForeColor = System.Drawing.SystemColors.GrayText;
		this.lblHNote.Location = new System.Drawing.Point(372, 63);
		this.lblHNote.Name = "lblHNote";
		this.lblHNote.Size = new System.Drawing.Size(594, 20);
		this.lblHNote.TabIndex = 7;
		this.lblHNote.Text = "Inovance maps Hnn-mm to index 0x2000+nn, subindex mm+1  (e.g. H02-00 → 0x2002:01)";
		this.lblIndexCap.AutoSize = true;
		this.lblIndexCap.Location = new System.Drawing.Point(14, 101);
		this.lblIndexCap.Name = "lblIndexCap";
		this.lblIndexCap.Size = new System.Drawing.Size(50, 16);
		this.lblIndexCap.TabIndex = 8;
		this.lblIndexCap.Text = "Index:";
		this.txtIndex.Location = new System.Drawing.Point(98, 98);
		this.txtIndex.Name = "txtIndex";
		this.txtIndex.Size = new System.Drawing.Size(90, 22);
		this.txtIndex.TabIndex = 9;
		this.txtIndex.Text = "0x6041";
		this.lblSubIndexCap.AutoSize = true;
		this.lblSubIndexCap.Location = new System.Drawing.Point(200, 101);
		this.lblSubIndexCap.Name = "lblSubIndexCap";
		this.lblSubIndexCap.Size = new System.Drawing.Size(60, 16);
		this.lblSubIndexCap.TabIndex = 10;
		this.lblSubIndexCap.Text = "SubIdx:";
		this.txtSubIndex.Location = new System.Drawing.Point(266, 98);
		this.txtSubIndex.Name = "txtSubIndex";
		this.txtSubIndex.Size = new System.Drawing.Size(70, 22);
		this.txtSubIndex.TabIndex = 11;
		this.txtSubIndex.Text = "0";
		this.lblTypeCap.AutoSize = true;
		this.lblTypeCap.Location = new System.Drawing.Point(350, 101);
		this.lblTypeCap.Name = "lblTypeCap";
		this.lblTypeCap.Size = new System.Drawing.Size(40, 16);
		this.lblTypeCap.TabIndex = 12;
		this.lblTypeCap.Text = "Type:";
		this.cmbCoeType.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
		this.cmbCoeType.Location = new System.Drawing.Point(396, 98);
		this.cmbCoeType.Name = "cmbCoeType";
		this.cmbCoeType.Size = new System.Drawing.Size(90, 24);
		this.cmbCoeType.TabIndex = 13;
		this.lblValueCap.AutoSize = true;
		this.lblValueCap.Location = new System.Drawing.Point(500, 101);
		this.lblValueCap.Name = "lblValueCap";
		this.lblValueCap.Size = new System.Drawing.Size(34, 16);
		this.lblValueCap.TabIndex = 14;
		this.lblValueCap.Text = "Value:";
		this.txtValue.Location = new System.Drawing.Point(550, 98);
		this.txtValue.Name = "txtValue";
		this.txtValue.Size = new System.Drawing.Size(180, 22);
		this.txtValue.TabIndex = 15;
		this.lblValueHint.ForeColor = System.Drawing.SystemColors.GrayText;
		this.lblValueHint.Location = new System.Drawing.Point(740, 101);
		this.lblValueHint.Name = "lblValueHint";
		this.lblValueHint.Size = new System.Drawing.Size(230, 20);
		this.lblValueHint.TabIndex = 16;
		this.lblValueHint.Text = "Prefix with 0x for hex";
		this.grpSdoActions.Controls.Add(this.btnSdoRead);
		this.grpSdoActions.Controls.Add(this.btnSdoWrite);
		this.grpSdoActions.Controls.Add(this.btnPdoRead);
		this.grpSdoActions.Controls.Add(this.btnPdoWrite);
		this.grpSdoActions.Controls.Add(this.lblSdoResultCap);
		this.grpSdoActions.Controls.Add(this.lblSdoResult);
		this.grpSdoActions.Location = new System.Drawing.Point(12, 228);
		this.grpSdoActions.Name = "grpSdoActions";
		this.grpSdoActions.Size = new System.Drawing.Size(986, 66);
		this.grpSdoActions.TabIndex = 2;
		this.grpSdoActions.TabStop = false;
		this.grpSdoActions.Text = "Command";
		this.btnSdoRead.Location = new System.Drawing.Point(14, 24);
		this.btnSdoRead.Name = "btnSdoRead";
		this.btnSdoRead.Size = new System.Drawing.Size(130, 30);
		this.btnSdoRead.TabIndex = 0;
		this.btnSdoRead.Text = "Read SDO";
		this.btnSdoRead.UseVisualStyleBackColor = true;
		this.btnSdoRead.Click += new System.EventHandler(this.btnSdoRead_Click);
		this.btnSdoWrite.Location = new System.Drawing.Point(152, 24);
		this.btnSdoWrite.Name = "btnSdoWrite";
		this.btnSdoWrite.Size = new System.Drawing.Size(130, 30);
		this.btnSdoWrite.TabIndex = 1;
		this.btnSdoWrite.Text = "Write SDO";
		this.btnSdoWrite.UseVisualStyleBackColor = true;
		this.btnSdoWrite.Click += new System.EventHandler(this.btnSdoWrite_Click);
		this.btnPdoRead.Location = new System.Drawing.Point(302, 24);
		this.btnPdoRead.Name = "btnPdoRead";
		this.btnPdoRead.Size = new System.Drawing.Size(130, 30);
		this.btnPdoRead.TabIndex = 2;
		this.btnPdoRead.Text = "Read PDO";
		this.btnPdoRead.UseVisualStyleBackColor = true;
		this.btnPdoRead.Click += new System.EventHandler(this.btnPdoRead_Click);
		this.btnPdoWrite.Location = new System.Drawing.Point(440, 24);
		this.btnPdoWrite.Name = "btnPdoWrite";
		this.btnPdoWrite.Size = new System.Drawing.Size(130, 30);
		this.btnPdoWrite.TabIndex = 3;
		this.btnPdoWrite.Text = "Write PDO";
		this.btnPdoWrite.UseVisualStyleBackColor = true;
		this.btnPdoWrite.Click += new System.EventHandler(this.btnPdoWrite_Click);
		this.lblSdoResultCap.AutoSize = true;
		this.lblSdoResultCap.Location = new System.Drawing.Point(590, 31);
		this.lblSdoResultCap.Name = "lblSdoResultCap";
		this.lblSdoResultCap.Size = new System.Drawing.Size(34, 16);
		this.lblSdoResultCap.TabIndex = 4;
		this.lblSdoResultCap.Text = "Result:";
		this.lblSdoResult.AutoSize = true;
		this.lblSdoResult.Location = new System.Drawing.Point(645, 31);
		this.lblSdoResult.Name = "lblSdoResult";
		this.lblSdoResult.Size = new System.Drawing.Size(13, 16);
		this.lblSdoResult.TabIndex = 5;
		this.lblSdoResult.Text = "-";
		this.lvSdoHistory.Columns.AddRange(new System.Windows.Forms.ColumnHeader[7] { this.colHistTime, this.colHistOp, this.colHistIndex, this.colHistSub, this.colHistType, this.colHistValue, this.colHistResult });
		this.lvSdoHistory.FullRowSelect = true;
		this.lvSdoHistory.GridLines = true;
		this.lvSdoHistory.Location = new System.Drawing.Point(12, 302);
		this.lvSdoHistory.Name = "lvSdoHistory";
		this.lvSdoHistory.Size = new System.Drawing.Size(986, 222);
		this.lvSdoHistory.TabIndex = 3;
		this.lvSdoHistory.UseCompatibleStateImageBehavior = false;
		this.lvSdoHistory.View = System.Windows.Forms.View.Details;
		this.colHistTime.Text = "Time";
		this.colHistTime.Width = 90;
		this.colHistOp.Text = "Command";
		this.colHistOp.Width = 90;
		this.colHistIndex.Text = "Index";
		this.colHistIndex.Width = 70;
		this.colHistSub.Text = "Sub";
		this.colHistSub.Width = 50;
		this.colHistType.Text = "Type";
		this.colHistType.Width = 55;
		this.colHistValue.Text = "Value";
		this.colHistValue.Width = 220;
		this.colHistResult.Text = "Result";
		this.colHistResult.Width = 380;
		this.tmrStatus.Interval = 100;
		this.tmrStatus.Tick += new System.EventHandler(this.tmrStatus_Tick);
		this.dlgOpenConfig.Filter = "Card config files (*.ini;*.xml;*.cfg)|*.ini;*.xml;*.cfg|All files (*.*)|*.*";
		this.dlgOpenConfig.Title = "Select a config file exported from Common Motion Utility";
		base.AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;
		this.Font = new System.Drawing.Font("Segoe UI", 9.75f);
		base.ClientSize = new System.Drawing.Size(1024, 780);
		base.Controls.Add(this.tabShell);
		base.Controls.Add(this.grpLog);
		base.Controls.Add(this.panelTop);
		this.MinimumSize = new System.Drawing.Size(800, 600);
		base.Name = "MainForm";
		base.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
		this.Text = "PCI-1203 ⟷ SV630N — EtherCAT Servo Control";
		base.Load += new System.EventHandler(this.MainForm_Load);
		base.FormClosing += new System.Windows.Forms.FormClosingEventHandler(this.MainForm_FormClosing);
		this.panelTop.ResumeLayout(false);
		this.panelTop.PerformLayout();
		this.grpLog.ResumeLayout(false);
		this.grpLog.PerformLayout();
		this.panelLogTools.ResumeLayout(false);
		this.tabShell.ResumeLayout(false);
		this.pageSetting.ResumeLayout(false);
		this.tabMain.ResumeLayout(false);
		this.tabRing.ResumeLayout(false);
		this.grpRingControl.ResumeLayout(false);
		this.grpRingControl.PerformLayout();
		((System.ComponentModel.ISupportInitialize)this.numRing).EndInit();
		this.grpSlaveState.ResumeLayout(false);
		this.grpSlaveState.PerformLayout();
		((System.ComponentModel.ISupportInitialize)this.numSlaveId).EndInit();
		this.grpEcatOpen.ResumeLayout(false);
		this.grpEcatOpen.PerformLayout();
		((System.ComponentModel.ISupportInitialize)this.numRing0Slaves).EndInit();
		((System.ComponentModel.ISupportInitialize)this.numRing1Slaves).EndInit();
		((System.ComponentModel.ISupportInitialize)this.numEcatTimeout).EndInit();
		this.tabAxis.ResumeLayout(false);
		this.grpAxisOpen.ResumeLayout(false);
		this.grpAxisOpen.PerformLayout();
		((System.ComponentModel.ISupportInitialize)this.numPhysicalAxis).EndInit();
		((System.ComponentModel.ISupportInitialize)this.numAxisSlaveId).EndInit();
		((System.ComponentModel.ISupportInitialize)this.numAxisSubId).EndInit();
		this.grpServo.ResumeLayout(false);
		this.grpAxisStatus.ResumeLayout(false);
		this.grpAxisStatus.PerformLayout();
		this.grpMotionIo.ResumeLayout(false);
		this.grpMotionIo.PerformLayout();
		this.tabJogPtp.ResumeLayout(false);
		this.grpJog.ResumeLayout(false);
		this.grpJog.PerformLayout();
		this.grpPtp.ResumeLayout(false);
		this.grpPtp.PerformLayout();
		this.grpQuickStatus.ResumeLayout(false);
		this.grpQuickStatus.PerformLayout();
		this.grpCalib.ResumeLayout(false);
		this.grpCalib.PerformLayout();
		this.tabHoming.ResumeLayout(false);
		this.grpHomingParams.ResumeLayout(false);
		this.grpHomingParams.PerformLayout();
		this.grpHomingRun.ResumeLayout(false);
		this.grpHomingRun.PerformLayout();
		this.grpOrigin.ResumeLayout(false);
		this.grpOrigin.PerformLayout();
		this.tabSdo.ResumeLayout(false);
		this.grpSdoTarget.ResumeLayout(false);
		this.grpSdoTarget.PerformLayout();
		((System.ComponentModel.ISupportInitialize)this.numSdoRing).EndInit();
		((System.ComponentModel.ISupportInitialize)this.numSdoSlaveId).EndInit();
		this.grpSdoObject.ResumeLayout(false);
		this.grpSdoObject.PerformLayout();
		((System.ComponentModel.ISupportInitialize)this.numHGroup).EndInit();
		((System.ComponentModel.ISupportInitialize)this.numHOffset).EndInit();
		this.grpSdoActions.ResumeLayout(false);
		this.grpSdoActions.PerformLayout();
		base.ResumeLayout(false);
	}

	private void InitializePageLogic()
	{
		_store = new ModelStore(ModelStore.ResolveDefaultDirectory());
		_runner = new ModelRunner(_axes, _master);
		_runner.Progress += runner_Progress;
		_runner.Finished += runner_Finished;
		Log("Model directory: " + _store.Directory);
		try
		{
			_store.EnsureDirectory();
		}
		catch (Exception ex)
		{
			Log("Warning: " + ex.Message);
		}
		RefreshModelLists();
		RefreshEditUi();
	}

	private void btnAutoConnect_Click(object sender, EventArgs e)
	{
		AutoConnect(manual: true);
	}

	private void AutoConnect(bool manual)
	{
		if (_master.IsOpen && !manual)
		{
			return;
		}
		Log("-- Auto connect --");
		if (!_master.IsOpen)
		{
			if (cmbDevice.Items.Count == 0)
			{
				RefreshDeviceList(report: false);
			}
			DeviceEntry? deviceEntry = cmbDevice.SelectedItem as DeviceEntry?;
			if (!deviceEntry.HasValue)
			{
				Log("  No card found - check that the card is seated and the driver is installed");
				UpdateUiEnabled();
				return;
			}
			try
			{
				_master.Open(deviceEntry.Value.DeviceNumber, deviceEntry.Value.DeviceName);
				Log($"  Card {deviceEntry.Value.DeviceName} opened");
			}
			catch (Exception ex)
			{
				Log("  Cannot open card: " + ex.Message);
				Log("  If Common Motion Utility is still holding the card, close it and press \"Reconnect\"");
				UpdateUiEnabled();
				return;
			}
		}
		ushort ring = Ring;
		try
		{
			_master.StartRing(ring);
			Log("  Start ring " + ring + " sent");
		}
		catch (Exception ex2)
		{
			Log("  Start ring failed: " + ex2.Message);
		}
		ushort[] array = WaitForSlaves(ring, 5000);
		if (array.Length == 0)
		{
			Log("  No slave found on ring " + ring + " - check the cable at the drive IN port (CN3) and drive power");
			UpdateUiEnabled();
			return;
		}
		Log(string.Format("  Found {0} slave(s): {1}", array.Length, string.Join(", ", Array.ConvertAll(array, (ushort x) => x.ToString(CultureInfo.InvariantCulture)))));
		int num = 0;
		ushort[] array2 = array;
		foreach (ushort num3 in array2)
		{
			EtherCATSlaveStates etherCATSlaveStates;
			try
			{
				etherCATSlaveStates = _master.GetSlaveState(ring, num3);
			}
			catch (Exception)
			{
				etherCATSlaveStates = EtherCATSlaveStates.EC_SLAVE_STATE_UNKNOWN;
			}
			if (etherCATSlaveStates != EtherCATSlaveStates.EC_SLAVE_STATE_OP)
			{
				Log($"  slave {num3} is in state {etherCATSlaveStates} (not OP yet) - trying to open the axis anyway");
			}
			try
			{
				_axes.OpenBySlaveId(_master.Handle, num3, 0);
				ApplySavedCalibration();
				num++;
				Log($"  Axis for slave {num3} opened ({_axis.OpenedAs})");
			}
			catch (Exception ex4)
			{
				Log($"  Cannot open axis for slave {num3}: {ex4.Message}");
			}
		}
		if (num > 0)
		{
			ServoAxis servoAxis = _axes.OpenAxes[0];
			_axes.Select(servoAxis);
			SetNumeric(numSdoSlaveId, (servoAxis.ResolvedSlaveId >= 0) ? servoAxis.ResolvedSlaveId : array[0]);
			SetNumeric(numAxisSlaveId, (servoAxis.ResolvedSlaveId >= 0) ? servoAxis.ResolvedSlaveId : array[0]);
			_statusFailures = 0;
			ReadPpuIntoUi();
			ReadProfileIntoUi();
		}
		int num4 = 0;
		if (num > 0 && AutoServoOnEnabled)
		{
			num4 = ServoOnAll();
		}
		else if (num > 0)
		{
			Log("   Servo ON skipped (AutoServoOn = false in .exe.config)");
		}
		Log($"-- Connected: {num}/{array.Length} axes open, {num4} servo ON --");
		UpdateUiEnabled();
	}

	private int ServoOnAll()
	{
		List<ServoAxis> openAxes = _axes.OpenAxes;
		foreach (ServoAxis item in openAxes)
		{
			try
			{
				item.SetServoOn(on: true);
			}
			catch (MotionException ex)
			{
				Log($"  Servo ON failed for {item.OpenedAs}: {ex.Message}");
			}
		}
		int num = 0;
		List<ServoAxis> list = new List<ServoAxis>(openAxes);
		for (int i = 0; i < 3000; i += 150)
		{
			if (list.Count <= 0)
			{
				break;
			}
			Application.DoEvents();
			Thread.Sleep(150);
			for (int num2 = list.Count - 1; num2 >= 0; num2--)
			{
				try
				{
					if (list[num2].IsServoOn)
					{
						Log("  Servo ON: " + list[num2].OpenedAs);
						list.RemoveAt(num2);
						num++;
					}
				}
				catch (MotionException)
				{
				}
			}
		}
		foreach (ServoAxis item2 in list)
		{
			string arg;
			try
			{
				arg = $"statusword 0x{item2.StatusWord:X4} = {Sv630n.DescribeStatusWord(item2.StatusWord)}";
			}
			catch (MotionException)
			{
				arg = "statusword not readable";
			}
			Log($"  Servo did NOT come on: {item2.OpenedAs} - {arg}");
			Log("    Check latched faults (press Reset Error), STO/safety, main power, and whether the slave reached OP");
		}
		return num;
	}

	private ushort[] WaitForSlaves(ushort ring, int timeoutMs)
	{
		for (int i = 0; i < timeoutMs; i += 200)
		{
			try
			{
				ushort[] slaveIds = _master.GetSlaveIds(ring);
				if (slaveIds.Length != 0)
				{
					return slaveIds;
				}
			}
			catch (Exception)
			{
			}
			Application.DoEvents();
			Thread.Sleep(200);
		}
		return new ushort[0];
	}

	private void RefreshModelLists()
	{
		List<string> list;
		try
		{
			list = _store.ListNames();
		}
		catch (Exception ex)
		{
			Log("Cannot read the model list: " + ex.Message);
			return;
		}
		string text = cmbRunModel.SelectedItem as string;
		string text2 = cmbEditModel.SelectedItem as string;
		cmbRunModel.Items.Clear();
		cmbEditModel.Items.Clear();
		foreach (string item in list)
		{
			cmbRunModel.Items.Add(item);
			cmbEditModel.Items.Add(item);
		}
		if (text != null && cmbRunModel.Items.Contains(text))
		{
			cmbRunModel.SelectedItem = text;
		}
		if (text2 != null && cmbEditModel.Items.Contains(text2))
		{
			cmbEditModel.SelectedItem = text2;
		}
	}

	private void RefreshEditUi()
	{
		txtModelName.Text = _editing.Name;
		chkHomeBeforeStart.Checked = _editing.HomeBeforeStart;
		numLoopCount.Value = Math.Max(numLoopCount.Minimum, Math.Min(numLoopCount.Maximum, _editing.LoopCount));
		RefreshStepList();
	}

	private void RefreshStepList()
	{
		int num = ((lvSteps.SelectedIndices.Count > 0) ? lvSteps.SelectedIndices[0] : (-1));
		lvSteps.BeginUpdate();
		lvSteps.Items.Clear();
		for (int i = 0; i < _editing.Steps.Count; i++)
		{
			ModelStep modelStep = _editing.Steps[i];
			ListViewItem listViewItem = new ListViewItem((i + 1).ToString(CultureInfo.InvariantCulture));
			listViewItem.SubItems.Add(string.IsNullOrEmpty(modelStep.Name) ? "(unnamed)" : modelStep.Name);
			listViewItem.SubItems.Add(modelStep.Moves.Count.ToString(CultureInfo.InvariantCulture));
			listViewItem.SubItems.Add(modelStep.DwellMs.ToString(CultureInfo.InvariantCulture));
			lvSteps.Items.Add(listViewItem);
		}
		lvSteps.EndUpdate();
		if (num >= 0 && num < lvSteps.Items.Count)
		{
			lvSteps.Items[num].Selected = true;
		}
		else
		{
			RefreshMoveList();
		}
	}

	private ModelStep SelectedStep()
	{
		if (lvSteps.SelectedIndices.Count == 0)
		{
			return null;
		}
		int num = lvSteps.SelectedIndices[0];
		if (num < 0 || num >= _editing.Steps.Count)
		{
			return null;
		}
		return _editing.Steps[num];
	}

	private void RefreshMoveList()
	{
		ModelStep modelStep = SelectedStep();
		lvMoves.BeginUpdate();
		lvMoves.Items.Clear();
		if (modelStep != null)
		{
			foreach (AxisMove move in modelStep.Moves)
			{
				ListViewItem listViewItem = new ListViewItem(move.SlaveId.ToString(CultureInfo.InvariantCulture));
				listViewItem.SubItems.Add(move.Mode.ToString());
				listViewItem.SubItems.Add(move.Target.ToString("0.###", CultureInfo.InvariantCulture));
				listViewItem.SubItems.Add(move.Vel.ToString("0.###", CultureInfo.InvariantCulture));
				listViewItem.SubItems.Add(move.Acc.ToString("0.###", CultureInfo.InvariantCulture));
				listViewItem.SubItems.Add(move.Dec.ToString("0.###", CultureInfo.InvariantCulture));
				lvMoves.Items.Add(listViewItem);
			}
		}
		lvMoves.EndUpdate();
		bool enabled = modelStep != null && (_runner == null || !_runner.IsRunning);
		btnMoveAdd.Enabled = enabled;
		btnMoveUpdate.Enabled = enabled;
		btnMoveRemove.Enabled = enabled;
	}

	private void lvSteps_SelectedIndexChanged(object sender, EventArgs e)
	{
		ModelStep modelStep = SelectedStep();
		if (modelStep != null)
		{
			txtStepName.Text = modelStep.Name;
			numStepDwell.Value = Math.Max(numStepDwell.Minimum, Math.Min(numStepDwell.Maximum, modelStep.DwellMs));
		}
		RefreshMoveList();
	}

	private void lvMoves_SelectedIndexChanged(object sender, EventArgs e)
	{
		ModelStep modelStep = SelectedStep();
		if (modelStep != null && lvMoves.SelectedIndices.Count != 0)
		{
			int num = lvMoves.SelectedIndices[0];
			if (num >= 0 && num < modelStep.Moves.Count)
			{
				AxisMove axisMove = modelStep.Moves[num];
				numMoveSlave.Value = Math.Max(numMoveSlave.Minimum, Math.Min(numMoveSlave.Maximum, axisMove.SlaveId));
				cmbMoveMode.SelectedIndex = ((axisMove.Mode != MoveMode.Absolute) ? 1 : 0);
				txtMoveTarget.Text = axisMove.Target.ToString("0.###", CultureInfo.InvariantCulture);
				txtMoveVel.Text = axisMove.Vel.ToString("0.###", CultureInfo.InvariantCulture);
				txtMoveAcc.Text = axisMove.Acc.ToString("0.###", CultureInfo.InvariantCulture);
				txtMoveDec.Text = axisMove.Dec.ToString("0.###", CultureInfo.InvariantCulture);
			}
		}
	}

	private void btnEditNew_Click(object sender, EventArgs e)
	{
		_editing = new MotionModel();
		RefreshEditUi();
		Log("New model started - give it a name, then press \"Create / Save model\"");
	}

	private void btnEditLoad_Click(object sender, EventArgs e)
	{
		string name = cmbEditModel.SelectedItem as string;
		if (name == null)
		{
			Warn("No model selected to load");
			return;
		}
		Guarded("Load model", () =>
		{
			_editing = _store.Load(name);
			RefreshEditUi();
			Log($"Loaded model \"{name}\" - {_editing.Steps.Count} step(s)");
		});
	}

	private void btnEditSave_Click(object sender, EventArgs e)
	{
		_editing.Name = txtModelName.Text.Trim();
		_editing.HomeBeforeStart = chkHomeBeforeStart.Checked;
		_editing.LoopCount = (int)numLoopCount.Value;
		List<string> list = _editing.Validate();
		if (list.Count > 0)
		{
			Warn("Cannot save:\n  " + string.Join("\n  ", list.ToArray()));
		}
		else
		{
			if (_store.Exists(_editing.Name) && MessageBox.Show(this, $"A model named \"{_editing.Name}\" already exists. Overwrite it?", "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
			{
				return;
			}
			Guarded("Save model", () =>
			{
				_store.Save(_editing);
				RefreshModelLists();
				cmbEditModel.SelectedItem = _editing.Name;
				if (_editing.Name.Equals(cmbRunModel.SelectedItem as string, StringComparison.Ordinal))
				{
					cmbRunModel_SelectedIndexChanged(cmbRunModel, EventArgs.Empty);
				}
				Log($"Saved model \"{_editing.Name}\" to {_store.PathFor(_editing.Name)}");
			});
		}
	}

	private void btnEditDelete_Click(object sender, EventArgs e)
	{
		string name = cmbEditModel.SelectedItem as string;
		if (name == null)
		{
			Warn("No model selected to delete");
		}
		else if (MessageBox.Show(this, $"Delete model \"{name}\" permanently?", "Confirm delete", MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation) == DialogResult.Yes)
		{
			Guarded("Delete model", () =>
			{
				_store.Delete(name);
				RefreshModelLists();
				Log("Deleted model \"" + name + "\"");
			});
		}
	}

	private void btnStepAdd_Click(object sender, EventArgs e)
	{
		_editing.Steps.Add(new ModelStep
		{
			Name = txtStepName.Text.Trim(),
			DwellMs = (int)numStepDwell.Value
		});
		RefreshStepList();
		lvSteps.Items[lvSteps.Items.Count - 1].Selected = true;
	}

	private void btnStepUpdate_Click(object sender, EventArgs e)
	{
		ModelStep modelStep = SelectedStep();
		if (modelStep == null)
		{
			Warn("No step selected");
			return;
		}
		modelStep.Name = txtStepName.Text.Trim();
		modelStep.DwellMs = (int)numStepDwell.Value;
		RefreshStepList();
	}

	private void btnStepRemove_Click(object sender, EventArgs e)
	{
		if (lvSteps.SelectedIndices.Count == 0)
		{
			Warn("No step selected");
			return;
		}
		_editing.Steps.RemoveAt(lvSteps.SelectedIndices[0]);
		RefreshStepList();
	}

	private void btnStepGoto_Click(object sender, EventArgs e)
	{
		ModelStep modelStep = SelectedStep();
		if (modelStep == null)
		{
			Warn("No step selected");
			return;
		}
		if (_runner.IsRunning)
		{
			Warn("Something is already running — press Stop first");
			return;
		}
		_runner.Ring = (ushort)numSdoRing.Value;
		try
		{
			_runner.StartStep(modelStep);
		}
		catch (Exception ex)
		{
			Warn(ex.Message);
			return;
		}
		Log(string.Format("Go to step {0}{1} — {2} axis move(s)", lvSteps.SelectedIndices[0] + 1, string.IsNullOrEmpty(modelStep.Name) ? "" : (" \"" + modelStep.Name + "\""), modelStep.Moves.Count));
		lblRunState.Text = "Running step...";
		lblRunState.ForeColor = SystemColors.ControlText;
		UpdateRunButtons(running: true);
	}

	private void btnStepUp_Click(object sender, EventArgs e)
	{
		MoveStep(-1);
	}

	private void btnStepDown_Click(object sender, EventArgs e)
	{
		MoveStep(1);
	}

	private void MoveStep(int delta)
	{
		if (lvSteps.SelectedIndices.Count != 0)
		{
			int num = lvSteps.SelectedIndices[0];
			int num2 = num + delta;
			if (num2 >= 0 && num2 < _editing.Steps.Count)
			{
				ModelStep item = _editing.Steps[num];
				_editing.Steps.RemoveAt(num);
				_editing.Steps.Insert(num2, item);
				RefreshStepList();
				lvSteps.Items[num2].Selected = true;
			}
		}
	}

	private bool ReadMoveFromUi(out AxisMove move)
	{
		move = null;
		try
		{
			move = new AxisMove
			{
				SlaveId = (int)numMoveSlave.Value,
				Mode = ((cmbMoveMode.SelectedIndex == 1) ? MoveMode.Relative : MoveMode.Absolute),
				Target = ParseDouble(txtMoveTarget, "Target"),
				Vel = ParseDouble(txtMoveVel, "Vel"),
				Acc = ParseDouble(txtMoveAcc, "Acc"),
				Dec = ParseDouble(txtMoveDec, "Dec")
			};
		}
		catch (FormatException ex)
		{
			Warn(ex.Message);
			return false;
		}
		if (move.Vel <= 0.0 || move.Acc <= 0.0 || move.Dec <= 0.0)
		{
			Warn("Vel, Acc and Dec must be greater than 0");
			return false;
		}
		return true;
	}

	private void btnMoveAdd_Click(object sender, EventArgs e)
	{
		ModelStep modelStep = SelectedStep();
		if (modelStep == null)
		{
			Warn("Select a step first");
		}
		else
		{
			if (!ReadMoveFromUi(out var move))
			{
				return;
			}
			foreach (AxisMove move2 in modelStep.Moves)
			{
				if (move2.SlaveId == move.SlaveId)
				{
					Warn($"This step already has a move for slave {move.SlaveId} - one move per axis per step.\nUse \"Update\" instead.");
					return;
				}
			}
			modelStep.Moves.Add(move);
			RefreshStepList();
			RefreshMoveList();
		}
	}

	private void btnMoveUpdate_Click(object sender, EventArgs e)
	{
		ModelStep modelStep = SelectedStep();
		if (modelStep == null || lvMoves.SelectedIndices.Count == 0)
		{
			Warn("No move selected to update");
			return;
		}
		int num = lvMoves.SelectedIndices[0];
		if (!ReadMoveFromUi(out var move))
		{
			return;
		}
		for (int i = 0; i < modelStep.Moves.Count; i++)
		{
			if (i != num && modelStep.Moves[i].SlaveId == move.SlaveId)
			{
				Warn($"This step already has a move for slave {move.SlaveId}");
				return;
			}
		}
		modelStep.Moves[num] = move;
		RefreshMoveList();
	}

	private void btnMoveRemove_Click(object sender, EventArgs e)
	{
		ModelStep modelStep = SelectedStep();
		if (modelStep == null || lvMoves.SelectedIndices.Count == 0)
		{
			Warn("No move selected to remove");
			return;
		}
		modelStep.Moves.RemoveAt(lvMoves.SelectedIndices[0]);
		RefreshStepList();
		RefreshMoveList();
	}

	private void lvRunSteps_SelectedIndexChanged(object sender, EventArgs e)
	{
		if (lvRunSteps.SelectedIndices.Count > 0)
		{
			lvRunSteps.SelectedIndices.Clear();
		}
	}

	private void PopulateRunSteps()
	{
		lvRunSteps.BeginUpdate();
		lvRunSteps.Items.Clear();
		if (_runModel != null)
		{
			for (int i = 0; i < _runModel.Steps.Count; i++)
			{
				ModelStep modelStep = _runModel.Steps[i];
				ListViewItem listViewItem = new ListViewItem((i + 1).ToString(CultureInfo.InvariantCulture));
				listViewItem.SubItems.Add(string.IsNullOrEmpty(modelStep.Name) ? "(unnamed)" : modelStep.Name);
				listViewItem.SubItems.Add(modelStep.Moves.Count.ToString(CultureInfo.InvariantCulture));
				listViewItem.SubItems.Add(modelStep.DwellMs.ToString(CultureInfo.InvariantCulture));
				listViewItem.SubItems.Add("");
				lvRunSteps.Items.Add(listViewItem);
			}
		}
		lvRunSteps.EndUpdate();
		ClearStepStatus();
	}

	private void ClearStepStatus()
	{
		foreach (ListViewItem item in lvRunSteps.Items)
		{
			item.BackColor = SystemColors.Window;
			item.SubItems[4].Text = "";
		}
		_shownLoop = 0;
	}

	private void MarkStepProgress(int loop, int totalLoops, int stepIndex)
	{
		if (stepIndex < 1 || stepIndex > lvRunSteps.Items.Count)
		{
			return;
		}
		if (loop != _shownLoop)
		{
			ClearStepStatus();
			_shownLoop = loop;
		}
		for (int i = 0; i < lvRunSteps.Items.Count; i++)
		{
			ListViewItem listViewItem = lvRunSteps.Items[i];
			if (i < stepIndex - 1)
			{
				listViewItem.BackColor = StepDone;
				listViewItem.SubItems[4].Text = "done";
			}
			else if (i == stepIndex - 1)
			{
				listViewItem.BackColor = StepRunning;
				listViewItem.SubItems[4].Text = ((totalLoops > 1) ? string.Format(CultureInfo.InvariantCulture, "running (loop {0}/{1})", loop, totalLoops) : "running");
				listViewItem.EnsureVisible();
			}
			else
			{
				listViewItem.BackColor = SystemColors.Window;
				listViewItem.SubItems[4].Text = "";
			}
		}
	}

	private void FinishStepStatus(RunOutcome outcome)
	{
		foreach (ListViewItem item in lvRunSteps.Items)
		{
			if (outcome == RunOutcome.Completed)
			{
				item.BackColor = StepDone;
				item.SubItems[4].Text = "done";
			}
			else if (item.BackColor == StepRunning)
			{
				item.BackColor = ((outcome == RunOutcome.Faulted) ? LampAlarm : SystemColors.Window);
				item.SubItems[4].Text = ((outcome == RunOutcome.Faulted) ? "failed" : "stopped");
			}
		}
		_shownLoop = 0;
	}

	private void btnReloadModels_Click(object sender, EventArgs e)
	{
		RefreshModelLists();
		Log("Model list refreshed from " + _store.Directory);
	}

	private void cmbRunModel_SelectedIndexChanged(object sender, EventArgs e)
	{
		if (cmbRunModel.SelectedItem is string modelName)
		{
			try
			{
				_runModel = _store.Load(modelName);
			}
			catch (Exception ex)
			{
				_runModel = null;
				lblModelSummary.Text = "Cannot load model: " + ex.Message;
				PopulateRunSteps();
				return;
			}
			PopulateRunSteps();
			List<int> list = _runModel.UsedSlaveIds();
			lblModelSummary.Text = string.Format("{0} step(s) · {1} loop(s) · uses slave {2}{3}", _runModel.Steps.Count, _runModel.LoopCount, (list.Count == 0) ? "—" : string.Join(", ", list.ConvertAll((int x) => x.ToString(CultureInfo.InvariantCulture)).ToArray()), _runModel.HomeBeforeStart ? " · Home before start" : "");
		}
	}

	private void btnRunOnce_Click(object sender, EventArgs e)
	{
		StartRun("");
	}

	private void btnOrigin_Click(object sender, EventArgs e)
	{
		if (_runner.IsRunning)
		{
			Warn("Something is already running — press STOP first");
		}
		else if (MessageBox.Show(this, "Home every open axis now?\n\nEach drive runs the homing method stored in it (0x6098).\nMake sure the path is clear before continuing.", "Confirm ORIGIN", MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation) == DialogResult.Yes)
		{
			try
			{
				_runner.Ring = (ushort)numSdoRing.Value;
				_runner.StartHomeAll();
			}
			catch (Exception ex)
			{
				lblRunState.Text = "Cannot home";
				lblRunState.ForeColor = LampAlarm;
				Warn(ex.Message);
				return;
			}
			lblRunState.Text = "Homing...";
			lblRunState.ForeColor = SystemColors.ControlText;
			Log("ORIGIN pressed - homing every open axis");
			UpdateRunButtons(running: true);
		}
	}

	private void StartRun(string triggerValue)
	{
		if (_runner.IsRunning)
		{
			Warn("The previous run has not finished yet");
			return;
		}
		if (_runModel == null)
		{
			Warn("No model selected to run");
			return;
		}
		_runner.Ring = (ushort)numSdoRing.Value;
		ClearStepStatus();
		_runningWholeModel = true;
		try
		{
			_runner.Start(_runModel, triggerValue);
		}
		catch (Exception ex)
		{
			_runningWholeModel = false;
			lblRunState.Text = "Cannot start";
			lblRunState.ForeColor = LampAlarm;
			Warn(ex.Message);
			return;
		}
		lblRunState.Text = "Running...";
		lblRunState.ForeColor = SystemColors.ControlText;
		Log(string.Format("Started model \"{0}\"{1}", _runModel.Name, string.IsNullOrEmpty(triggerValue) ? "" : (" (input value: " + triggerValue + ")")));
		UpdateRunButtons(running: true);
	}

	private void btnStopRun_Click(object sender, EventArgs e)
	{
		_runner.RequestStop();
		lblRunState.Text = "Stopping...";
		Log("STOP pressed - decelerating every axis");
	}

	private void UpdateRunButtons(bool running)
	{
		btnRunOnce.Enabled = !running;
		btnStopRun.Enabled = running;
		btnOrigin.Enabled = !running;
		cmbRunModel.Enabled = !running;
		btnReloadModels.Enabled = !running;
		btnStepGoto.Enabled = !running;
		btnStepStop.Enabled = running;
		btnStepAdd.Enabled = !running;
		btnStepUpdate.Enabled = !running;
		btnStepRemove.Enabled = !running;
		btnStepUp.Enabled = !running;
		btnStepDown.Enabled = !running;
		btnEditLoad.Enabled = !running;
		btnEditNew.Enabled = !running;
		btnEditSave.Enabled = !running;
		btnEditDelete.Enabled = !running;
	}

	private void runner_Progress(object sender, RunProgressEventArgs e)
	{
		if (IsDisposed)
		{
			return;
		}
		BeginInvoke((MethodInvoker)(() =>
		{
			lblRunProgress.Text = ((e.StepIndex == 0) ? e.Message : $"loop {e.Loop}/{e.TotalLoops} · step {e.StepIndex}/{e.TotalSteps} · {e.Message}");
			if (_runningWholeModel && e.StepIndex > 0)
			{
				MarkStepProgress(e.Loop, e.TotalLoops, e.StepIndex);
			}
		}));
	}

	private void runner_Finished(object sender, RunFinishedEventArgs e)
	{
		if (IsDisposed)
		{
			return;
		}
		BeginInvoke((MethodInvoker)(() =>
		{
			UpdateRunButtons(running: false);
			lblRunProgress.Text = "";
			if (_runningWholeModel)
			{
				FinishStepStatus(e.Outcome);
			}
			_runningWholeModel = false;
			switch (e.Outcome)
			{
			case RunOutcome.Completed:
				lblRunState.Text = "Finished";
				lblRunState.ForeColor = Color.FromArgb(0, 120, 0);
				break;
			case RunOutcome.Stopped:
				lblRunState.Text = "Stopped";
				lblRunState.ForeColor = SystemColors.ControlText;
				break;
			default:
				lblRunState.Text = "Failed";
				lblRunState.ForeColor = LampAlarm;
				break;
			}
			Log($"Run finished [{e.Outcome}] - {e.Message}");
		}));
	}

	private void InitializePages()
	{
		MoveDeviceBarIntoSetting();
		BuildMainPage();
		BuildEditPage();
	}

	private void MoveDeviceBarIntoSetting()
	{
		Controls.Remove(panelTop);
		foreach (Control control in tabRing.Controls)
		{
			control.Top += 84;
		}
		panelTop.Dock = DockStyle.None;
		panelTop.Location = new Point(14, 8);
		panelTop.Size = new Size(980, 72);
		panelTop.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
		btnAutoConnect = new Button
		{
			Text = "Reconnect",
			Location = new Point(670, 9),
			Size = new Size(120, 26)
		};
		btnAutoConnect.Click += btnAutoConnect_Click;
		panelTop.Controls.Add(btnAutoConnect);
		lblConnState.Location = new Point(12, 46);
		tabRing.Controls.Add(panelTop);
	}

	private void BuildMainPage()
	{
		GroupBox groupBox = new GroupBox
		{
			Text = "Model to run",
			Location = new Point(14, 12),
			Size = new Size(980, 108),
			Anchor = (AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right)
		};
		groupBox.Controls.Add(new Label
		{
			Text = "Model:",
			AutoSize = true,
			Location = new Point(16, 32)
		});
		cmbRunModel = new ComboBox
		{
			Location = new Point(80, 28),
			Size = new Size(300, 24),
			DropDownStyle = ComboBoxStyle.DropDownList
		};
		cmbRunModel.SelectedIndexChanged += cmbRunModel_SelectedIndexChanged;
		groupBox.Controls.Add(cmbRunModel);
		btnReloadModels = new Button
		{
			Text = "Refresh list",
			Location = new Point(392, 27),
			Size = new Size(120, 27)
		};
		btnReloadModels.Click += btnReloadModels_Click;
		groupBox.Controls.Add(btnReloadModels);
		lblModelSummary = new Label
		{
			Text = "No model selected",
			AutoSize = false,
			Location = new Point(16, 64),
			Size = new Size(940, 34),
			ForeColor = SystemColors.GrayText,
			Anchor = (AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right)
		};
		groupBox.Controls.Add(lblModelSummary);
		GroupBox groupBox2 = new GroupBox
		{
			Text = "Run",
			Location = new Point(14, 130),
			Size = new Size(980, 126),
			Anchor = (AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right)
		};
		btnRunOnce = new Button
		{
			Text = "▶  START",
			Location = new Point(16, 26),
			Size = new Size(150, 40)
		};
		btnRunOnce.Click += btnRunOnce_Click;
		groupBox2.Controls.Add(btnRunOnce);
		btnStopRun = new Button
		{
			Text = "■  STOP",
			Location = new Point(180, 26),
			Size = new Size(150, 40),
			Enabled = false
		};
		btnStopRun.Click += btnStopRun_Click;
		groupBox2.Controls.Add(btnStopRun);
		btnOrigin = new Button
		{
			Text = "⌂  ORIGIN",
			Location = new Point(360, 26),
			Size = new Size(150, 40)
		};
		btnOrigin.Click += btnOrigin_Click;
		groupBox2.Controls.Add(btnOrigin);
		groupBox2.Controls.Add(new Label
		{
			Text = "ORIGIN homes every open axis using the homing settings already stored in each drive.",
			AutoSize = true,
			Location = new Point(524, 38),
			ForeColor = SystemColors.GrayText
		});
		lblRunState = new Label
		{
			Text = "Idle",
			AutoSize = false,
			Location = new Point(16, 80),
			Size = new Size(490, 24),
			Font = new Font(Font, FontStyle.Bold)
		};
		groupBox2.Controls.Add(lblRunState);
		lblRunProgress = new Label
		{
			Text = "",
			AutoSize = false,
			Location = new Point(516, 80),
			Size = new Size(440, 24),
			Anchor = (AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right)
		};
		groupBox2.Controls.Add(lblRunProgress);
		Label value = new Label
		{
			Text = "Card, ring, axes and Servo ON are set up automatically at startup.\r\nSTOP decelerates every axis — it is not a replacement for the hardware E-stop.",
			AutoSize = false,
			Location = new Point(18, 266),
			Size = new Size(960, 44),
			ForeColor = SystemColors.GrayText,
			Anchor = (AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right)
		};
		GroupBox groupBox3 = new GroupBox
		{
			Text = "Steps",
			Location = new Point(14, 320),
			Size = new Size(980, 200),
			Anchor = (AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right)
		};
		lvRunSteps = new ListView
		{
			Location = new Point(14, 26),
			Size = new Size(952, 160),
			Anchor = (AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right),
			View = View.Details,
			FullRowSelect = true,
			MultiSelect = false,
			HideSelection = true
		};
		lvRunSteps.Columns.Add("#", 40);
		lvRunSteps.Columns.Add("Step name", 300);
		lvRunSteps.Columns.Add("Axes", 60);
		lvRunSteps.Columns.Add("Dwell (ms)", 90);
		lvRunSteps.Columns.Add("Status", 120);
		lvRunSteps.SelectedIndexChanged += lvRunSteps_SelectedIndexChanged;
		groupBox3.Controls.Add(lvRunSteps);
		pageMain.Controls.Add(groupBox);
		pageMain.Controls.Add(groupBox2);
		pageMain.Controls.Add(value);
		pageMain.Controls.Add(groupBox3);
	}

	private void BuildEditPage()
	{
		GroupBox groupBox = new GroupBox
		{
			Text = "Model",
			Location = new Point(14, 12),
			Size = new Size(980, 96),
			Anchor = (AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right)
		};
		groupBox.Controls.Add(new Label
		{
			Text = "Open:",
			AutoSize = true,
			Location = new Point(16, 30)
		});
		cmbEditModel = new ComboBox
		{
			Location = new Point(74, 26),
			Size = new Size(240, 24),
			DropDownStyle = ComboBoxStyle.DropDownList
		};
		groupBox.Controls.Add(cmbEditModel);
		btnEditLoad = new Button
		{
			Text = "Load",
			Location = new Point(324, 25),
			Size = new Size(80, 27)
		};
		btnEditLoad.Click += btnEditLoad_Click;
		groupBox.Controls.Add(btnEditLoad);
		btnEditNew = new Button
		{
			Text = "New",
			Location = new Point(412, 25),
			Size = new Size(80, 27)
		};
		btnEditNew.Click += btnEditNew_Click;
		groupBox.Controls.Add(btnEditNew);
		btnEditDelete = new Button
		{
			Text = "Delete",
			Location = new Point(500, 25),
			Size = new Size(80, 27)
		};
		btnEditDelete.Click += btnEditDelete_Click;
		groupBox.Controls.Add(btnEditDelete);
		groupBox.Controls.Add(new Label
		{
			Text = "Name:",
			AutoSize = true,
			Location = new Point(16, 64)
		});
		txtModelName = new TextBox
		{
			Location = new Point(74, 60),
			Size = new Size(240, 24)
		};
		groupBox.Controls.Add(txtModelName);
		chkHomeBeforeStart = new CheckBox
		{
			Text = "Home before start",
			AutoSize = true,
			Location = new Point(330, 62)
		};
		groupBox.Controls.Add(chkHomeBeforeStart);
		groupBox.Controls.Add(new Label
		{
			Text = "Loops:",
			AutoSize = true,
			Location = new Point(496, 64)
		});
		numLoopCount = new NumericUpDown
		{
			Location = new Point(556, 60),
			Size = new Size(80, 24),
			Minimum = 1m,
			Maximum = 100000m,
			Value = 1m
		};
		groupBox.Controls.Add(numLoopCount);
		btnEditSave = new Button
		{
			Text = "Create / Save model",
			Location = new Point(660, 57),
			Size = new Size(170, 30)
		};
		btnEditSave.Click += btnEditSave_Click;
		groupBox.Controls.Add(btnEditSave);
		GroupBox groupBox2 = new GroupBox
		{
			Text = "Step sequence  (runs top to bottom)",
			Location = new Point(14, 118),
			Size = new Size(480, 386),
			Anchor = (AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left)
		};
		lvSteps = new ListView
		{
			Location = new Point(14, 26),
			Size = new Size(452, 210),
			Anchor = (AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right),
			View = View.Details,
			FullRowSelect = true,
			MultiSelect = false,
			HideSelection = false
		};
		lvSteps.Columns.Add("#", 36);
		lvSteps.Columns.Add("Step name", 190);
		lvSteps.Columns.Add("Axes", 60);
		lvSteps.Columns.Add("Dwell (ms)", 90);
		lvSteps.SelectedIndexChanged += lvSteps_SelectedIndexChanged;
		groupBox2.Controls.Add(lvSteps);
		groupBox2.Controls.Add(new Label
		{
			Text = "Name:",
			AutoSize = true,
			Location = new Point(14, 252),
			Anchor = (AnchorStyles.Bottom | AnchorStyles.Left)
		});
		txtStepName = new TextBox
		{
			Location = new Point(72, 248),
			Size = new Size(220, 24),
			Anchor = (AnchorStyles.Bottom | AnchorStyles.Left)
		};
		groupBox2.Controls.Add(txtStepName);
		groupBox2.Controls.Add(new Label
		{
			Text = "Dwell (ms):",
			AutoSize = true,
			Location = new Point(302, 252),
			Anchor = (AnchorStyles.Bottom | AnchorStyles.Left)
		});
		numStepDwell = new NumericUpDown
		{
			Location = new Point(386, 248),
			Size = new Size(80, 24),
			Maximum = 3600000m,
			Anchor = (AnchorStyles.Bottom | AnchorStyles.Left)
		};
		groupBox2.Controls.Add(numStepDwell);
		btnStepAdd = new Button
		{
			Text = "Add step",
			Location = new Point(14, 284),
			Size = new Size(104, 30),
			Anchor = (AnchorStyles.Bottom | AnchorStyles.Left)
		};
		btnStepAdd.Click += btnStepAdd_Click;
		groupBox2.Controls.Add(btnStepAdd);
		btnStepUpdate = new Button
		{
			Text = "Update",
			Location = new Point(126, 284),
			Size = new Size(104, 30),
			Anchor = (AnchorStyles.Bottom | AnchorStyles.Left)
		};
		btnStepUpdate.Click += btnStepUpdate_Click;
		groupBox2.Controls.Add(btnStepUpdate);
		btnStepRemove = new Button
		{
			Text = "Remove",
			Location = new Point(238, 284),
			Size = new Size(90, 30),
			Anchor = (AnchorStyles.Bottom | AnchorStyles.Left)
		};
		btnStepRemove.Click += btnStepRemove_Click;
		groupBox2.Controls.Add(btnStepRemove);
		btnStepUp = new Button
		{
			Text = "▲",
			Location = new Point(336, 284),
			Size = new Size(60, 30),
			Anchor = (AnchorStyles.Bottom | AnchorStyles.Left)
		};
		btnStepUp.Click += btnStepUp_Click;
		groupBox2.Controls.Add(btnStepUp);
		btnStepDown = new Button
		{
			Text = "▼",
			Location = new Point(404, 284),
			Size = new Size(62, 30),
			Anchor = (AnchorStyles.Bottom | AnchorStyles.Left)
		};
		btnStepDown.Click += btnStepDown_Click;
		groupBox2.Controls.Add(btnStepDown);
		btnStepGoto = new Button
		{
			Text = "▶  Go to step",
			Location = new Point(14, 320),
			Size = new Size(150, 30),
			Anchor = (AnchorStyles.Bottom | AnchorStyles.Left)
		};
		btnStepGoto.Click += btnStepGoto_Click;
		groupBox2.Controls.Add(btnStepGoto);
		btnStepStop = new Button
		{
			Text = "■  Stop",
			Location = new Point(172, 320),
			Size = new Size(90, 30),
			Enabled = false,
			Anchor = (AnchorStyles.Bottom | AnchorStyles.Left)
		};
		btnStepStop.Click += btnStopRun_Click;
		groupBox2.Controls.Add(btnStepStop);
		groupBox2.Controls.Add(new Label
		{
			Text = "Runs the selected step once.\r\nNo homing, no loop, no dwell.",
			AutoSize = false,
			Location = new Point(272, 318),
			Size = new Size(194, 36),
			ForeColor = SystemColors.GrayText,
			Anchor = (AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right)
		});
		groupBox2.Controls.Add(new Label
		{
			Text = "All axes in a step start together; the next step waits for all of them.",
			AutoSize = false,
			Location = new Point(14, 358),
			Size = new Size(452, 18),
			ForeColor = SystemColors.GrayText,
			Anchor = (AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right)
		});
		GroupBox groupBox3 = new GroupBox
		{
			Text = "Moves in the selected step",
			Location = new Point(506, 118),
			Size = new Size(488, 386),
			Anchor = (AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right)
		};
		lvMoves = new ListView
		{
			Location = new Point(14, 26),
			Size = new Size(460, 176),
			Anchor = (AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right),
			View = View.Details,
			FullRowSelect = true,
			MultiSelect = false,
			HideSelection = false
		};
		lvMoves.Columns.Add("Slave", 56);
		lvMoves.Columns.Add("Mode", 80);
		lvMoves.Columns.Add("Target", 88);
		lvMoves.Columns.Add("Vel", 76);
		lvMoves.Columns.Add("Acc", 76);
		lvMoves.Columns.Add("Dec", 76);
		lvMoves.SelectedIndexChanged += lvMoves_SelectedIndexChanged;
		groupBox3.Controls.Add(lvMoves);
		groupBox3.Controls.Add(new Label
		{
			Text = "Slave:",
			AutoSize = true,
			Location = new Point(14, 218),
			Anchor = (AnchorStyles.Bottom | AnchorStyles.Left)
		});
		numMoveSlave = new NumericUpDown
		{
			Location = new Point(76, 214),
			Size = new Size(64, 24),
			Minimum = 0m,
			Maximum = 255m,
			Value = 1m,
			Anchor = (AnchorStyles.Bottom | AnchorStyles.Left)
		};
		groupBox3.Controls.Add(numMoveSlave);
		groupBox3.Controls.Add(new Label
		{
			Text = "Mode:",
			AutoSize = true,
			Location = new Point(156, 218),
			Anchor = (AnchorStyles.Bottom | AnchorStyles.Left)
		});
		cmbMoveMode = new ComboBox
		{
			Location = new Point(212, 214),
			Size = new Size(140, 24),
			DropDownStyle = ComboBoxStyle.DropDownList,
			Anchor = (AnchorStyles.Bottom | AnchorStyles.Left)
		};
		cmbMoveMode.Items.Add("Absolute");
		cmbMoveMode.Items.Add("Relative");
		cmbMoveMode.SelectedIndex = 0;
		groupBox3.Controls.Add(cmbMoveMode);
		groupBox3.Controls.Add(new Label
		{
			Text = "Target:",
			AutoSize = true,
			Location = new Point(14, 252),
			Anchor = (AnchorStyles.Bottom | AnchorStyles.Left)
		});
		txtMoveTarget = new TextBox
		{
			Location = new Point(76, 248),
			Size = new Size(90, 24),
			Text = "0",
			Anchor = (AnchorStyles.Bottom | AnchorStyles.Left)
		};
		groupBox3.Controls.Add(txtMoveTarget);
		groupBox3.Controls.Add(new Label
		{
			Text = "Vel:",
			AutoSize = true,
			Location = new Point(180, 252),
			Anchor = (AnchorStyles.Bottom | AnchorStyles.Left)
		});
		txtMoveVel = new TextBox
		{
			Location = new Point(220, 248),
			Size = new Size(80, 24),
			Text = "1",
			Anchor = (AnchorStyles.Bottom | AnchorStyles.Left)
		};
		groupBox3.Controls.Add(txtMoveVel);
		groupBox3.Controls.Add(new Label
		{
			Text = "Acc:",
			AutoSize = true,
			Location = new Point(314, 252),
			Anchor = (AnchorStyles.Bottom | AnchorStyles.Left)
		});
		txtMoveAcc = new TextBox
		{
			Location = new Point(358, 248),
			Size = new Size(80, 24),
			Text = "10",
			Anchor = (AnchorStyles.Bottom | AnchorStyles.Left)
		};
		groupBox3.Controls.Add(txtMoveAcc);
		groupBox3.Controls.Add(new Label
		{
			Text = "Dec:",
			AutoSize = true,
			Location = new Point(14, 286),
			Anchor = (AnchorStyles.Bottom | AnchorStyles.Left)
		});
		txtMoveDec = new TextBox
		{
			Location = new Point(76, 282),
			Size = new Size(90, 24),
			Text = "10",
			Anchor = (AnchorStyles.Bottom | AnchorStyles.Left)
		};
		groupBox3.Controls.Add(txtMoveDec);
		btnMoveAdd = new Button
		{
			Text = "Add axis",
			Location = new Point(180, 280),
			Size = new Size(94, 30),
			Anchor = (AnchorStyles.Bottom | AnchorStyles.Left)
		};
		btnMoveAdd.Click += btnMoveAdd_Click;
		groupBox3.Controls.Add(btnMoveAdd);
		btnMoveUpdate = new Button
		{
			Text = "Update",
			Location = new Point(282, 280),
			Size = new Size(84, 30),
			Anchor = (AnchorStyles.Bottom | AnchorStyles.Left)
		};
		btnMoveUpdate.Click += btnMoveUpdate_Click;
		groupBox3.Controls.Add(btnMoveUpdate);
		btnMoveRemove = new Button
		{
			Text = "Remove",
			Location = new Point(374, 280),
			Size = new Size(90, 30),
			Anchor = (AnchorStyles.Bottom | AnchorStyles.Left)
		};
		btnMoveRemove.Click += btnMoveRemove_Click;
		groupBox3.Controls.Add(btnMoveRemove);
		groupBox3.Controls.Add(new Label
		{
			Text = "Units follow each axis' PPU — mm, mm/s, mm/s² once calibrated.\r\nSlave must match the number used on the SDO tab under SETTING.",
			AutoSize = false,
			Location = new Point(14, 320),
			Size = new Size(460, 42),
			ForeColor = SystemColors.GrayText,
			Anchor = (AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right)
		});
		pageEdit.Controls.Add(groupBox);
		pageEdit.Controls.Add(groupBox2);
		pageEdit.Controls.Add(groupBox3);
	}
}
