namespace 高速二维位置比较
{
    partial class Form1
    {
        /// <summary>
        /// 必需的设计器变量。
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// 清理所有正在使用的资源。
        /// </summary>
        /// <param name="disposing">如果应释放托管资源，为 true；否则为 false。</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows 窗体设计器生成的代码

        /// <summary>
        /// 设计器支持所需的方法 - 不要
        /// 使用代码编辑器修改此方法的内容。
        /// </summary>
        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            this.groupBox4 = new System.Windows.Forms.GroupBox();
            this.textBox_StateMachineZ = new System.Windows.Forms.TextBox();
            this.textBox_StateMachineY = new System.Windows.Forms.TextBox();
            this.label30 = new System.Windows.Forms.Label();
            this.textBox_StateMachineX = new System.Windows.Forms.TextBox();
            this.tb_CompareStatus = new System.Windows.Forms.TextBox();
            this.tb_RemainCompare = new System.Windows.Forms.TextBox();
            this.tb_CurCompared = new System.Windows.Forms.TextBox();
            this.tb_CurCompareIndex = new System.Windows.Forms.TextBox();
            this.tb_RunState_X = new System.Windows.Forms.TextBox();
            this.tb_RunState_Z = new System.Windows.Forms.TextBox();
            this.label10 = new System.Windows.Forms.Label();
            this.label9 = new System.Windows.Forms.Label();
            this.tb_RunState_Y = new System.Windows.Forms.TextBox();
            this.label8 = new System.Windows.Forms.Label();
            this.label7 = new System.Windows.Forms.Label();
            this.label14 = new System.Windows.Forms.Label();
            this.label6 = new System.Windows.Forms.Label();
            this.label5 = new System.Windows.Forms.Label();
            this.tb_CurrentVel_Z = new System.Windows.Forms.TextBox();
            this.tb_CurrentPos_Z = new System.Windows.Forms.TextBox();
            this.label4 = new System.Windows.Forms.Label();
            this.tb_CurrentVel_Y = new System.Windows.Forms.TextBox();
            this.tb_CurrentPos_Y = new System.Windows.Forms.TextBox();
            this.label3 = new System.Windows.Forms.Label();
            this.tb_CurrentVel_X = new System.Windows.Forms.TextBox();
            this.tb_CurrentPos_X = new System.Windows.Forms.TextBox();
            this.label2 = new System.Windows.Forms.Label();
            this.groupBox2 = new System.Windows.Forms.GroupBox();
            this.btn_Compareenanble = new System.Windows.Forms.Button();
            this.btn_Comparestop = new System.Windows.Forms.Button();
            this.btn_Setcompareconfig = new System.Windows.Forms.Button();
            this.btn_Comaddpoint = new System.Windows.Forms.Button();
            this.btn_Forceoutputcancle = new System.Windows.Forms.Button();
            this.btn_Comclearpoint = new System.Windows.Forms.Button();
            this.btn_Forceoutput = new System.Windows.Forms.Button();
            this.btn_Exit = new System.Windows.Forms.Button();
            this.btn_Stop = new System.Windows.Forms.Button();
            this.btn_Clearpos = new System.Windows.Forms.Button();
            this.start = new System.Windows.Forms.Button();
            this.posdata = new System.Windows.Forms.DataGridView();
            this.timer1 = new System.Windows.Forms.Timer(this.components);
            this.groupBox3 = new System.Windows.Forms.GroupBox();
            this.richTextBox_Message = new System.Windows.Forms.RichTextBox();
            this.label32 = new System.Windows.Forms.Label();
            this.button_SoftwareReset = new System.Windows.Forms.Button();
            this.textBox_EthercatState = new System.Windows.Forms.TextBox();
            this.button_HardwareReset = new System.Windows.Forms.Button();
            this.groupBox4.SuspendLayout();
            this.groupBox2.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.posdata)).BeginInit();
            this.groupBox3.SuspendLayout();
            this.SuspendLayout();
            // 
            // groupBox4
            // 
            this.groupBox4.Controls.Add(this.textBox_StateMachineZ);
            this.groupBox4.Controls.Add(this.textBox_StateMachineY);
            this.groupBox4.Controls.Add(this.label30);
            this.groupBox4.Controls.Add(this.textBox_StateMachineX);
            this.groupBox4.Controls.Add(this.tb_CompareStatus);
            this.groupBox4.Controls.Add(this.tb_RemainCompare);
            this.groupBox4.Controls.Add(this.tb_CurCompared);
            this.groupBox4.Controls.Add(this.tb_CurCompareIndex);
            this.groupBox4.Controls.Add(this.tb_RunState_X);
            this.groupBox4.Controls.Add(this.tb_RunState_Z);
            this.groupBox4.Controls.Add(this.label10);
            this.groupBox4.Controls.Add(this.label9);
            this.groupBox4.Controls.Add(this.tb_RunState_Y);
            this.groupBox4.Controls.Add(this.label8);
            this.groupBox4.Controls.Add(this.label7);
            this.groupBox4.Controls.Add(this.label14);
            this.groupBox4.Controls.Add(this.label6);
            this.groupBox4.Controls.Add(this.label5);
            this.groupBox4.Controls.Add(this.tb_CurrentVel_Z);
            this.groupBox4.Controls.Add(this.tb_CurrentPos_Z);
            this.groupBox4.Controls.Add(this.label4);
            this.groupBox4.Controls.Add(this.tb_CurrentVel_Y);
            this.groupBox4.Controls.Add(this.tb_CurrentPos_Y);
            this.groupBox4.Controls.Add(this.label3);
            this.groupBox4.Controls.Add(this.tb_CurrentVel_X);
            this.groupBox4.Controls.Add(this.tb_CurrentPos_X);
            this.groupBox4.Controls.Add(this.label2);
            this.groupBox4.Location = new System.Drawing.Point(12, 12);
            this.groupBox4.Name = "groupBox4";
            this.groupBox4.Size = new System.Drawing.Size(611, 157);
            this.groupBox4.TabIndex = 75;
            this.groupBox4.TabStop = false;
            this.groupBox4.Text = "信息显示";
            // 
            // textBox_StateMachineZ
            // 
            this.textBox_StateMachineZ.Location = new System.Drawing.Point(292, 106);
            this.textBox_StateMachineZ.Name = "textBox_StateMachineZ";
            this.textBox_StateMachineZ.ReadOnly = true;
            this.textBox_StateMachineZ.Size = new System.Drawing.Size(121, 21);
            this.textBox_StateMachineZ.TabIndex = 38;
            // 
            // textBox_StateMachineY
            // 
            this.textBox_StateMachineY.Location = new System.Drawing.Point(292, 80);
            this.textBox_StateMachineY.Name = "textBox_StateMachineY";
            this.textBox_StateMachineY.ReadOnly = true;
            this.textBox_StateMachineY.Size = new System.Drawing.Size(121, 21);
            this.textBox_StateMachineY.TabIndex = 37;
            // 
            // label30
            // 
            this.label30.AutoSize = true;
            this.label30.Location = new System.Drawing.Point(324, 32);
            this.label30.Name = "label30";
            this.label30.Size = new System.Drawing.Size(53, 12);
            this.label30.TabIndex = 36;
            this.label30.Text = "轴状态机";
            // 
            // textBox_StateMachineX
            // 
            this.textBox_StateMachineX.Location = new System.Drawing.Point(292, 52);
            this.textBox_StateMachineX.Name = "textBox_StateMachineX";
            this.textBox_StateMachineX.ReadOnly = true;
            this.textBox_StateMachineX.Size = new System.Drawing.Size(121, 21);
            this.textBox_StateMachineX.TabIndex = 35;
            // 
            // tb_CompareStatus
            // 
            this.tb_CompareStatus.Location = new System.Drawing.Point(514, 110);
            this.tb_CompareStatus.Name = "tb_CompareStatus";
            this.tb_CompareStatus.ReadOnly = true;
            this.tb_CompareStatus.Size = new System.Drawing.Size(66, 21);
            this.tb_CompareStatus.TabIndex = 32;
            // 
            // tb_RemainCompare
            // 
            this.tb_RemainCompare.Location = new System.Drawing.Point(514, 85);
            this.tb_RemainCompare.Name = "tb_RemainCompare";
            this.tb_RemainCompare.ReadOnly = true;
            this.tb_RemainCompare.Size = new System.Drawing.Size(66, 21);
            this.tb_RemainCompare.TabIndex = 32;
            // 
            // tb_CurCompared
            // 
            this.tb_CurCompared.Location = new System.Drawing.Point(514, 58);
            this.tb_CurCompared.Name = "tb_CurCompared";
            this.tb_CurCompared.ReadOnly = true;
            this.tb_CurCompared.Size = new System.Drawing.Size(66, 21);
            this.tb_CurCompared.TabIndex = 32;
            // 
            // tb_CurCompareIndex
            // 
            this.tb_CurCompareIndex.Location = new System.Drawing.Point(514, 28);
            this.tb_CurCompareIndex.Name = "tb_CurCompareIndex";
            this.tb_CurCompareIndex.ReadOnly = true;
            this.tb_CurCompareIndex.Size = new System.Drawing.Size(66, 21);
            this.tb_CurCompareIndex.TabIndex = 32;
            // 
            // tb_RunState_X
            // 
            this.tb_RunState_X.Location = new System.Drawing.Point(220, 52);
            this.tb_RunState_X.Name = "tb_RunState_X";
            this.tb_RunState_X.ReadOnly = true;
            this.tb_RunState_X.Size = new System.Drawing.Size(66, 21);
            this.tb_RunState_X.TabIndex = 32;
            // 
            // tb_RunState_Z
            // 
            this.tb_RunState_Z.Location = new System.Drawing.Point(220, 106);
            this.tb_RunState_Z.Name = "tb_RunState_Z";
            this.tb_RunState_Z.ReadOnly = true;
            this.tb_RunState_Z.Size = new System.Drawing.Size(66, 21);
            this.tb_RunState_Z.TabIndex = 30;
            // 
            // label10
            // 
            this.label10.AutoSize = true;
            this.label10.Location = new System.Drawing.Point(442, 113);
            this.label10.Name = "label10";
            this.label10.Size = new System.Drawing.Size(71, 12);
            this.label10.TabIndex = 31;
            this.label10.Text = "比较器状态:";
            // 
            // label9
            // 
            this.label9.AutoSize = true;
            this.label9.Location = new System.Drawing.Point(430, 88);
            this.label9.Name = "label9";
            this.label9.Size = new System.Drawing.Size(83, 12);
            this.label9.TabIndex = 31;
            this.label9.Text = "剩余比较点数:";
            // 
            // tb_RunState_Y
            // 
            this.tb_RunState_Y.Location = new System.Drawing.Point(220, 80);
            this.tb_RunState_Y.Name = "tb_RunState_Y";
            this.tb_RunState_Y.ReadOnly = true;
            this.tb_RunState_Y.Size = new System.Drawing.Size(66, 21);
            this.tb_RunState_Y.TabIndex = 30;
            // 
            // label8
            // 
            this.label8.AutoSize = true;
            this.label8.Location = new System.Drawing.Point(442, 61);
            this.label8.Name = "label8";
            this.label8.Size = new System.Drawing.Size(71, 12);
            this.label8.TabIndex = 31;
            this.label8.Text = "已比较点数:";
            // 
            // label7
            // 
            this.label7.AutoSize = true;
            this.label7.Location = new System.Drawing.Point(430, 33);
            this.label7.Name = "label7";
            this.label7.Size = new System.Drawing.Size(83, 12);
            this.label7.TabIndex = 31;
            this.label7.Text = "当前比较位置:";
            // 
            // label14
            // 
            this.label14.AutoSize = true;
            this.label14.Location = new System.Drawing.Point(227, 32);
            this.label14.Name = "label14";
            this.label14.Size = new System.Drawing.Size(53, 12);
            this.label14.TabIndex = 31;
            this.label14.Text = "运动状态";
            // 
            // label6
            // 
            this.label6.AutoSize = true;
            this.label6.Location = new System.Drawing.Point(139, 32);
            this.label6.Name = "label6";
            this.label6.Size = new System.Drawing.Size(53, 12);
            this.label6.TabIndex = 20;
            this.label6.Text = "当前位置";
            // 
            // label5
            // 
            this.label5.AutoSize = true;
            this.label5.Location = new System.Drawing.Point(57, 31);
            this.label5.Name = "label5";
            this.label5.Size = new System.Drawing.Size(53, 12);
            this.label5.TabIndex = 19;
            this.label5.Text = "当前速度";
            // 
            // tb_CurrentVel_Z
            // 
            this.tb_CurrentVel_Z.Location = new System.Drawing.Point(139, 106);
            this.tb_CurrentVel_Z.Name = "tb_CurrentVel_Z";
            this.tb_CurrentVel_Z.Size = new System.Drawing.Size(72, 21);
            this.tb_CurrentVel_Z.TabIndex = 18;
            // 
            // tb_CurrentPos_Z
            // 
            this.tb_CurrentPos_Z.Location = new System.Drawing.Point(57, 106);
            this.tb_CurrentPos_Z.Name = "tb_CurrentPos_Z";
            this.tb_CurrentPos_Z.Size = new System.Drawing.Size(76, 21);
            this.tb_CurrentPos_Z.TabIndex = 17;
            // 
            // label4
            // 
            this.label4.AutoSize = true;
            this.label4.Location = new System.Drawing.Point(18, 109);
            this.label4.Name = "label4";
            this.label4.Size = new System.Drawing.Size(35, 12);
            this.label4.TabIndex = 16;
            this.label4.Text = "Z轴：";
            // 
            // tb_CurrentVel_Y
            // 
            this.tb_CurrentVel_Y.Location = new System.Drawing.Point(139, 79);
            this.tb_CurrentVel_Y.Name = "tb_CurrentVel_Y";
            this.tb_CurrentVel_Y.Size = new System.Drawing.Size(72, 21);
            this.tb_CurrentVel_Y.TabIndex = 15;
            // 
            // tb_CurrentPos_Y
            // 
            this.tb_CurrentPos_Y.Location = new System.Drawing.Point(57, 79);
            this.tb_CurrentPos_Y.Name = "tb_CurrentPos_Y";
            this.tb_CurrentPos_Y.Size = new System.Drawing.Size(76, 21);
            this.tb_CurrentPos_Y.TabIndex = 14;
            // 
            // label3
            // 
            this.label3.AutoSize = true;
            this.label3.Location = new System.Drawing.Point(18, 82);
            this.label3.Name = "label3";
            this.label3.Size = new System.Drawing.Size(35, 12);
            this.label3.TabIndex = 13;
            this.label3.Text = "Y轴：";
            // 
            // tb_CurrentVel_X
            // 
            this.tb_CurrentVel_X.Location = new System.Drawing.Point(139, 52);
            this.tb_CurrentVel_X.Name = "tb_CurrentVel_X";
            this.tb_CurrentVel_X.Size = new System.Drawing.Size(72, 21);
            this.tb_CurrentVel_X.TabIndex = 12;
            // 
            // tb_CurrentPos_X
            // 
            this.tb_CurrentPos_X.Location = new System.Drawing.Point(57, 52);
            this.tb_CurrentPos_X.Name = "tb_CurrentPos_X";
            this.tb_CurrentPos_X.Size = new System.Drawing.Size(76, 21);
            this.tb_CurrentPos_X.TabIndex = 11;
            // 
            // label2
            // 
            this.label2.AutoSize = true;
            this.label2.Location = new System.Drawing.Point(18, 55);
            this.label2.Name = "label2";
            this.label2.Size = new System.Drawing.Size(35, 12);
            this.label2.TabIndex = 8;
            this.label2.Text = "X轴：";
            // 
            // groupBox2
            // 
            this.groupBox2.Controls.Add(this.btn_Compareenanble);
            this.groupBox2.Controls.Add(this.btn_Comparestop);
            this.groupBox2.Controls.Add(this.btn_Setcompareconfig);
            this.groupBox2.Controls.Add(this.btn_Comaddpoint);
            this.groupBox2.Controls.Add(this.btn_Forceoutputcancle);
            this.groupBox2.Controls.Add(this.btn_Comclearpoint);
            this.groupBox2.Controls.Add(this.btn_Forceoutput);
            this.groupBox2.Location = new System.Drawing.Point(12, 189);
            this.groupBox2.Name = "groupBox2";
            this.groupBox2.Size = new System.Drawing.Size(237, 210);
            this.groupBox2.TabIndex = 91;
            this.groupBox2.TabStop = false;
            this.groupBox2.Text = "高速位置比较";
            // 
            // btn_Compareenanble
            // 
            this.btn_Compareenanble.Location = new System.Drawing.Point(17, 34);
            this.btn_Compareenanble.Name = "btn_Compareenanble";
            this.btn_Compareenanble.Size = new System.Drawing.Size(98, 33);
            this.btn_Compareenanble.TabIndex = 75;
            this.btn_Compareenanble.Text = "比较器使能";
            this.btn_Compareenanble.UseVisualStyleBackColor = true;
            this.btn_Compareenanble.Click += new System.EventHandler(this.btn_Compareenanble_Click);
            // 
            // btn_Comparestop
            // 
            this.btn_Comparestop.Location = new System.Drawing.Point(121, 34);
            this.btn_Comparestop.Name = "btn_Comparestop";
            this.btn_Comparestop.Size = new System.Drawing.Size(92, 33);
            this.btn_Comparestop.TabIndex = 76;
            this.btn_Comparestop.Text = "比较器禁止";
            this.btn_Comparestop.UseVisualStyleBackColor = true;
            this.btn_Comparestop.Click += new System.EventHandler(this.btn_Comparestop_Click);
            // 
            // btn_Setcompareconfig
            // 
            this.btn_Setcompareconfig.Location = new System.Drawing.Point(60, 156);
            this.btn_Setcompareconfig.Name = "btn_Setcompareconfig";
            this.btn_Setcompareconfig.Size = new System.Drawing.Size(100, 32);
            this.btn_Setcompareconfig.TabIndex = 77;
            this.btn_Setcompareconfig.Text = "配置比较器";
            this.btn_Setcompareconfig.UseVisualStyleBackColor = true;
            this.btn_Setcompareconfig.Click += new System.EventHandler(this.btn_Setcompareconfig_Click);
            // 
            // btn_Comaddpoint
            // 
            this.btn_Comaddpoint.Location = new System.Drawing.Point(16, 115);
            this.btn_Comaddpoint.Name = "btn_Comaddpoint";
            this.btn_Comaddpoint.Size = new System.Drawing.Size(98, 33);
            this.btn_Comaddpoint.TabIndex = 78;
            this.btn_Comaddpoint.Text = "添加比较点";
            this.btn_Comaddpoint.UseVisualStyleBackColor = true;
            this.btn_Comaddpoint.Click += new System.EventHandler(this.btn_Comaddpoint_Click);
            // 
            // btn_Forceoutputcancle
            // 
            this.btn_Forceoutputcancle.Location = new System.Drawing.Point(120, 74);
            this.btn_Forceoutputcancle.Name = "btn_Forceoutputcancle";
            this.btn_Forceoutputcancle.Size = new System.Drawing.Size(92, 33);
            this.btn_Forceoutputcancle.TabIndex = 86;
            this.btn_Forceoutputcancle.Text = "强制比较禁止";
            this.btn_Forceoutputcancle.UseVisualStyleBackColor = true;
            this.btn_Forceoutputcancle.Click += new System.EventHandler(this.btn_Forceoutputcancle_Click);
            // 
            // btn_Comclearpoint
            // 
            this.btn_Comclearpoint.Location = new System.Drawing.Point(120, 115);
            this.btn_Comclearpoint.Name = "btn_Comclearpoint";
            this.btn_Comclearpoint.Size = new System.Drawing.Size(92, 33);
            this.btn_Comclearpoint.TabIndex = 79;
            this.btn_Comclearpoint.Text = "清除比较点";
            this.btn_Comclearpoint.UseVisualStyleBackColor = true;
            this.btn_Comclearpoint.Click += new System.EventHandler(this.btn_Comclearpoint_Click);
            // 
            // btn_Forceoutput
            // 
            this.btn_Forceoutput.Location = new System.Drawing.Point(16, 73);
            this.btn_Forceoutput.Name = "btn_Forceoutput";
            this.btn_Forceoutput.Size = new System.Drawing.Size(98, 33);
            this.btn_Forceoutput.TabIndex = 85;
            this.btn_Forceoutput.Text = "强制比较输出";
            this.btn_Forceoutput.UseVisualStyleBackColor = true;
            this.btn_Forceoutput.Click += new System.EventHandler(this.btn_Forceoutput_Click);
            // 
            // btn_Exit
            // 
            this.btn_Exit.Location = new System.Drawing.Point(380, 279);
            this.btn_Exit.Name = "btn_Exit";
            this.btn_Exit.Size = new System.Drawing.Size(77, 37);
            this.btn_Exit.TabIndex = 96;
            this.btn_Exit.Text = "退出程序";
            this.btn_Exit.UseVisualStyleBackColor = true;
            this.btn_Exit.Click += new System.EventHandler(this.btn_Exit_Click);
            // 
            // btn_Stop
            // 
            this.btn_Stop.Location = new System.Drawing.Point(380, 223);
            this.btn_Stop.Name = "btn_Stop";
            this.btn_Stop.Size = new System.Drawing.Size(77, 38);
            this.btn_Stop.TabIndex = 95;
            this.btn_Stop.Text = "停止";
            this.btn_Stop.UseVisualStyleBackColor = true;
            this.btn_Stop.Click += new System.EventHandler(this.btn_Stop_Click);
            // 
            // btn_Clearpos
            // 
            this.btn_Clearpos.Location = new System.Drawing.Point(271, 278);
            this.btn_Clearpos.Name = "btn_Clearpos";
            this.btn_Clearpos.Size = new System.Drawing.Size(77, 38);
            this.btn_Clearpos.TabIndex = 94;
            this.btn_Clearpos.Text = "指令清零";
            this.btn_Clearpos.UseVisualStyleBackColor = true;
            this.btn_Clearpos.Click += new System.EventHandler(this.btn_Clearpos_Click);
            // 
            // start
            // 
            this.start.Location = new System.Drawing.Point(271, 223);
            this.start.Name = "start";
            this.start.Size = new System.Drawing.Size(77, 38);
            this.start.TabIndex = 93;
            this.start.Text = "启动";
            this.start.UseVisualStyleBackColor = true;
            this.start.Click += new System.EventHandler(this.start_Click);
            // 
            // posdata
            // 
            this.posdata.ColumnHeadersHeightSizeMode = System.Windows.Forms.DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            this.posdata.Location = new System.Drawing.Point(509, 179);
            this.posdata.Name = "posdata";
            this.posdata.RowTemplate.Height = 23;
            this.posdata.Size = new System.Drawing.Size(344, 220);
            this.posdata.TabIndex = 97;
            // 
            // timer1
            // 
            this.timer1.Tick += new System.EventHandler(this.timer1_Tick);
            // 
            // groupBox3
            // 
            this.groupBox3.Controls.Add(this.richTextBox_Message);
            this.groupBox3.Controls.Add(this.label32);
            this.groupBox3.Controls.Add(this.button_SoftwareReset);
            this.groupBox3.Controls.Add(this.textBox_EthercatState);
            this.groupBox3.Controls.Add(this.button_HardwareReset);
            this.groupBox3.Location = new System.Drawing.Point(629, 12);
            this.groupBox3.Name = "groupBox3";
            this.groupBox3.Size = new System.Drawing.Size(223, 157);
            this.groupBox3.TabIndex = 98;
            this.groupBox3.TabStop = false;
            this.groupBox3.Text = "复位及总线操作";
            // 
            // richTextBox_Message
            // 
            this.richTextBox_Message.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(224)))), ((int)(((byte)(224)))), ((int)(((byte)(224)))));
            this.richTextBox_Message.Location = new System.Drawing.Point(13, 23);
            this.richTextBox_Message.Name = "richTextBox_Message";
            this.richTextBox_Message.ReadOnly = true;
            this.richTextBox_Message.Size = new System.Drawing.Size(192, 53);
            this.richTextBox_Message.TabIndex = 24;
            this.richTextBox_Message.Text = "";
            // 
            // label32
            // 
            this.label32.AutoSize = true;
            this.label32.Location = new System.Drawing.Point(17, 89);
            this.label32.Name = "label32";
            this.label32.Size = new System.Drawing.Size(59, 12);
            this.label32.TabIndex = 20;
            this.label32.Text = "总线状态:";
            // 
            // button_SoftwareReset
            // 
            this.button_SoftwareReset.Location = new System.Drawing.Point(129, 111);
            this.button_SoftwareReset.Name = "button_SoftwareReset";
            this.button_SoftwareReset.Size = new System.Drawing.Size(75, 30);
            this.button_SoftwareReset.TabIndex = 23;
            this.button_SoftwareReset.Text = "软件复位";
            this.button_SoftwareReset.UseVisualStyleBackColor = true;
            this.button_SoftwareReset.Click += new System.EventHandler(this.button_SoftwareReset_Click);
            // 
            // textBox_EthercatState
            // 
            this.textBox_EthercatState.Location = new System.Drawing.Point(82, 84);
            this.textBox_EthercatState.Name = "textBox_EthercatState";
            this.textBox_EthercatState.ReadOnly = true;
            this.textBox_EthercatState.Size = new System.Drawing.Size(121, 21);
            this.textBox_EthercatState.TabIndex = 21;
            // 
            // button_HardwareReset
            // 
            this.button_HardwareReset.Location = new System.Drawing.Point(20, 111);
            this.button_HardwareReset.Name = "button_HardwareReset";
            this.button_HardwareReset.Size = new System.Drawing.Size(75, 30);
            this.button_HardwareReset.TabIndex = 22;
            this.button_HardwareReset.Text = "硬件复位";
            this.button_HardwareReset.UseVisualStyleBackColor = true;
            this.button_HardwareReset.Click += new System.EventHandler(this.button_HardwareReset_Click);
            // 
            // Form1
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 12F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(891, 410);
            this.Controls.Add(this.groupBox3);
            this.Controls.Add(this.posdata);
            this.Controls.Add(this.btn_Exit);
            this.Controls.Add(this.btn_Stop);
            this.Controls.Add(this.btn_Clearpos);
            this.Controls.Add(this.start);
            this.Controls.Add(this.groupBox2);
            this.Controls.Add(this.groupBox4);
            this.Name = "Form1";
            this.Text = "高速二维位置比较";
            this.Load += new System.EventHandler(this.Form1_Load);
            this.groupBox4.ResumeLayout(false);
            this.groupBox4.PerformLayout();
            this.groupBox2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.posdata)).EndInit();
            this.groupBox3.ResumeLayout(false);
            this.groupBox3.PerformLayout();
            this.ResumeLayout(false);

        }

        #endregion

        private System.Windows.Forms.GroupBox groupBox4;
        private System.Windows.Forms.TextBox tb_CompareStatus;
        private System.Windows.Forms.TextBox tb_RemainCompare;
        private System.Windows.Forms.TextBox tb_CurCompared;
        private System.Windows.Forms.TextBox tb_CurCompareIndex;
        private System.Windows.Forms.TextBox tb_RunState_X;
        private System.Windows.Forms.TextBox tb_RunState_Z;
        private System.Windows.Forms.Label label10;
        private System.Windows.Forms.Label label9;
        private System.Windows.Forms.TextBox tb_RunState_Y;
        private System.Windows.Forms.Label label8;
        private System.Windows.Forms.Label label7;
        private System.Windows.Forms.Label label14;
        private System.Windows.Forms.Label label6;
        private System.Windows.Forms.Label label5;
        private System.Windows.Forms.TextBox tb_CurrentVel_Z;
        private System.Windows.Forms.TextBox tb_CurrentPos_Z;
        private System.Windows.Forms.Label label4;
        private System.Windows.Forms.TextBox tb_CurrentVel_Y;
        private System.Windows.Forms.TextBox tb_CurrentPos_Y;
        private System.Windows.Forms.Label label3;
        private System.Windows.Forms.TextBox tb_CurrentVel_X;
        private System.Windows.Forms.TextBox tb_CurrentPos_X;
        private System.Windows.Forms.Label label2;
        private System.Windows.Forms.GroupBox groupBox2;
        private System.Windows.Forms.Button btn_Compareenanble;
        private System.Windows.Forms.Button btn_Comparestop;
        private System.Windows.Forms.Button btn_Setcompareconfig;
        private System.Windows.Forms.Button btn_Comaddpoint;
        private System.Windows.Forms.Button btn_Forceoutputcancle;
        private System.Windows.Forms.Button btn_Comclearpoint;
        private System.Windows.Forms.Button btn_Forceoutput;
        private System.Windows.Forms.Button btn_Exit;
        private System.Windows.Forms.Button btn_Stop;
        private System.Windows.Forms.Button btn_Clearpos;
        private System.Windows.Forms.Button start;
        private System.Windows.Forms.DataGridView posdata;
        private System.Windows.Forms.Timer timer1;
        private System.Windows.Forms.TextBox textBox_StateMachineZ;
        private System.Windows.Forms.TextBox textBox_StateMachineY;
        private System.Windows.Forms.Label label30;
        private System.Windows.Forms.TextBox textBox_StateMachineX;
        private System.Windows.Forms.GroupBox groupBox3;
        private System.Windows.Forms.RichTextBox richTextBox_Message;
        private System.Windows.Forms.Label label32;
        private System.Windows.Forms.Button button_SoftwareReset;
        private System.Windows.Forms.TextBox textBox_EthercatState;
        private System.Windows.Forms.Button button_HardwareReset;
    }
}

