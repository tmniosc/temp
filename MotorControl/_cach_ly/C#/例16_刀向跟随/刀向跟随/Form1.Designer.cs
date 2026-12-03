namespace 刀向跟随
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
            this.timer1 = new System.Windows.Forms.Timer(this.components);
            this.pictureBox1 = new System.Windows.Forms.PictureBox();
            this.button_SetEquiv = new System.Windows.Forms.Button();
            this.groupBox2 = new System.Windows.Forms.GroupBox();
            this.label5 = new System.Windows.Forms.Label();
            this.label6 = new System.Windows.Forms.Label();
            this.label9 = new System.Windows.Forms.Label();
            this.label33 = new System.Windows.Forms.Label();
            this.label34 = new System.Windows.Forms.Label();
            this.label35 = new System.Windows.Forms.Label();
            this.label2 = new System.Windows.Forms.Label();
            this.label3 = new System.Windows.Forms.Label();
            this.label4 = new System.Windows.Forms.Label();
            this.label16 = new System.Windows.Forms.Label();
            this.numericUpDown_DecTime = new System.Windows.Forms.NumericUpDown();
            this.numericUpDown_EquivZ = new System.Windows.Forms.NumericUpDown();
            this.numericUpDown_AccTime = new System.Windows.Forms.NumericUpDown();
            this.numericUpDown_Speed = new System.Windows.Forms.NumericUpDown();
            this.numericUpDown_EquivY = new System.Windows.Forms.NumericUpDown();
            this.label28 = new System.Windows.Forms.Label();
            this.label29 = new System.Windows.Forms.Label();
            this.numericUpDown_EquivX = new System.Windows.Forms.NumericUpDown();
            this.groupBox3 = new System.Windows.Forms.GroupBox();
            this.pictureBox2 = new System.Windows.Forms.PictureBox();
            this.button_Exit = new System.Windows.Forms.Button();
            this.groupBox4 = new System.Windows.Forms.GroupBox();
            this.button_StopList = new System.Windows.Forms.Button();
            this.button_StartList = new System.Windows.Forms.Button();
            this.button_HoldList = new System.Windows.Forms.Button();
            this.button_ClearPos = new System.Windows.Forms.Button();
            this.label27 = new System.Windows.Forms.Label();
            this.label7 = new System.Windows.Forms.Label();
            this.textBox_CoordRemain = new System.Windows.Forms.TextBox();
            this.label26 = new System.Windows.Forms.Label();
            this.textBox_PosX = new System.Windows.Forms.TextBox();
            this.label21 = new System.Windows.Forms.Label();
            this.textBox_CoordMask = new System.Windows.Forms.TextBox();
            this.label23 = new System.Windows.Forms.Label();
            this.textBox_CoordStatus = new System.Windows.Forms.TextBox();
            this.textBox_EncPosX = new System.Windows.Forms.TextBox();
            this.label25 = new System.Windows.Forms.Label();
            this.textBox_PosY = new System.Windows.Forms.TextBox();
            this.textBox_EncPosY = new System.Windows.Forms.TextBox();
            this.label20 = new System.Windows.Forms.Label();
            this.label17 = new System.Windows.Forms.Label();
            this.textBox_PosZ = new System.Windows.Forms.TextBox();
            this.textBox_EncPosZ = new System.Windows.Forms.TextBox();
            this.textBox_SpeedX = new System.Windows.Forms.TextBox();
            this.textBox_SpeedY = new System.Windows.Forms.TextBox();
            this.label13 = new System.Windows.Forms.Label();
            this.textBox_SpeedZ = new System.Windows.Forms.TextBox();
            this.groupBox1 = new System.Windows.Forms.GroupBox();
            this.textBox_StateMachineZ = new System.Windows.Forms.TextBox();
            this.textBox_StateMachineY = new System.Windows.Forms.TextBox();
            this.label10 = new System.Windows.Forms.Label();
            this.textBox_StateMachineX = new System.Windows.Forms.TextBox();
            this.textBox_GearAxis = new System.Windows.Forms.TextBox();
            this.label1 = new System.Windows.Forms.Label();
            this.groupBox5 = new System.Windows.Forms.GroupBox();
            this.richTextBox_Message = new System.Windows.Forms.RichTextBox();
            this.label8 = new System.Windows.Forms.Label();
            this.button_SoftwareReset = new System.Windows.Forms.Button();
            this.textBox_EthercatState = new System.Windows.Forms.TextBox();
            this.button_HardwareReset = new System.Windows.Forms.Button();
            ((System.ComponentModel.ISupportInitialize)(this.pictureBox1)).BeginInit();
            this.groupBox2.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numericUpDown_DecTime)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.numericUpDown_EquivZ)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.numericUpDown_AccTime)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.numericUpDown_Speed)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.numericUpDown_EquivY)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.numericUpDown_EquivX)).BeginInit();
            this.groupBox3.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.pictureBox2)).BeginInit();
            this.groupBox4.SuspendLayout();
            this.groupBox1.SuspendLayout();
            this.groupBox5.SuspendLayout();
            this.SuspendLayout();
            // 
            // timer1
            // 
            this.timer1.Tick += new System.EventHandler(this.timer1_Tick);
            // 
            // pictureBox1
            // 
            this.pictureBox1.Location = new System.Drawing.Point(12, 20);
            this.pictureBox1.Name = "pictureBox1";
            this.pictureBox1.Size = new System.Drawing.Size(325, 274);
            this.pictureBox1.TabIndex = 192;
            this.pictureBox1.TabStop = false;
            // 
            // button_SetEquiv
            // 
            this.button_SetEquiv.Location = new System.Drawing.Point(35, 589);
            this.button_SetEquiv.Name = "button_SetEquiv";
            this.button_SetEquiv.Size = new System.Drawing.Size(88, 31);
            this.button_SetEquiv.TabIndex = 201;
            this.button_SetEquiv.Text = "设置脉冲当量";
            this.button_SetEquiv.UseVisualStyleBackColor = true;
            this.button_SetEquiv.Click += new System.EventHandler(this.button_SetEquiv_Click);
            // 
            // groupBox2
            // 
            this.groupBox2.Controls.Add(this.label5);
            this.groupBox2.Controls.Add(this.label6);
            this.groupBox2.Controls.Add(this.label9);
            this.groupBox2.Controls.Add(this.label33);
            this.groupBox2.Controls.Add(this.label34);
            this.groupBox2.Controls.Add(this.label35);
            this.groupBox2.Controls.Add(this.label2);
            this.groupBox2.Controls.Add(this.label3);
            this.groupBox2.Controls.Add(this.label4);
            this.groupBox2.Controls.Add(this.label16);
            this.groupBox2.Controls.Add(this.numericUpDown_DecTime);
            this.groupBox2.Controls.Add(this.numericUpDown_EquivZ);
            this.groupBox2.Controls.Add(this.numericUpDown_AccTime);
            this.groupBox2.Controls.Add(this.numericUpDown_Speed);
            this.groupBox2.Controls.Add(this.numericUpDown_EquivY);
            this.groupBox2.Controls.Add(this.label28);
            this.groupBox2.Controls.Add(this.label29);
            this.groupBox2.Controls.Add(this.numericUpDown_EquivX);
            this.groupBox2.Location = new System.Drawing.Point(12, 207);
            this.groupBox2.Name = "groupBox2";
            this.groupBox2.Size = new System.Drawing.Size(410, 173);
            this.groupBox2.TabIndex = 206;
            this.groupBox2.TabStop = false;
            this.groupBox2.Text = "输入参数";
            // 
            // label5
            // 
            this.label5.AutoSize = true;
            this.label5.Location = new System.Drawing.Point(224, 68);
            this.label5.Name = "label5";
            this.label5.Size = new System.Drawing.Size(65, 12);
            this.label5.TabIndex = 177;
            this.label5.Text = "pulse/unit";
            // 
            // label6
            // 
            this.label6.AutoSize = true;
            this.label6.Location = new System.Drawing.Point(224, 41);
            this.label6.Name = "label6";
            this.label6.Size = new System.Drawing.Size(65, 12);
            this.label6.TabIndex = 178;
            this.label6.Text = "pulse/unit";
            // 
            // label9
            // 
            this.label9.AutoSize = true;
            this.label9.Location = new System.Drawing.Point(224, 14);
            this.label9.Name = "label9";
            this.label9.Size = new System.Drawing.Size(65, 12);
            this.label9.TabIndex = 179;
            this.label9.Text = "pulse/unit";
            // 
            // label33
            // 
            this.label33.AutoSize = true;
            this.label33.Location = new System.Drawing.Point(62, 19);
            this.label33.Name = "label33";
            this.label33.Size = new System.Drawing.Size(71, 12);
            this.label33.TabIndex = 174;
            this.label33.Text = "脉冲当量X：";
            // 
            // label34
            // 
            this.label34.AutoSize = true;
            this.label34.Location = new System.Drawing.Point(62, 44);
            this.label34.Name = "label34";
            this.label34.Size = new System.Drawing.Size(71, 12);
            this.label34.TabIndex = 175;
            this.label34.Text = "脉冲当量Y：";
            // 
            // label35
            // 
            this.label35.AutoSize = true;
            this.label35.Location = new System.Drawing.Point(62, 69);
            this.label35.Name = "label35";
            this.label35.Size = new System.Drawing.Size(71, 12);
            this.label35.TabIndex = 176;
            this.label35.Text = "脉冲当量Z：";
            // 
            // label2
            // 
            this.label2.AutoSize = true;
            this.label2.Location = new System.Drawing.Point(68, 119);
            this.label2.Name = "label2";
            this.label2.Size = new System.Drawing.Size(65, 12);
            this.label2.TabIndex = 151;
            this.label2.Text = "加速时间：";
            // 
            // label3
            // 
            this.label3.AutoSize = true;
            this.label3.Location = new System.Drawing.Point(68, 94);
            this.label3.Name = "label3";
            this.label3.Size = new System.Drawing.Size(65, 12);
            this.label3.TabIndex = 123;
            this.label3.Text = "最大速度：";
            // 
            // label4
            // 
            this.label4.AutoSize = true;
            this.label4.Location = new System.Drawing.Point(224, 117);
            this.label4.Name = "label4";
            this.label4.Size = new System.Drawing.Size(11, 12);
            this.label4.TabIndex = 152;
            this.label4.Text = "s";
            // 
            // label16
            // 
            this.label16.AutoSize = true;
            this.label16.Location = new System.Drawing.Point(68, 144);
            this.label16.Name = "label16";
            this.label16.Size = new System.Drawing.Size(65, 12);
            this.label16.TabIndex = 153;
            this.label16.Text = "减速时间：";
            // 
            // numericUpDown_DecTime
            // 
            this.numericUpDown_DecTime.DecimalPlaces = 3;
            this.numericUpDown_DecTime.Location = new System.Drawing.Point(137, 139);
            this.numericUpDown_DecTime.Maximum = new decimal(new int[] {
            1316134912,
            2328,
            0,
            0});
            this.numericUpDown_DecTime.Name = "numericUpDown_DecTime";
            this.numericUpDown_DecTime.Size = new System.Drawing.Size(76, 21);
            this.numericUpDown_DecTime.TabIndex = 156;
            this.numericUpDown_DecTime.Value = new decimal(new int[] {
            1,
            0,
            0,
            65536});
            // 
            // numericUpDown_EquivZ
            // 
            this.numericUpDown_EquivZ.Location = new System.Drawing.Point(137, 64);
            this.numericUpDown_EquivZ.Name = "numericUpDown_EquivZ";
            this.numericUpDown_EquivZ.Size = new System.Drawing.Size(76, 21);
            this.numericUpDown_EquivZ.TabIndex = 160;
            this.numericUpDown_EquivZ.Value = new decimal(new int[] {
            1,
            0,
            0,
            0});
            // 
            // numericUpDown_AccTime
            // 
            this.numericUpDown_AccTime.DecimalPlaces = 3;
            this.numericUpDown_AccTime.Location = new System.Drawing.Point(137, 114);
            this.numericUpDown_AccTime.Maximum = new decimal(new int[] {
            1316134912,
            2328,
            0,
            0});
            this.numericUpDown_AccTime.Name = "numericUpDown_AccTime";
            this.numericUpDown_AccTime.Size = new System.Drawing.Size(76, 21);
            this.numericUpDown_AccTime.TabIndex = 170;
            this.numericUpDown_AccTime.Value = new decimal(new int[] {
            1,
            0,
            0,
            65536});
            // 
            // numericUpDown_Speed
            // 
            this.numericUpDown_Speed.DecimalPlaces = 3;
            this.numericUpDown_Speed.Location = new System.Drawing.Point(137, 89);
            this.numericUpDown_Speed.Maximum = new decimal(new int[] {
            10000000,
            0,
            0,
            0});
            this.numericUpDown_Speed.Name = "numericUpDown_Speed";
            this.numericUpDown_Speed.Size = new System.Drawing.Size(76, 21);
            this.numericUpDown_Speed.TabIndex = 168;
            this.numericUpDown_Speed.Value = new decimal(new int[] {
            2000,
            0,
            0,
            0});
            // 
            // numericUpDown_EquivY
            // 
            this.numericUpDown_EquivY.Location = new System.Drawing.Point(137, 39);
            this.numericUpDown_EquivY.Name = "numericUpDown_EquivY";
            this.numericUpDown_EquivY.Size = new System.Drawing.Size(76, 21);
            this.numericUpDown_EquivY.TabIndex = 158;
            this.numericUpDown_EquivY.Value = new decimal(new int[] {
            1,
            0,
            0,
            0});
            // 
            // label28
            // 
            this.label28.AutoSize = true;
            this.label28.Location = new System.Drawing.Point(224, 144);
            this.label28.Name = "label28";
            this.label28.Size = new System.Drawing.Size(11, 12);
            this.label28.TabIndex = 154;
            this.label28.Text = "s";
            // 
            // label29
            // 
            this.label29.AutoSize = true;
            this.label29.Location = new System.Drawing.Point(224, 90);
            this.label29.Name = "label29";
            this.label29.Size = new System.Drawing.Size(41, 12);
            this.label29.TabIndex = 150;
            this.label29.Text = "unit/s";
            // 
            // numericUpDown_EquivX
            // 
            this.numericUpDown_EquivX.Location = new System.Drawing.Point(137, 14);
            this.numericUpDown_EquivX.Name = "numericUpDown_EquivX";
            this.numericUpDown_EquivX.Size = new System.Drawing.Size(76, 21);
            this.numericUpDown_EquivX.TabIndex = 155;
            this.numericUpDown_EquivX.Value = new decimal(new int[] {
            1,
            0,
            0,
            0});
            // 
            // groupBox3
            // 
            this.groupBox3.Controls.Add(this.pictureBox2);
            this.groupBox3.Location = new System.Drawing.Point(515, 343);
            this.groupBox3.Name = "groupBox3";
            this.groupBox3.Size = new System.Drawing.Size(367, 283);
            this.groupBox3.TabIndex = 209;
            this.groupBox3.TabStop = false;
            this.groupBox3.Text = "轴速度";
            // 
            // pictureBox2
            // 
            this.pictureBox2.Location = new System.Drawing.Point(12, 20);
            this.pictureBox2.Name = "pictureBox2";
            this.pictureBox2.Size = new System.Drawing.Size(349, 246);
            this.pictureBox2.TabIndex = 189;
            this.pictureBox2.TabStop = false;
            // 
            // button_Exit
            // 
            this.button_Exit.Location = new System.Drawing.Point(333, 589);
            this.button_Exit.Name = "button_Exit";
            this.button_Exit.Size = new System.Drawing.Size(88, 31);
            this.button_Exit.TabIndex = 207;
            this.button_Exit.Text = "退出程序";
            this.button_Exit.UseVisualStyleBackColor = true;
            this.button_Exit.Click += new System.EventHandler(this.button_Exit_Click);
            // 
            // groupBox4
            // 
            this.groupBox4.Controls.Add(this.pictureBox1);
            this.groupBox4.Location = new System.Drawing.Point(515, 12);
            this.groupBox4.Name = "groupBox4";
            this.groupBox4.Size = new System.Drawing.Size(361, 311);
            this.groupBox4.TabIndex = 208;
            this.groupBox4.TabStop = false;
            this.groupBox4.Text = "轨迹图(XYZ)";
            // 
            // button_StopList
            // 
            this.button_StopList.Location = new System.Drawing.Point(334, 538);
            this.button_StopList.Name = "button_StopList";
            this.button_StopList.Size = new System.Drawing.Size(88, 31);
            this.button_StopList.TabIndex = 204;
            this.button_StopList.Text = "停止缓冲区";
            this.button_StopList.UseVisualStyleBackColor = true;
            this.button_StopList.Click += new System.EventHandler(this.button_StopList_Click);
            // 
            // button_StartList
            // 
            this.button_StartList.Location = new System.Drawing.Point(36, 538);
            this.button_StartList.Name = "button_StartList";
            this.button_StartList.Size = new System.Drawing.Size(88, 31);
            this.button_StartList.TabIndex = 203;
            this.button_StartList.Text = "启动插补";
            this.button_StartList.UseVisualStyleBackColor = true;
            this.button_StartList.Click += new System.EventHandler(this.button_StartList_Click);
            // 
            // button_HoldList
            // 
            this.button_HoldList.Location = new System.Drawing.Point(189, 538);
            this.button_HoldList.Name = "button_HoldList";
            this.button_HoldList.Size = new System.Drawing.Size(88, 31);
            this.button_HoldList.TabIndex = 202;
            this.button_HoldList.Text = "暂停";
            this.button_HoldList.UseVisualStyleBackColor = true;
            this.button_HoldList.Click += new System.EventHandler(this.button_HoldList_Click);
            // 
            // button_ClearPos
            // 
            this.button_ClearPos.Location = new System.Drawing.Point(188, 589);
            this.button_ClearPos.Name = "button_ClearPos";
            this.button_ClearPos.Size = new System.Drawing.Size(88, 31);
            this.button_ClearPos.TabIndex = 200;
            this.button_ClearPos.Text = "指令清零";
            this.button_ClearPos.UseVisualStyleBackColor = true;
            this.button_ClearPos.Click += new System.EventHandler(this.button_ClearPos_Click);
            // 
            // label27
            // 
            this.label27.AutoSize = true;
            this.label27.Location = new System.Drawing.Point(51, 42);
            this.label27.Name = "label27";
            this.label27.Size = new System.Drawing.Size(35, 12);
            this.label27.TabIndex = 8;
            this.label27.Text = "X轴：";
            // 
            // label7
            // 
            this.label7.AutoSize = true;
            this.label7.Location = new System.Drawing.Point(21, 127);
            this.label7.Name = "label7";
            this.label7.Size = new System.Drawing.Size(65, 12);
            this.label7.TabIndex = 161;
            this.label7.Text = "剩余空间：";
            // 
            // textBox_CoordRemain
            // 
            this.textBox_CoordRemain.Location = new System.Drawing.Point(90, 124);
            this.textBox_CoordRemain.Name = "textBox_CoordRemain";
            this.textBox_CoordRemain.Size = new System.Drawing.Size(76, 21);
            this.textBox_CoordRemain.TabIndex = 162;
            // 
            // label26
            // 
            this.label26.AutoSize = true;
            this.label26.Location = new System.Drawing.Point(51, 69);
            this.label26.Name = "label26";
            this.label26.Size = new System.Drawing.Size(35, 12);
            this.label26.TabIndex = 13;
            this.label26.Text = "Y轴：";
            // 
            // textBox_PosX
            // 
            this.textBox_PosX.Location = new System.Drawing.Point(90, 42);
            this.textBox_PosX.Name = "textBox_PosX";
            this.textBox_PosX.Size = new System.Drawing.Size(76, 21);
            this.textBox_PosX.TabIndex = 11;
            // 
            // label21
            // 
            this.label21.AutoSize = true;
            this.label21.Location = new System.Drawing.Point(198, 133);
            this.label21.Name = "label21";
            this.label21.Size = new System.Drawing.Size(53, 12);
            this.label21.TabIndex = 163;
            this.label21.Text = "当前段：";
            // 
            // textBox_CoordMask
            // 
            this.textBox_CoordMask.Location = new System.Drawing.Point(250, 127);
            this.textBox_CoordMask.Name = "textBox_CoordMask";
            this.textBox_CoordMask.Size = new System.Drawing.Size(76, 21);
            this.textBox_CoordMask.TabIndex = 164;
            // 
            // label23
            // 
            this.label23.AutoSize = true;
            this.label23.Location = new System.Drawing.Point(9, 157);
            this.label23.Name = "label23";
            this.label23.Size = new System.Drawing.Size(77, 12);
            this.label23.TabIndex = 165;
            this.label23.Text = "缓冲区状态：";
            // 
            // textBox_CoordStatus
            // 
            this.textBox_CoordStatus.Location = new System.Drawing.Point(90, 154);
            this.textBox_CoordStatus.Name = "textBox_CoordStatus";
            this.textBox_CoordStatus.Size = new System.Drawing.Size(76, 21);
            this.textBox_CoordStatus.TabIndex = 166;
            // 
            // textBox_EncPosX
            // 
            this.textBox_EncPosX.Location = new System.Drawing.Point(172, 42);
            this.textBox_EncPosX.Name = "textBox_EncPosX";
            this.textBox_EncPosX.Size = new System.Drawing.Size(72, 21);
            this.textBox_EncPosX.TabIndex = 12;
            // 
            // label25
            // 
            this.label25.AutoSize = true;
            this.label25.Location = new System.Drawing.Point(51, 96);
            this.label25.Name = "label25";
            this.label25.Size = new System.Drawing.Size(35, 12);
            this.label25.TabIndex = 16;
            this.label25.Text = "Z轴：";
            // 
            // textBox_PosY
            // 
            this.textBox_PosY.Location = new System.Drawing.Point(90, 69);
            this.textBox_PosY.Name = "textBox_PosY";
            this.textBox_PosY.Size = new System.Drawing.Size(76, 21);
            this.textBox_PosY.TabIndex = 14;
            // 
            // textBox_EncPosY
            // 
            this.textBox_EncPosY.Location = new System.Drawing.Point(172, 69);
            this.textBox_EncPosY.Name = "textBox_EncPosY";
            this.textBox_EncPosY.Size = new System.Drawing.Size(72, 21);
            this.textBox_EncPosY.TabIndex = 15;
            // 
            // label20
            // 
            this.label20.AutoSize = true;
            this.label20.Location = new System.Drawing.Point(259, 20);
            this.label20.Name = "label20";
            this.label20.Size = new System.Drawing.Size(53, 12);
            this.label20.TabIndex = 19;
            this.label20.Text = "当前速度";
            // 
            // label17
            // 
            this.label17.AutoSize = true;
            this.label17.Location = new System.Drawing.Point(91, 20);
            this.label17.Name = "label17";
            this.label17.Size = new System.Drawing.Size(53, 12);
            this.label17.TabIndex = 20;
            this.label17.Text = "当前位置";
            // 
            // textBox_PosZ
            // 
            this.textBox_PosZ.Location = new System.Drawing.Point(90, 96);
            this.textBox_PosZ.Name = "textBox_PosZ";
            this.textBox_PosZ.Size = new System.Drawing.Size(76, 21);
            this.textBox_PosZ.TabIndex = 17;
            // 
            // textBox_EncPosZ
            // 
            this.textBox_EncPosZ.Location = new System.Drawing.Point(172, 96);
            this.textBox_EncPosZ.Name = "textBox_EncPosZ";
            this.textBox_EncPosZ.Size = new System.Drawing.Size(72, 21);
            this.textBox_EncPosZ.TabIndex = 18;
            // 
            // textBox_SpeedX
            // 
            this.textBox_SpeedX.Location = new System.Drawing.Point(253, 42);
            this.textBox_SpeedX.Name = "textBox_SpeedX";
            this.textBox_SpeedX.Size = new System.Drawing.Size(72, 21);
            this.textBox_SpeedX.TabIndex = 21;
            // 
            // textBox_SpeedY
            // 
            this.textBox_SpeedY.Location = new System.Drawing.Point(253, 69);
            this.textBox_SpeedY.Name = "textBox_SpeedY";
            this.textBox_SpeedY.Size = new System.Drawing.Size(72, 21);
            this.textBox_SpeedY.TabIndex = 22;
            // 
            // label13
            // 
            this.label13.AutoSize = true;
            this.label13.Location = new System.Drawing.Point(181, 20);
            this.label13.Name = "label13";
            this.label13.Size = new System.Drawing.Size(65, 12);
            this.label13.TabIndex = 24;
            this.label13.Text = "编码器位置";
            // 
            // textBox_SpeedZ
            // 
            this.textBox_SpeedZ.Location = new System.Drawing.Point(253, 96);
            this.textBox_SpeedZ.Name = "textBox_SpeedZ";
            this.textBox_SpeedZ.Size = new System.Drawing.Size(72, 21);
            this.textBox_SpeedZ.TabIndex = 23;
            // 
            // groupBox1
            // 
            this.groupBox1.Controls.Add(this.textBox_StateMachineZ);
            this.groupBox1.Controls.Add(this.textBox_SpeedZ);
            this.groupBox1.Controls.Add(this.textBox_StateMachineY);
            this.groupBox1.Controls.Add(this.label13);
            this.groupBox1.Controls.Add(this.label10);
            this.groupBox1.Controls.Add(this.textBox_SpeedY);
            this.groupBox1.Controls.Add(this.textBox_StateMachineX);
            this.groupBox1.Controls.Add(this.textBox_SpeedX);
            this.groupBox1.Controls.Add(this.textBox_GearAxis);
            this.groupBox1.Controls.Add(this.label1);
            this.groupBox1.Controls.Add(this.textBox_EncPosZ);
            this.groupBox1.Controls.Add(this.textBox_PosZ);
            this.groupBox1.Controls.Add(this.label17);
            this.groupBox1.Controls.Add(this.label20);
            this.groupBox1.Controls.Add(this.textBox_EncPosY);
            this.groupBox1.Controls.Add(this.textBox_PosY);
            this.groupBox1.Controls.Add(this.label25);
            this.groupBox1.Controls.Add(this.textBox_EncPosX);
            this.groupBox1.Controls.Add(this.textBox_CoordStatus);
            this.groupBox1.Controls.Add(this.label23);
            this.groupBox1.Controls.Add(this.textBox_CoordMask);
            this.groupBox1.Controls.Add(this.label21);
            this.groupBox1.Controls.Add(this.textBox_PosX);
            this.groupBox1.Controls.Add(this.label26);
            this.groupBox1.Controls.Add(this.textBox_CoordRemain);
            this.groupBox1.Controls.Add(this.label7);
            this.groupBox1.Controls.Add(this.label27);
            this.groupBox1.Location = new System.Drawing.Point(12, 12);
            this.groupBox1.Name = "groupBox1";
            this.groupBox1.Size = new System.Drawing.Size(486, 189);
            this.groupBox1.TabIndex = 205;
            this.groupBox1.TabStop = false;
            this.groupBox1.Text = "信息显示";
            // 
            // textBox_StateMachineZ
            // 
            this.textBox_StateMachineZ.Location = new System.Drawing.Point(334, 96);
            this.textBox_StateMachineZ.Name = "textBox_StateMachineZ";
            this.textBox_StateMachineZ.ReadOnly = true;
            this.textBox_StateMachineZ.Size = new System.Drawing.Size(121, 21);
            this.textBox_StateMachineZ.TabIndex = 216;
            // 
            // textBox_StateMachineY
            // 
            this.textBox_StateMachineY.Location = new System.Drawing.Point(334, 70);
            this.textBox_StateMachineY.Name = "textBox_StateMachineY";
            this.textBox_StateMachineY.ReadOnly = true;
            this.textBox_StateMachineY.Size = new System.Drawing.Size(121, 21);
            this.textBox_StateMachineY.TabIndex = 215;
            // 
            // label10
            // 
            this.label10.AutoSize = true;
            this.label10.Location = new System.Drawing.Point(366, 22);
            this.label10.Name = "label10";
            this.label10.Size = new System.Drawing.Size(53, 12);
            this.label10.TabIndex = 214;
            this.label10.Text = "轴状态机";
            // 
            // textBox_StateMachineX
            // 
            this.textBox_StateMachineX.Location = new System.Drawing.Point(334, 42);
            this.textBox_StateMachineX.Name = "textBox_StateMachineX";
            this.textBox_StateMachineX.ReadOnly = true;
            this.textBox_StateMachineX.Size = new System.Drawing.Size(121, 21);
            this.textBox_StateMachineX.TabIndex = 213;
            // 
            // textBox_GearAxis
            // 
            this.textBox_GearAxis.Location = new System.Drawing.Point(250, 154);
            this.textBox_GearAxis.Name = "textBox_GearAxis";
            this.textBox_GearAxis.Size = new System.Drawing.Size(76, 21);
            this.textBox_GearAxis.TabIndex = 191;
            // 
            // label1
            // 
            this.label1.AutoSize = true;
            this.label1.Location = new System.Drawing.Point(174, 157);
            this.label1.Name = "label1";
            this.label1.Size = new System.Drawing.Size(77, 12);
            this.label1.TabIndex = 190;
            this.label1.Text = "跟随轴速度：";
            // 
            // groupBox5
            // 
            this.groupBox5.Controls.Add(this.richTextBox_Message);
            this.groupBox5.Controls.Add(this.label8);
            this.groupBox5.Controls.Add(this.button_SoftwareReset);
            this.groupBox5.Controls.Add(this.textBox_EthercatState);
            this.groupBox5.Controls.Add(this.button_HardwareReset);
            this.groupBox5.Location = new System.Drawing.Point(12, 397);
            this.groupBox5.Name = "groupBox5";
            this.groupBox5.Size = new System.Drawing.Size(444, 110);
            this.groupBox5.TabIndex = 212;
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
            // label8
            // 
            this.label8.AutoSize = true;
            this.label8.Location = new System.Drawing.Point(230, 26);
            this.label8.Name = "label8";
            this.label8.Size = new System.Drawing.Size(59, 12);
            this.label8.TabIndex = 20;
            this.label8.Text = "总线状态:";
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
            this.ClientSize = new System.Drawing.Size(899, 650);
            this.Controls.Add(this.groupBox5);
            this.Controls.Add(this.groupBox1);
            this.Controls.Add(this.button_SetEquiv);
            this.Controls.Add(this.groupBox2);
            this.Controls.Add(this.groupBox3);
            this.Controls.Add(this.button_Exit);
            this.Controls.Add(this.groupBox4);
            this.Controls.Add(this.button_StopList);
            this.Controls.Add(this.button_StartList);
            this.Controls.Add(this.button_HoldList);
            this.Controls.Add(this.button_ClearPos);
            this.Name = "Form1";
            this.Text = "刀向跟随";
            this.Load += new System.EventHandler(this.Form1_Load);
            ((System.ComponentModel.ISupportInitialize)(this.pictureBox1)).EndInit();
            this.groupBox2.ResumeLayout(false);
            this.groupBox2.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numericUpDown_DecTime)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.numericUpDown_EquivZ)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.numericUpDown_AccTime)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.numericUpDown_Speed)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.numericUpDown_EquivY)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.numericUpDown_EquivX)).EndInit();
            this.groupBox3.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.pictureBox2)).EndInit();
            this.groupBox4.ResumeLayout(false);
            this.groupBox1.ResumeLayout(false);
            this.groupBox1.PerformLayout();
            this.groupBox5.ResumeLayout(false);
            this.groupBox5.PerformLayout();
            this.ResumeLayout(false);

        }

        #endregion

        private System.Windows.Forms.Timer timer1;
        private System.Windows.Forms.PictureBox pictureBox1;
        private System.Windows.Forms.Button button_SetEquiv;
        private System.Windows.Forms.GroupBox groupBox2;
        private System.Windows.Forms.Label label5;
        private System.Windows.Forms.Label label6;
        private System.Windows.Forms.Label label9;
        private System.Windows.Forms.Label label33;
        private System.Windows.Forms.Label label34;
        private System.Windows.Forms.Label label35;
        private System.Windows.Forms.Label label2;
        private System.Windows.Forms.Label label3;
        private System.Windows.Forms.Label label4;
        private System.Windows.Forms.Label label16;
        private System.Windows.Forms.NumericUpDown numericUpDown_DecTime;
        private System.Windows.Forms.NumericUpDown numericUpDown_EquivZ;
        private System.Windows.Forms.NumericUpDown numericUpDown_AccTime;
        private System.Windows.Forms.NumericUpDown numericUpDown_Speed;
        private System.Windows.Forms.NumericUpDown numericUpDown_EquivY;
        private System.Windows.Forms.Label label28;
        private System.Windows.Forms.Label label29;
        private System.Windows.Forms.NumericUpDown numericUpDown_EquivX;
        private System.Windows.Forms.GroupBox groupBox3;
        private System.Windows.Forms.PictureBox pictureBox2;
        private System.Windows.Forms.Button button_Exit;
        private System.Windows.Forms.GroupBox groupBox4;
        private System.Windows.Forms.Button button_StopList;
        private System.Windows.Forms.Button button_StartList;
        private System.Windows.Forms.Button button_HoldList;
        private System.Windows.Forms.Button button_ClearPos;
        private System.Windows.Forms.Label label27;
        private System.Windows.Forms.Label label7;
        private System.Windows.Forms.TextBox textBox_CoordRemain;
        private System.Windows.Forms.Label label26;
        private System.Windows.Forms.TextBox textBox_PosX;
        private System.Windows.Forms.Label label21;
        private System.Windows.Forms.TextBox textBox_CoordMask;
        private System.Windows.Forms.Label label23;
        private System.Windows.Forms.TextBox textBox_CoordStatus;
        private System.Windows.Forms.TextBox textBox_EncPosX;
        private System.Windows.Forms.Label label25;
        private System.Windows.Forms.TextBox textBox_PosY;
        private System.Windows.Forms.TextBox textBox_EncPosY;
        private System.Windows.Forms.Label label20;
        private System.Windows.Forms.Label label17;
        private System.Windows.Forms.TextBox textBox_PosZ;
        private System.Windows.Forms.TextBox textBox_EncPosZ;
        private System.Windows.Forms.TextBox textBox_SpeedX;
        private System.Windows.Forms.TextBox textBox_SpeedY;
        private System.Windows.Forms.Label label13;
        private System.Windows.Forms.TextBox textBox_SpeedZ;
        private System.Windows.Forms.GroupBox groupBox1;
        private System.Windows.Forms.TextBox textBox_GearAxis;
        private System.Windows.Forms.Label label1;
        private System.Windows.Forms.TextBox textBox_StateMachineZ;
        private System.Windows.Forms.TextBox textBox_StateMachineY;
        private System.Windows.Forms.Label label10;
        private System.Windows.Forms.TextBox textBox_StateMachineX;
        private System.Windows.Forms.GroupBox groupBox5;
        private System.Windows.Forms.RichTextBox richTextBox_Message;
        private System.Windows.Forms.Label label8;
        private System.Windows.Forms.Button button_SoftwareReset;
        private System.Windows.Forms.TextBox textBox_EthercatState;
        private System.Windows.Forms.Button button_HardwareReset;

    }
}

