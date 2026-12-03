namespace DA跟随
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
            this.label8 = new System.Windows.Forms.Label();
            this.numericUpDown_Speed = new System.Windows.Forms.NumericUpDown();
            this.numericUpDown_AccTime = new System.Windows.Forms.NumericUpDown();
            this.label11 = new System.Windows.Forms.Label();
            this.label12 = new System.Windows.Forms.Label();
            this.label14 = new System.Windows.Forms.Label();
            this.textBox_AccV = new System.Windows.Forms.TextBox();
            this.button_ForceV = new System.Windows.Forms.Button();
            this.button_StopList = new System.Windows.Forms.Button();
            this.button_StartList = new System.Windows.Forms.Button();
            this.button_HoldList = new System.Windows.Forms.Button();
            this.button_ClearPos = new System.Windows.Forms.Button();
            this.timer1 = new System.Windows.Forms.Timer(this.components);
            this.groupBox1 = new System.Windows.Forms.GroupBox();
            this.label10 = new System.Windows.Forms.Label();
            this.label20 = new System.Windows.Forms.Label();
            this.label16 = new System.Windows.Forms.Label();
            this.numericUpDown_DecTime = new System.Windows.Forms.NumericUpDown();
            this.label18 = new System.Windows.Forms.Label();
            this.label17 = new System.Windows.Forms.Label();
            this.label9 = new System.Windows.Forms.Label();
            this.textBox_MaxV = new System.Windows.Forms.TextBox();
            this.label15 = new System.Windows.Forms.Label();
            this.label13 = new System.Windows.Forms.Label();
            this.textBox_DecV = new System.Windows.Forms.TextBox();
            this.button_Exit = new System.Windows.Forms.Button();
            this.groupBox3 = new System.Windows.Forms.GroupBox();
            this.pictureBox2 = new System.Windows.Forms.PictureBox();
            this.groupBox4 = new System.Windows.Forms.GroupBox();
            this.textBox_DAValue = new System.Windows.Forms.TextBox();
            this.label22 = new System.Windows.Forms.Label();
            this.label1 = new System.Windows.Forms.Label();
            this.textBox_EncPosZ = new System.Windows.Forms.TextBox();
            this.textBox_CoordMask = new System.Windows.Forms.TextBox();
            this.textBox_CoordStatus = new System.Windows.Forms.TextBox();
            this.label21 = new System.Windows.Forms.Label();
            this.textBox_EncPosY = new System.Windows.Forms.TextBox();
            this.label23 = new System.Windows.Forms.Label();
            this.textBox_EncPosX = new System.Windows.Forms.TextBox();
            this.label6 = new System.Windows.Forms.Label();
            this.label5 = new System.Windows.Forms.Label();
            this.label19 = new System.Windows.Forms.Label();
            this.textBox_CoordRemain = new System.Windows.Forms.TextBox();
            this.textBox_SpeedZ = new System.Windows.Forms.TextBox();
            this.label7 = new System.Windows.Forms.Label();
            this.textBox_PosZ = new System.Windows.Forms.TextBox();
            this.label4 = new System.Windows.Forms.Label();
            this.textBox_SpeedY = new System.Windows.Forms.TextBox();
            this.textBox_PosY = new System.Windows.Forms.TextBox();
            this.label3 = new System.Windows.Forms.Label();
            this.textBox_SpeedX = new System.Windows.Forms.TextBox();
            this.textBox_PosX = new System.Windows.Forms.TextBox();
            this.label2 = new System.Windows.Forms.Label();
            this.groupBox2 = new System.Windows.Forms.GroupBox();
            this.pictureBox1 = new System.Windows.Forms.PictureBox();
            this.textBox_StateMachineZ = new System.Windows.Forms.TextBox();
            this.textBox_StateMachineY = new System.Windows.Forms.TextBox();
            this.label30 = new System.Windows.Forms.Label();
            this.textBox_StateMachineX = new System.Windows.Forms.TextBox();
            this.groupBox5 = new System.Windows.Forms.GroupBox();
            this.richTextBox_Message = new System.Windows.Forms.RichTextBox();
            this.label32 = new System.Windows.Forms.Label();
            this.button_SoftwareReset = new System.Windows.Forms.Button();
            this.textBox_EthercatState = new System.Windows.Forms.TextBox();
            this.button_HardwareReset = new System.Windows.Forms.Button();
            ((System.ComponentModel.ISupportInitialize)(this.numericUpDown_Speed)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.numericUpDown_AccTime)).BeginInit();
            this.groupBox1.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numericUpDown_DecTime)).BeginInit();
            this.groupBox3.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.pictureBox2)).BeginInit();
            this.groupBox4.SuspendLayout();
            this.groupBox2.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.pictureBox1)).BeginInit();
            this.groupBox5.SuspendLayout();
            this.SuspendLayout();
            // 
            // label8
            // 
            this.label8.AutoSize = true;
            this.label8.Location = new System.Drawing.Point(122, 19);
            this.label8.Name = "label8";
            this.label8.Size = new System.Drawing.Size(65, 12);
            this.label8.TabIndex = 123;
            this.label8.Text = "最大速度：";
            // 
            // numericUpDown_Speed
            // 
            this.numericUpDown_Speed.Location = new System.Drawing.Point(189, 14);
            this.numericUpDown_Speed.Maximum = new decimal(new int[] {
            10000000,
            0,
            0,
            0});
            this.numericUpDown_Speed.Name = "numericUpDown_Speed";
            this.numericUpDown_Speed.Size = new System.Drawing.Size(55, 21);
            this.numericUpDown_Speed.TabIndex = 124;
            this.numericUpDown_Speed.Value = new decimal(new int[] {
            2000,
            0,
            0,
            0});
            // 
            // numericUpDown_AccTime
            // 
            this.numericUpDown_AccTime.DecimalPlaces = 3;
            this.numericUpDown_AccTime.Location = new System.Drawing.Point(186, 41);
            this.numericUpDown_AccTime.Maximum = new decimal(new int[] {
            1316134912,
            2328,
            0,
            0});
            this.numericUpDown_AccTime.Name = "numericUpDown_AccTime";
            this.numericUpDown_AccTime.Size = new System.Drawing.Size(58, 21);
            this.numericUpDown_AccTime.TabIndex = 126;
            this.numericUpDown_AccTime.Value = new decimal(new int[] {
            1,
            0,
            0,
            65536});
            // 
            // label11
            // 
            this.label11.AutoSize = true;
            this.label11.Location = new System.Drawing.Point(112, 105);
            this.label11.Name = "label11";
            this.label11.Size = new System.Drawing.Size(65, 12);
            this.label11.TabIndex = 127;
            this.label11.Text = "最大电压：";
            // 
            // label12
            // 
            this.label12.AutoSize = true;
            this.label12.Location = new System.Drawing.Point(58, 132);
            this.label12.Name = "label12";
            this.label12.Size = new System.Drawing.Size(125, 12);
            this.label12.TabIndex = 128;
            this.label12.Text = "加速段的能量偏移值：";
            // 
            // label14
            // 
            this.label14.AutoSize = true;
            this.label14.Location = new System.Drawing.Point(58, 159);
            this.label14.Name = "label14";
            this.label14.Size = new System.Drawing.Size(125, 12);
            this.label14.TabIndex = 129;
            this.label14.Text = "减速段的能量偏移值：";
            // 
            // textBox_AccV
            // 
            this.textBox_AccV.Location = new System.Drawing.Point(189, 124);
            this.textBox_AccV.Name = "textBox_AccV";
            this.textBox_AccV.Size = new System.Drawing.Size(55, 21);
            this.textBox_AccV.TabIndex = 133;
            this.textBox_AccV.Text = "0";
            // 
            // button_ForceV
            // 
            this.button_ForceV.Location = new System.Drawing.Point(270, 535);
            this.button_ForceV.Name = "button_ForceV";
            this.button_ForceV.Size = new System.Drawing.Size(80, 35);
            this.button_ForceV.TabIndex = 157;
            this.button_ForceV.Text = "强制模拟量";
            this.button_ForceV.UseVisualStyleBackColor = true;
            this.button_ForceV.Click += new System.EventHandler(this.button_ForceV_Click);
            // 
            // button_StopList
            // 
            this.button_StopList.Location = new System.Drawing.Point(185, 535);
            this.button_StopList.Name = "button_StopList";
            this.button_StopList.Size = new System.Drawing.Size(79, 35);
            this.button_StopList.TabIndex = 156;
            this.button_StopList.Text = "停止缓冲区";
            this.button_StopList.UseVisualStyleBackColor = true;
            this.button_StopList.Click += new System.EventHandler(this.button_StopList_Click);
            // 
            // button_StartList
            // 
            this.button_StartList.Location = new System.Drawing.Point(9, 535);
            this.button_StartList.Name = "button_StartList";
            this.button_StartList.Size = new System.Drawing.Size(80, 35);
            this.button_StartList.TabIndex = 155;
            this.button_StartList.Text = "启动插补";
            this.button_StartList.UseVisualStyleBackColor = true;
            this.button_StartList.Click += new System.EventHandler(this.button_StartList_Click);
            // 
            // button_HoldList
            // 
            this.button_HoldList.Location = new System.Drawing.Point(95, 535);
            this.button_HoldList.Name = "button_HoldList";
            this.button_HoldList.Size = new System.Drawing.Size(80, 35);
            this.button_HoldList.TabIndex = 154;
            this.button_HoldList.Text = "暂停";
            this.button_HoldList.UseVisualStyleBackColor = true;
            this.button_HoldList.Click += new System.EventHandler(this.button_HoldList_Click);
            // 
            // button_ClearPos
            // 
            this.button_ClearPos.Location = new System.Drawing.Point(357, 535);
            this.button_ClearPos.Name = "button_ClearPos";
            this.button_ClearPos.Size = new System.Drawing.Size(80, 35);
            this.button_ClearPos.TabIndex = 153;
            this.button_ClearPos.Text = "指令清零";
            this.button_ClearPos.UseVisualStyleBackColor = true;
            this.button_ClearPos.Click += new System.EventHandler(this.button_ClearPos_Click);
            // 
            // timer1
            // 
            this.timer1.Tick += new System.EventHandler(this.timer1_Tick);
            // 
            // groupBox1
            // 
            this.groupBox1.Controls.Add(this.label10);
            this.groupBox1.Controls.Add(this.label8);
            this.groupBox1.Controls.Add(this.label20);
            this.groupBox1.Controls.Add(this.numericUpDown_Speed);
            this.groupBox1.Controls.Add(this.label16);
            this.groupBox1.Controls.Add(this.numericUpDown_AccTime);
            this.groupBox1.Controls.Add(this.numericUpDown_DecTime);
            this.groupBox1.Controls.Add(this.label11);
            this.groupBox1.Controls.Add(this.label18);
            this.groupBox1.Controls.Add(this.label12);
            this.groupBox1.Controls.Add(this.label17);
            this.groupBox1.Controls.Add(this.label14);
            this.groupBox1.Controls.Add(this.label9);
            this.groupBox1.Controls.Add(this.textBox_MaxV);
            this.groupBox1.Controls.Add(this.label15);
            this.groupBox1.Controls.Add(this.textBox_AccV);
            this.groupBox1.Controls.Add(this.label13);
            this.groupBox1.Controls.Add(this.textBox_DecV);
            this.groupBox1.Location = new System.Drawing.Point(12, 338);
            this.groupBox1.Name = "groupBox1";
            this.groupBox1.Size = new System.Drawing.Size(410, 181);
            this.groupBox1.TabIndex = 158;
            this.groupBox1.TabStop = false;
            this.groupBox1.Text = "输入参数";
            // 
            // label10
            // 
            this.label10.AutoSize = true;
            this.label10.Location = new System.Drawing.Point(120, 44);
            this.label10.Name = "label10";
            this.label10.Size = new System.Drawing.Size(65, 12);
            this.label10.TabIndex = 151;
            this.label10.Text = "加速时间：";
            // 
            // label20
            // 
            this.label20.AutoSize = true;
            this.label20.Location = new System.Drawing.Point(263, 43);
            this.label20.Name = "label20";
            this.label20.Size = new System.Drawing.Size(11, 12);
            this.label20.TabIndex = 152;
            this.label20.Text = "s";
            // 
            // label16
            // 
            this.label16.AutoSize = true;
            this.label16.Location = new System.Drawing.Point(120, 71);
            this.label16.Name = "label16";
            this.label16.Size = new System.Drawing.Size(65, 12);
            this.label16.TabIndex = 153;
            this.label16.Text = "减速时间：";
            // 
            // numericUpDown_DecTime
            // 
            this.numericUpDown_DecTime.DecimalPlaces = 3;
            this.numericUpDown_DecTime.Location = new System.Drawing.Point(186, 68);
            this.numericUpDown_DecTime.Maximum = new decimal(new int[] {
            1316134912,
            2328,
            0,
            0});
            this.numericUpDown_DecTime.Name = "numericUpDown_DecTime";
            this.numericUpDown_DecTime.Size = new System.Drawing.Size(58, 21);
            this.numericUpDown_DecTime.TabIndex = 156;
            this.numericUpDown_DecTime.Value = new decimal(new int[] {
            1,
            0,
            0,
            65536});
            // 
            // label18
            // 
            this.label18.AutoSize = true;
            this.label18.Location = new System.Drawing.Point(263, 161);
            this.label18.Name = "label18";
            this.label18.Size = new System.Drawing.Size(11, 12);
            this.label18.TabIndex = 154;
            this.label18.Text = "V";
            // 
            // label17
            // 
            this.label17.AutoSize = true;
            this.label17.Location = new System.Drawing.Point(263, 133);
            this.label17.Name = "label17";
            this.label17.Size = new System.Drawing.Size(11, 12);
            this.label17.TabIndex = 154;
            this.label17.Text = "V";
            // 
            // label9
            // 
            this.label9.AutoSize = true;
            this.label9.Location = new System.Drawing.Point(263, 105);
            this.label9.Name = "label9";
            this.label9.Size = new System.Drawing.Size(11, 12);
            this.label9.TabIndex = 154;
            this.label9.Text = "V";
            // 
            // textBox_MaxV
            // 
            this.textBox_MaxV.Location = new System.Drawing.Point(189, 96);
            this.textBox_MaxV.Name = "textBox_MaxV";
            this.textBox_MaxV.Size = new System.Drawing.Size(55, 21);
            this.textBox_MaxV.TabIndex = 132;
            this.textBox_MaxV.Text = "5";
            // 
            // label15
            // 
            this.label15.AutoSize = true;
            this.label15.Location = new System.Drawing.Point(263, 70);
            this.label15.Name = "label15";
            this.label15.Size = new System.Drawing.Size(11, 12);
            this.label15.TabIndex = 154;
            this.label15.Text = "s";
            // 
            // label13
            // 
            this.label13.AutoSize = true;
            this.label13.Location = new System.Drawing.Point(257, 16);
            this.label13.Name = "label13";
            this.label13.Size = new System.Drawing.Size(41, 12);
            this.label13.TabIndex = 150;
            this.label13.Text = "unit/s";
            // 
            // textBox_DecV
            // 
            this.textBox_DecV.Location = new System.Drawing.Point(189, 152);
            this.textBox_DecV.Name = "textBox_DecV";
            this.textBox_DecV.Size = new System.Drawing.Size(55, 21);
            this.textBox_DecV.TabIndex = 134;
            this.textBox_DecV.Text = "0";
            // 
            // button_Exit
            // 
            this.button_Exit.Location = new System.Drawing.Point(447, 535);
            this.button_Exit.Name = "button_Exit";
            this.button_Exit.Size = new System.Drawing.Size(79, 35);
            this.button_Exit.TabIndex = 159;
            this.button_Exit.Text = "退出程序";
            this.button_Exit.UseVisualStyleBackColor = true;
            this.button_Exit.Click += new System.EventHandler(this.button_Exit_Click);
            // 
            // groupBox3
            // 
            this.groupBox3.Controls.Add(this.pictureBox2);
            this.groupBox3.Location = new System.Drawing.Point(553, 329);
            this.groupBox3.Name = "groupBox3";
            this.groupBox3.Size = new System.Drawing.Size(376, 272);
            this.groupBox3.TabIndex = 161;
            this.groupBox3.TabStop = false;
            this.groupBox3.Text = "DA输出变化图";
            // 
            // pictureBox2
            // 
            this.pictureBox2.Location = new System.Drawing.Point(20, 18);
            this.pictureBox2.Name = "pictureBox2";
            this.pictureBox2.Size = new System.Drawing.Size(335, 234);
            this.pictureBox2.TabIndex = 122;
            this.pictureBox2.TabStop = false;
            // 
            // groupBox4
            // 
            this.groupBox4.Controls.Add(this.textBox_StateMachineZ);
            this.groupBox4.Controls.Add(this.textBox_StateMachineY);
            this.groupBox4.Controls.Add(this.label30);
            this.groupBox4.Controls.Add(this.textBox_StateMachineX);
            this.groupBox4.Controls.Add(this.textBox_DAValue);
            this.groupBox4.Controls.Add(this.label22);
            this.groupBox4.Controls.Add(this.label1);
            this.groupBox4.Controls.Add(this.textBox_EncPosZ);
            this.groupBox4.Controls.Add(this.textBox_CoordMask);
            this.groupBox4.Controls.Add(this.textBox_CoordStatus);
            this.groupBox4.Controls.Add(this.label21);
            this.groupBox4.Controls.Add(this.textBox_EncPosY);
            this.groupBox4.Controls.Add(this.label23);
            this.groupBox4.Controls.Add(this.textBox_EncPosX);
            this.groupBox4.Controls.Add(this.label6);
            this.groupBox4.Controls.Add(this.label5);
            this.groupBox4.Controls.Add(this.label19);
            this.groupBox4.Controls.Add(this.textBox_CoordRemain);
            this.groupBox4.Controls.Add(this.textBox_SpeedZ);
            this.groupBox4.Controls.Add(this.label7);
            this.groupBox4.Controls.Add(this.textBox_PosZ);
            this.groupBox4.Controls.Add(this.label4);
            this.groupBox4.Controls.Add(this.textBox_SpeedY);
            this.groupBox4.Controls.Add(this.textBox_PosY);
            this.groupBox4.Controls.Add(this.label3);
            this.groupBox4.Controls.Add(this.textBox_SpeedX);
            this.groupBox4.Controls.Add(this.textBox_PosX);
            this.groupBox4.Controls.Add(this.label2);
            this.groupBox4.Location = new System.Drawing.Point(12, 12);
            this.groupBox4.Name = "groupBox4";
            this.groupBox4.Size = new System.Drawing.Size(535, 189);
            this.groupBox4.TabIndex = 152;
            this.groupBox4.TabStop = false;
            this.groupBox4.Text = "信息显示";
            // 
            // textBox_DAValue
            // 
            this.textBox_DAValue.Location = new System.Drawing.Point(250, 151);
            this.textBox_DAValue.Name = "textBox_DAValue";
            this.textBox_DAValue.Size = new System.Drawing.Size(71, 21);
            this.textBox_DAValue.TabIndex = 155;
            // 
            // label22
            // 
            this.label22.AutoSize = true;
            this.label22.Location = new System.Drawing.Point(184, 20);
            this.label22.Name = "label22";
            this.label22.Size = new System.Drawing.Size(65, 12);
            this.label22.TabIndex = 24;
            this.label22.Text = "编码器位置";
            // 
            // label1
            // 
            this.label1.AutoSize = true;
            this.label1.Location = new System.Drawing.Point(203, 154);
            this.label1.Name = "label1";
            this.label1.Size = new System.Drawing.Size(41, 12);
            this.label1.TabIndex = 154;
            this.label1.Text = "DA值：";
            // 
            // textBox_EncPosZ
            // 
            this.textBox_EncPosZ.Location = new System.Drawing.Point(180, 93);
            this.textBox_EncPosZ.Name = "textBox_EncPosZ";
            this.textBox_EncPosZ.Size = new System.Drawing.Size(72, 21);
            this.textBox_EncPosZ.TabIndex = 23;
            // 
            // textBox_CoordMask
            // 
            this.textBox_CoordMask.Location = new System.Drawing.Point(250, 122);
            this.textBox_CoordMask.Name = "textBox_CoordMask";
            this.textBox_CoordMask.Size = new System.Drawing.Size(71, 21);
            this.textBox_CoordMask.TabIndex = 151;
            // 
            // textBox_CoordStatus
            // 
            this.textBox_CoordStatus.Location = new System.Drawing.Point(90, 151);
            this.textBox_CoordStatus.Name = "textBox_CoordStatus";
            this.textBox_CoordStatus.Size = new System.Drawing.Size(76, 21);
            this.textBox_CoordStatus.TabIndex = 153;
            // 
            // label21
            // 
            this.label21.AutoSize = true;
            this.label21.Location = new System.Drawing.Point(191, 125);
            this.label21.Name = "label21";
            this.label21.Size = new System.Drawing.Size(53, 12);
            this.label21.TabIndex = 150;
            this.label21.Text = "当前段：";
            // 
            // textBox_EncPosY
            // 
            this.textBox_EncPosY.Location = new System.Drawing.Point(180, 66);
            this.textBox_EncPosY.Name = "textBox_EncPosY";
            this.textBox_EncPosY.Size = new System.Drawing.Size(72, 21);
            this.textBox_EncPosY.TabIndex = 22;
            // 
            // label23
            // 
            this.label23.AutoSize = true;
            this.label23.Location = new System.Drawing.Point(9, 154);
            this.label23.Name = "label23";
            this.label23.Size = new System.Drawing.Size(77, 12);
            this.label23.TabIndex = 152;
            this.label23.Text = "缓冲区状态：";
            // 
            // textBox_EncPosX
            // 
            this.textBox_EncPosX.Location = new System.Drawing.Point(180, 39);
            this.textBox_EncPosX.Name = "textBox_EncPosX";
            this.textBox_EncPosX.Size = new System.Drawing.Size(72, 21);
            this.textBox_EncPosX.TabIndex = 21;
            // 
            // label6
            // 
            this.label6.AutoSize = true;
            this.label6.Location = new System.Drawing.Point(98, 20);
            this.label6.Name = "label6";
            this.label6.Size = new System.Drawing.Size(53, 12);
            this.label6.TabIndex = 20;
            this.label6.Text = "当前位置";
            // 
            // label5
            // 
            this.label5.AutoSize = true;
            this.label5.Location = new System.Drawing.Point(282, 18);
            this.label5.Name = "label5";
            this.label5.Size = new System.Drawing.Size(53, 12);
            this.label5.TabIndex = 19;
            this.label5.Text = "当前速度";
            // 
            // label19
            // 
            this.label19.AutoSize = true;
            this.label19.Location = new System.Drawing.Point(333, 154);
            this.label19.Name = "label19";
            this.label19.Size = new System.Drawing.Size(11, 12);
            this.label19.TabIndex = 154;
            this.label19.Text = "V";
            // 
            // textBox_CoordRemain
            // 
            this.textBox_CoordRemain.Location = new System.Drawing.Point(90, 122);
            this.textBox_CoordRemain.Name = "textBox_CoordRemain";
            this.textBox_CoordRemain.Size = new System.Drawing.Size(76, 21);
            this.textBox_CoordRemain.TabIndex = 149;
            // 
            // textBox_SpeedZ
            // 
            this.textBox_SpeedZ.Location = new System.Drawing.Point(272, 91);
            this.textBox_SpeedZ.Name = "textBox_SpeedZ";
            this.textBox_SpeedZ.Size = new System.Drawing.Size(72, 21);
            this.textBox_SpeedZ.TabIndex = 18;
            // 
            // label7
            // 
            this.label7.AutoSize = true;
            this.label7.Location = new System.Drawing.Point(21, 125);
            this.label7.Name = "label7";
            this.label7.Size = new System.Drawing.Size(65, 12);
            this.label7.TabIndex = 148;
            this.label7.Text = "剩余空间：";
            // 
            // textBox_PosZ
            // 
            this.textBox_PosZ.Location = new System.Drawing.Point(90, 93);
            this.textBox_PosZ.Name = "textBox_PosZ";
            this.textBox_PosZ.Size = new System.Drawing.Size(76, 21);
            this.textBox_PosZ.TabIndex = 17;
            // 
            // label4
            // 
            this.label4.AutoSize = true;
            this.label4.Location = new System.Drawing.Point(51, 96);
            this.label4.Name = "label4";
            this.label4.Size = new System.Drawing.Size(35, 12);
            this.label4.TabIndex = 16;
            this.label4.Text = "Z轴：";
            // 
            // textBox_SpeedY
            // 
            this.textBox_SpeedY.Location = new System.Drawing.Point(272, 64);
            this.textBox_SpeedY.Name = "textBox_SpeedY";
            this.textBox_SpeedY.Size = new System.Drawing.Size(72, 21);
            this.textBox_SpeedY.TabIndex = 15;
            // 
            // textBox_PosY
            // 
            this.textBox_PosY.Location = new System.Drawing.Point(90, 66);
            this.textBox_PosY.Name = "textBox_PosY";
            this.textBox_PosY.Size = new System.Drawing.Size(76, 21);
            this.textBox_PosY.TabIndex = 14;
            // 
            // label3
            // 
            this.label3.AutoSize = true;
            this.label3.Location = new System.Drawing.Point(51, 69);
            this.label3.Name = "label3";
            this.label3.Size = new System.Drawing.Size(35, 12);
            this.label3.TabIndex = 13;
            this.label3.Text = "Y轴：";
            // 
            // textBox_SpeedX
            // 
            this.textBox_SpeedX.Location = new System.Drawing.Point(272, 37);
            this.textBox_SpeedX.Name = "textBox_SpeedX";
            this.textBox_SpeedX.Size = new System.Drawing.Size(72, 21);
            this.textBox_SpeedX.TabIndex = 12;
            // 
            // textBox_PosX
            // 
            this.textBox_PosX.Location = new System.Drawing.Point(90, 39);
            this.textBox_PosX.Name = "textBox_PosX";
            this.textBox_PosX.Size = new System.Drawing.Size(76, 21);
            this.textBox_PosX.TabIndex = 11;
            // 
            // label2
            // 
            this.label2.AutoSize = true;
            this.label2.Location = new System.Drawing.Point(51, 42);
            this.label2.Name = "label2";
            this.label2.Size = new System.Drawing.Size(35, 12);
            this.label2.TabIndex = 8;
            this.label2.Text = "X轴：";
            // 
            // groupBox2
            // 
            this.groupBox2.Controls.Add(this.pictureBox1);
            this.groupBox2.Location = new System.Drawing.Point(553, 12);
            this.groupBox2.Name = "groupBox2";
            this.groupBox2.Size = new System.Drawing.Size(355, 311);
            this.groupBox2.TabIndex = 160;
            this.groupBox2.TabStop = false;
            this.groupBox2.Text = "轨迹图(XYZ)";
            // 
            // pictureBox1
            // 
            this.pictureBox1.Location = new System.Drawing.Point(16, 18);
            this.pictureBox1.Name = "pictureBox1";
            this.pictureBox1.Size = new System.Drawing.Size(320, 274);
            this.pictureBox1.TabIndex = 121;
            this.pictureBox1.TabStop = false;
            // 
            // textBox_StateMachineZ
            // 
            this.textBox_StateMachineZ.Location = new System.Drawing.Point(370, 92);
            this.textBox_StateMachineZ.Name = "textBox_StateMachineZ";
            this.textBox_StateMachineZ.ReadOnly = true;
            this.textBox_StateMachineZ.Size = new System.Drawing.Size(121, 21);
            this.textBox_StateMachineZ.TabIndex = 159;
            // 
            // textBox_StateMachineY
            // 
            this.textBox_StateMachineY.Location = new System.Drawing.Point(370, 66);
            this.textBox_StateMachineY.Name = "textBox_StateMachineY";
            this.textBox_StateMachineY.ReadOnly = true;
            this.textBox_StateMachineY.Size = new System.Drawing.Size(121, 21);
            this.textBox_StateMachineY.TabIndex = 158;
            // 
            // label30
            // 
            this.label30.AutoSize = true;
            this.label30.Location = new System.Drawing.Point(402, 18);
            this.label30.Name = "label30";
            this.label30.Size = new System.Drawing.Size(53, 12);
            this.label30.TabIndex = 157;
            this.label30.Text = "轴状态机";
            // 
            // textBox_StateMachineX
            // 
            this.textBox_StateMachineX.Location = new System.Drawing.Point(370, 38);
            this.textBox_StateMachineX.Name = "textBox_StateMachineX";
            this.textBox_StateMachineX.ReadOnly = true;
            this.textBox_StateMachineX.Size = new System.Drawing.Size(121, 21);
            this.textBox_StateMachineX.TabIndex = 156;
            // 
            // groupBox5
            // 
            this.groupBox5.Controls.Add(this.richTextBox_Message);
            this.groupBox5.Controls.Add(this.label32);
            this.groupBox5.Controls.Add(this.button_SoftwareReset);
            this.groupBox5.Controls.Add(this.textBox_EthercatState);
            this.groupBox5.Controls.Add(this.button_HardwareReset);
            this.groupBox5.Location = new System.Drawing.Point(12, 213);
            this.groupBox5.Name = "groupBox5";
            this.groupBox5.Size = new System.Drawing.Size(444, 110);
            this.groupBox5.TabIndex = 162;
            this.groupBox5.TabStop = false;
            this.groupBox5.Text = "复位及总线操作";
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
            this.label32.Location = new System.Drawing.Point(230, 26);
            this.label32.Name = "label32";
            this.label32.Size = new System.Drawing.Size(59, 12);
            this.label32.TabIndex = 20;
            this.label32.Text = "总线状态:";
            // 
            // button_SoftwareReset
            // 
            this.button_SoftwareReset.Location = new System.Drawing.Point(342, 48);
            this.button_SoftwareReset.Name = "button_SoftwareReset";
            this.button_SoftwareReset.Size = new System.Drawing.Size(75, 30);
            this.button_SoftwareReset.TabIndex = 23;
            this.button_SoftwareReset.Text = "软件复位";
            this.button_SoftwareReset.UseVisualStyleBackColor = true;
            this.button_SoftwareReset.Click += new System.EventHandler(this.button_SoftwareReset_Click);
            // 
            // textBox_EthercatState
            // 
            this.textBox_EthercatState.Location = new System.Drawing.Point(295, 21);
            this.textBox_EthercatState.Name = "textBox_EthercatState";
            this.textBox_EthercatState.ReadOnly = true;
            this.textBox_EthercatState.Size = new System.Drawing.Size(121, 21);
            this.textBox_EthercatState.TabIndex = 21;
            // 
            // button_HardwareReset
            // 
            this.button_HardwareReset.Location = new System.Drawing.Point(233, 48);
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
            this.ClientSize = new System.Drawing.Size(1035, 615);
            this.Controls.Add(this.groupBox5);
            this.Controls.Add(this.button_ForceV);
            this.Controls.Add(this.button_StopList);
            this.Controls.Add(this.button_StartList);
            this.Controls.Add(this.button_HoldList);
            this.Controls.Add(this.button_ClearPos);
            this.Controls.Add(this.groupBox1);
            this.Controls.Add(this.button_Exit);
            this.Controls.Add(this.groupBox3);
            this.Controls.Add(this.groupBox4);
            this.Controls.Add(this.groupBox2);
            this.Name = "Form1";
            this.Text = "DA跟随";
            this.FormClosed += new System.Windows.Forms.FormClosedEventHandler(this.Form1_FormClosed);
            this.Load += new System.EventHandler(this.Form1_Load);
            ((System.ComponentModel.ISupportInitialize)(this.numericUpDown_Speed)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.numericUpDown_AccTime)).EndInit();
            this.groupBox1.ResumeLayout(false);
            this.groupBox1.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numericUpDown_DecTime)).EndInit();
            this.groupBox3.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.pictureBox2)).EndInit();
            this.groupBox4.ResumeLayout(false);
            this.groupBox4.PerformLayout();
            this.groupBox2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.pictureBox1)).EndInit();
            this.groupBox5.ResumeLayout(false);
            this.groupBox5.PerformLayout();
            this.ResumeLayout(false);

        }

        #endregion

        private System.Windows.Forms.Label label8;
        private System.Windows.Forms.NumericUpDown numericUpDown_Speed;
        private System.Windows.Forms.NumericUpDown numericUpDown_AccTime;
        private System.Windows.Forms.Label label11;
        private System.Windows.Forms.Label label12;
        private System.Windows.Forms.Label label14;
        private System.Windows.Forms.TextBox textBox_AccV;
        private System.Windows.Forms.Button button_ForceV;
        private System.Windows.Forms.Button button_StopList;
        private System.Windows.Forms.Button button_StartList;
        private System.Windows.Forms.Button button_HoldList;
        private System.Windows.Forms.Button button_ClearPos;
        private System.Windows.Forms.Timer timer1;
        private System.Windows.Forms.GroupBox groupBox1;
        private System.Windows.Forms.Label label10;
        private System.Windows.Forms.Label label20;
        private System.Windows.Forms.Label label16;
        private System.Windows.Forms.NumericUpDown numericUpDown_DecTime;
        private System.Windows.Forms.Label label18;
        private System.Windows.Forms.Label label17;
        private System.Windows.Forms.Label label9;
        private System.Windows.Forms.TextBox textBox_MaxV;
        private System.Windows.Forms.Label label15;
        private System.Windows.Forms.Label label13;
        private System.Windows.Forms.TextBox textBox_DecV;
        private System.Windows.Forms.Button button_Exit;
        private System.Windows.Forms.GroupBox groupBox3;
        private System.Windows.Forms.PictureBox pictureBox2;
        private System.Windows.Forms.GroupBox groupBox4;
        private System.Windows.Forms.TextBox textBox_DAValue;
        private System.Windows.Forms.Label label22;
        private System.Windows.Forms.Label label1;
        private System.Windows.Forms.TextBox textBox_EncPosZ;
        private System.Windows.Forms.TextBox textBox_CoordMask;
        private System.Windows.Forms.TextBox textBox_CoordStatus;
        private System.Windows.Forms.Label label21;
        private System.Windows.Forms.TextBox textBox_EncPosY;
        private System.Windows.Forms.Label label23;
        private System.Windows.Forms.TextBox textBox_EncPosX;
        private System.Windows.Forms.Label label6;
        private System.Windows.Forms.Label label5;
        private System.Windows.Forms.TextBox textBox_CoordRemain;
        private System.Windows.Forms.TextBox textBox_SpeedZ;
        private System.Windows.Forms.Label label7;
        private System.Windows.Forms.TextBox textBox_PosZ;
        private System.Windows.Forms.Label label4;
        private System.Windows.Forms.TextBox textBox_SpeedY;
        private System.Windows.Forms.TextBox textBox_PosY;
        private System.Windows.Forms.Label label3;
        private System.Windows.Forms.TextBox textBox_SpeedX;
        private System.Windows.Forms.TextBox textBox_PosX;
        private System.Windows.Forms.Label label2;
        private System.Windows.Forms.GroupBox groupBox2;
        private System.Windows.Forms.PictureBox pictureBox1;
        private System.Windows.Forms.Label label19;
        private System.Windows.Forms.TextBox textBox_StateMachineZ;
        private System.Windows.Forms.TextBox textBox_StateMachineY;
        private System.Windows.Forms.Label label30;
        private System.Windows.Forms.TextBox textBox_StateMachineX;
        private System.Windows.Forms.GroupBox groupBox5;
        private System.Windows.Forms.RichTextBox richTextBox_Message;
        private System.Windows.Forms.Label label32;
        private System.Windows.Forms.Button button_SoftwareReset;
        private System.Windows.Forms.TextBox textBox_EthercatState;
        private System.Windows.Forms.Button button_HardwareReset;

    }
}

