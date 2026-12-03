namespace 手轮运动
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
            this.label1 = new System.Windows.Forms.Label();
            this.texBox_CurrentPos = new System.Windows.Forms.TextBox();
            this.label24 = new System.Windows.Forms.Label();
            this.label21 = new System.Windows.Forms.Label();
            this.texBox_CurrentVel = new System.Windows.Forms.TextBox();
            this.label20 = new System.Windows.Forms.Label();
            this.label19 = new System.Windows.Forms.Label();
            this.label18 = new System.Windows.Forms.Label();
            this.radioButton_AxisU = new System.Windows.Forms.RadioButton();
            this.radioButton_AxisZ = new System.Windows.Forms.RadioButton();
            this.radioButton_AxisY = new System.Windows.Forms.RadioButton();
            this.texBox_RunState = new System.Windows.Forms.TextBox();
            this.groupBox3 = new System.Windows.Forms.GroupBox();
            this.radioButton_AxisX = new System.Windows.Forms.RadioButton();
            this.groupBox4 = new System.Windows.Forms.GroupBox();
            this.numericUpDown_MpgRadio = new System.Windows.Forms.NumericUpDown();
            this.groupBox1 = new System.Windows.Forms.GroupBox();
            this.radioButton_PulseMode = new System.Windows.Forms.RadioButton();
            this.radioButton_PulseDir = new System.Windows.Forms.RadioButton();
            this.groupBox2 = new System.Windows.Forms.GroupBox();
            this.button_Stop = new System.Windows.Forms.Button();
            this.button_Start = new System.Windows.Forms.Button();
            this.timer1 = new System.Windows.Forms.Timer(this.components);
            this.button_Exit = new System.Windows.Forms.Button();
            this.groupBox5 = new System.Windows.Forms.GroupBox();
            this.richTextBox_Message = new System.Windows.Forms.RichTextBox();
            this.label32 = new System.Windows.Forms.Label();
            this.button_SoftwareReset = new System.Windows.Forms.Button();
            this.textBox_EthercatState = new System.Windows.Forms.TextBox();
            this.button_HardwareReset = new System.Windows.Forms.Button();
            this.label30 = new System.Windows.Forms.Label();
            this.textBox_StateMachine = new System.Windows.Forms.TextBox();
            this.groupBox3.SuspendLayout();
            this.groupBox4.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numericUpDown_MpgRadio)).BeginInit();
            this.groupBox1.SuspendLayout();
            this.groupBox2.SuspendLayout();
            this.groupBox5.SuspendLayout();
            this.SuspendLayout();
            // 
            // label1
            // 
            this.label1.AutoSize = true;
            this.label1.Location = new System.Drawing.Point(98, 23);
            this.label1.Name = "label1";
            this.label1.Size = new System.Drawing.Size(17, 12);
            this.label1.TabIndex = 0;
            this.label1.Text = "倍";
            // 
            // texBox_CurrentPos
            // 
            this.texBox_CurrentPos.Location = new System.Drawing.Point(85, 19);
            this.texBox_CurrentPos.Name = "texBox_CurrentPos";
            this.texBox_CurrentPos.ReadOnly = true;
            this.texBox_CurrentPos.Size = new System.Drawing.Size(88, 21);
            this.texBox_CurrentPos.TabIndex = 1;
            // 
            // label24
            // 
            this.label24.AutoSize = true;
            this.label24.Location = new System.Drawing.Point(20, 80);
            this.label24.Name = "label24";
            this.label24.Size = new System.Drawing.Size(59, 12);
            this.label24.TabIndex = 0;
            this.label24.Text = "运动状态:";
            // 
            // label21
            // 
            this.label21.AutoSize = true;
            this.label21.Location = new System.Drawing.Point(179, 23);
            this.label21.Name = "label21";
            this.label21.Size = new System.Drawing.Size(29, 12);
            this.label21.TabIndex = 0;
            this.label21.Text = "unit";
            // 
            // texBox_CurrentVel
            // 
            this.texBox_CurrentVel.Location = new System.Drawing.Point(85, 46);
            this.texBox_CurrentVel.Name = "texBox_CurrentVel";
            this.texBox_CurrentVel.ReadOnly = true;
            this.texBox_CurrentVel.Size = new System.Drawing.Size(88, 21);
            this.texBox_CurrentVel.TabIndex = 1;
            // 
            // label20
            // 
            this.label20.AutoSize = true;
            this.label20.Location = new System.Drawing.Point(20, 23);
            this.label20.Name = "label20";
            this.label20.Size = new System.Drawing.Size(59, 12);
            this.label20.TabIndex = 0;
            this.label20.Text = "当前位置:";
            // 
            // label19
            // 
            this.label19.AutoSize = true;
            this.label19.Location = new System.Drawing.Point(179, 50);
            this.label19.Name = "label19";
            this.label19.Size = new System.Drawing.Size(41, 12);
            this.label19.TabIndex = 0;
            this.label19.Text = "unit/s";
            // 
            // label18
            // 
            this.label18.AutoSize = true;
            this.label18.Location = new System.Drawing.Point(20, 50);
            this.label18.Name = "label18";
            this.label18.Size = new System.Drawing.Size(59, 12);
            this.label18.TabIndex = 0;
            this.label18.Text = "当前速度:";
            // 
            // radioButton_AxisU
            // 
            this.radioButton_AxisU.AutoSize = true;
            this.radioButton_AxisU.Location = new System.Drawing.Point(31, 97);
            this.radioButton_AxisU.Name = "radioButton_AxisU";
            this.radioButton_AxisU.Size = new System.Drawing.Size(41, 16);
            this.radioButton_AxisU.TabIndex = 0;
            this.radioButton_AxisU.Text = "U轴";
            this.radioButton_AxisU.UseVisualStyleBackColor = true;
            // 
            // radioButton_AxisZ
            // 
            this.radioButton_AxisZ.AutoSize = true;
            this.radioButton_AxisZ.Location = new System.Drawing.Point(31, 72);
            this.radioButton_AxisZ.Name = "radioButton_AxisZ";
            this.radioButton_AxisZ.Size = new System.Drawing.Size(41, 16);
            this.radioButton_AxisZ.TabIndex = 0;
            this.radioButton_AxisZ.Text = "Z轴";
            this.radioButton_AxisZ.UseVisualStyleBackColor = true;
            // 
            // radioButton_AxisY
            // 
            this.radioButton_AxisY.AutoSize = true;
            this.radioButton_AxisY.Location = new System.Drawing.Point(31, 46);
            this.radioButton_AxisY.Name = "radioButton_AxisY";
            this.radioButton_AxisY.Size = new System.Drawing.Size(41, 16);
            this.radioButton_AxisY.TabIndex = 0;
            this.radioButton_AxisY.Text = "Y轴";
            this.radioButton_AxisY.UseVisualStyleBackColor = true;
            // 
            // texBox_RunState
            // 
            this.texBox_RunState.Location = new System.Drawing.Point(85, 76);
            this.texBox_RunState.Name = "texBox_RunState";
            this.texBox_RunState.ReadOnly = true;
            this.texBox_RunState.Size = new System.Drawing.Size(88, 21);
            this.texBox_RunState.TabIndex = 1;
            // 
            // groupBox3
            // 
            this.groupBox3.Controls.Add(this.label30);
            this.groupBox3.Controls.Add(this.textBox_StateMachine);
            this.groupBox3.Controls.Add(this.texBox_RunState);
            this.groupBox3.Controls.Add(this.texBox_CurrentPos);
            this.groupBox3.Controls.Add(this.label24);
            this.groupBox3.Controls.Add(this.label21);
            this.groupBox3.Controls.Add(this.texBox_CurrentVel);
            this.groupBox3.Controls.Add(this.label19);
            this.groupBox3.Controls.Add(this.label18);
            this.groupBox3.Controls.Add(this.label20);
            this.groupBox3.Location = new System.Drawing.Point(294, 12);
            this.groupBox3.Name = "groupBox3";
            this.groupBox3.Size = new System.Drawing.Size(229, 133);
            this.groupBox3.TabIndex = 24;
            this.groupBox3.TabStop = false;
            this.groupBox3.Text = "信息显示";
            // 
            // radioButton_AxisX
            // 
            this.radioButton_AxisX.AutoSize = true;
            this.radioButton_AxisX.Checked = true;
            this.radioButton_AxisX.Location = new System.Drawing.Point(31, 22);
            this.radioButton_AxisX.Name = "radioButton_AxisX";
            this.radioButton_AxisX.Size = new System.Drawing.Size(41, 16);
            this.radioButton_AxisX.TabIndex = 0;
            this.radioButton_AxisX.TabStop = true;
            this.radioButton_AxisX.Text = "X轴";
            this.radioButton_AxisX.UseVisualStyleBackColor = true;
            // 
            // groupBox4
            // 
            this.groupBox4.Controls.Add(this.numericUpDown_MpgRadio);
            this.groupBox4.Controls.Add(this.label1);
            this.groupBox4.Location = new System.Drawing.Point(141, 85);
            this.groupBox4.Name = "groupBox4";
            this.groupBox4.Size = new System.Drawing.Size(138, 62);
            this.groupBox4.TabIndex = 25;
            this.groupBox4.TabStop = false;
            this.groupBox4.Text = "手轮倍率";
            // 
            // numericUpDown_MpgRadio
            // 
            this.numericUpDown_MpgRadio.Location = new System.Drawing.Point(26, 20);
            this.numericUpDown_MpgRadio.Maximum = new decimal(new int[] {
            200,
            0,
            0,
            0});
            this.numericUpDown_MpgRadio.Minimum = new decimal(new int[] {
            200,
            0,
            0,
            -2147483648});
            this.numericUpDown_MpgRadio.Name = "numericUpDown_MpgRadio";
            this.numericUpDown_MpgRadio.Size = new System.Drawing.Size(64, 21);
            this.numericUpDown_MpgRadio.TabIndex = 12;
            this.numericUpDown_MpgRadio.Value = new decimal(new int[] {
            1,
            0,
            0,
            0});
            // 
            // groupBox1
            // 
            this.groupBox1.Controls.Add(this.radioButton_AxisU);
            this.groupBox1.Controls.Add(this.radioButton_AxisZ);
            this.groupBox1.Controls.Add(this.radioButton_AxisY);
            this.groupBox1.Controls.Add(this.radioButton_AxisX);
            this.groupBox1.Location = new System.Drawing.Point(12, 12);
            this.groupBox1.Name = "groupBox1";
            this.groupBox1.Size = new System.Drawing.Size(123, 135);
            this.groupBox1.TabIndex = 19;
            this.groupBox1.TabStop = false;
            this.groupBox1.Text = "运动轴";
            // 
            // radioButton_PulseMode
            // 
            this.radioButton_PulseMode.AutoSize = true;
            this.radioButton_PulseMode.Checked = true;
            this.radioButton_PulseMode.Location = new System.Drawing.Point(26, 20);
            this.radioButton_PulseMode.Name = "radioButton_PulseMode";
            this.radioButton_PulseMode.Size = new System.Drawing.Size(47, 16);
            this.radioButton_PulseMode.TabIndex = 0;
            this.radioButton_PulseMode.TabStop = true;
            this.radioButton_PulseMode.Text = "AB相";
            this.radioButton_PulseMode.UseVisualStyleBackColor = true;
            // 
            // radioButton_PulseDir
            // 
            this.radioButton_PulseDir.AutoSize = true;
            this.radioButton_PulseDir.Location = new System.Drawing.Point(26, 42);
            this.radioButton_PulseDir.Name = "radioButton_PulseDir";
            this.radioButton_PulseDir.Size = new System.Drawing.Size(77, 16);
            this.radioButton_PulseDir.TabIndex = 0;
            this.radioButton_PulseDir.Text = "脉冲+方向";
            this.radioButton_PulseDir.UseVisualStyleBackColor = true;
            // 
            // groupBox2
            // 
            this.groupBox2.Controls.Add(this.radioButton_PulseMode);
            this.groupBox2.Controls.Add(this.radioButton_PulseDir);
            this.groupBox2.Location = new System.Drawing.Point(141, 12);
            this.groupBox2.Name = "groupBox2";
            this.groupBox2.Size = new System.Drawing.Size(144, 72);
            this.groupBox2.TabIndex = 20;
            this.groupBox2.TabStop = false;
            this.groupBox2.Text = "输入方式";
            // 
            // button_Stop
            // 
            this.button_Stop.Location = new System.Drawing.Point(201, 269);
            this.button_Stop.Name = "button_Stop";
            this.button_Stop.Size = new System.Drawing.Size(78, 35);
            this.button_Stop.TabIndex = 22;
            this.button_Stop.Text = "停止";
            this.button_Stop.UseVisualStyleBackColor = true;
            this.button_Stop.Click += new System.EventHandler(this.button_Stop_Click);
            // 
            // button_Start
            // 
            this.button_Start.Location = new System.Drawing.Point(66, 269);
            this.button_Start.Name = "button_Start";
            this.button_Start.Size = new System.Drawing.Size(78, 35);
            this.button_Start.TabIndex = 23;
            this.button_Start.Text = "启动";
            this.button_Start.UseVisualStyleBackColor = true;
            this.button_Start.Click += new System.EventHandler(this.button_Start_Click);
            // 
            // timer1
            // 
            this.timer1.Tick += new System.EventHandler(this.timer1_Tick);
            // 
            // button_Exit
            // 
            this.button_Exit.Location = new System.Drawing.Point(349, 269);
            this.button_Exit.Name = "button_Exit";
            this.button_Exit.Size = new System.Drawing.Size(78, 35);
            this.button_Exit.TabIndex = 21;
            this.button_Exit.Text = "退出程序";
            this.button_Exit.UseVisualStyleBackColor = true;
            this.button_Exit.Click += new System.EventHandler(this.button_Exit_Click);
            // 
            // groupBox5
            // 
            this.groupBox5.Controls.Add(this.richTextBox_Message);
            this.groupBox5.Controls.Add(this.label32);
            this.groupBox5.Controls.Add(this.button_SoftwareReset);
            this.groupBox5.Controls.Add(this.textBox_EthercatState);
            this.groupBox5.Controls.Add(this.button_HardwareReset);
            this.groupBox5.Location = new System.Drawing.Point(12, 163);
            this.groupBox5.Name = "groupBox5";
            this.groupBox5.Size = new System.Drawing.Size(460, 87);
            this.groupBox5.TabIndex = 26;
            this.groupBox5.TabStop = false;
            this.groupBox5.Text = "复位及总线操作";
            // 
            // richTextBox_Message
            // 
            this.richTextBox_Message.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(224)))), ((int)(((byte)(224)))), ((int)(((byte)(224)))));
            this.richTextBox_Message.Location = new System.Drawing.Point(245, 20);
            this.richTextBox_Message.Name = "richTextBox_Message";
            this.richTextBox_Message.ReadOnly = true;
            this.richTextBox_Message.Size = new System.Drawing.Size(192, 53);
            this.richTextBox_Message.TabIndex = 24;
            this.richTextBox_Message.Text = "";
            // 
            // label32
            // 
            this.label32.AutoSize = true;
            this.label32.Location = new System.Drawing.Point(23, 25);
            this.label32.Name = "label32";
            this.label32.Size = new System.Drawing.Size(59, 12);
            this.label32.TabIndex = 20;
            this.label32.Text = "总线状态:";
            // 
            // button_SoftwareReset
            // 
            this.button_SoftwareReset.Location = new System.Drawing.Point(135, 47);
            this.button_SoftwareReset.Name = "button_SoftwareReset";
            this.button_SoftwareReset.Size = new System.Drawing.Size(75, 30);
            this.button_SoftwareReset.TabIndex = 23;
            this.button_SoftwareReset.Text = "软件复位";
            this.button_SoftwareReset.UseVisualStyleBackColor = true;
            this.button_SoftwareReset.Click += new System.EventHandler(this.button_SoftwareReset_Click);
            // 
            // textBox_EthercatState
            // 
            this.textBox_EthercatState.Location = new System.Drawing.Point(88, 20);
            this.textBox_EthercatState.Name = "textBox_EthercatState";
            this.textBox_EthercatState.ReadOnly = true;
            this.textBox_EthercatState.Size = new System.Drawing.Size(121, 21);
            this.textBox_EthercatState.TabIndex = 21;
            // 
            // button_HardwareReset
            // 
            this.button_HardwareReset.Location = new System.Drawing.Point(40, 47);
            this.button_HardwareReset.Name = "button_HardwareReset";
            this.button_HardwareReset.Size = new System.Drawing.Size(75, 30);
            this.button_HardwareReset.TabIndex = 22;
            this.button_HardwareReset.Text = "硬件复位";
            this.button_HardwareReset.UseVisualStyleBackColor = true;
            this.button_HardwareReset.Click += new System.EventHandler(this.button_HardwareReset_Click);
            // 
            // label30
            // 
            this.label30.AutoSize = true;
            this.label30.Location = new System.Drawing.Point(20, 108);
            this.label30.Name = "label30";
            this.label30.Size = new System.Drawing.Size(59, 12);
            this.label30.TabIndex = 8;
            this.label30.Text = "轴状态机:";
            // 
            // textBox_StateMachine
            // 
            this.textBox_StateMachine.Location = new System.Drawing.Point(85, 105);
            this.textBox_StateMachine.Name = "textBox_StateMachine";
            this.textBox_StateMachine.ReadOnly = true;
            this.textBox_StateMachine.Size = new System.Drawing.Size(121, 21);
            this.textBox_StateMachine.TabIndex = 7;
            // 
            // Form1
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 12F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(544, 337);
            this.Controls.Add(this.groupBox5);
            this.Controls.Add(this.groupBox3);
            this.Controls.Add(this.groupBox4);
            this.Controls.Add(this.groupBox1);
            this.Controls.Add(this.groupBox2);
            this.Controls.Add(this.button_Stop);
            this.Controls.Add(this.button_Start);
            this.Controls.Add(this.button_Exit);
            this.Name = "Form1";
            this.Text = "手轮运动";
            this.Load += new System.EventHandler(this.Form1_Load);
            this.groupBox3.ResumeLayout(false);
            this.groupBox3.PerformLayout();
            this.groupBox4.ResumeLayout(false);
            this.groupBox4.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numericUpDown_MpgRadio)).EndInit();
            this.groupBox1.ResumeLayout(false);
            this.groupBox1.PerformLayout();
            this.groupBox2.ResumeLayout(false);
            this.groupBox2.PerformLayout();
            this.groupBox5.ResumeLayout(false);
            this.groupBox5.PerformLayout();
            this.ResumeLayout(false);

        }

        #endregion

        private System.Windows.Forms.Label label1;
        private System.Windows.Forms.TextBox texBox_CurrentPos;
        private System.Windows.Forms.Label label24;
        private System.Windows.Forms.Label label21;
        private System.Windows.Forms.TextBox texBox_CurrentVel;
        private System.Windows.Forms.Label label20;
        private System.Windows.Forms.Label label19;
        private System.Windows.Forms.Label label18;
        private System.Windows.Forms.RadioButton radioButton_AxisU;
        private System.Windows.Forms.RadioButton radioButton_AxisZ;
        private System.Windows.Forms.RadioButton radioButton_AxisY;
        private System.Windows.Forms.TextBox texBox_RunState;
        private System.Windows.Forms.GroupBox groupBox3;
        private System.Windows.Forms.RadioButton radioButton_AxisX;
        private System.Windows.Forms.GroupBox groupBox4;
        private System.Windows.Forms.NumericUpDown numericUpDown_MpgRadio;
        private System.Windows.Forms.GroupBox groupBox1;
        private System.Windows.Forms.RadioButton radioButton_PulseMode;
        private System.Windows.Forms.RadioButton radioButton_PulseDir;
        private System.Windows.Forms.GroupBox groupBox2;
        private System.Windows.Forms.Button button_Stop;
        private System.Windows.Forms.Button button_Start;
        private System.Windows.Forms.Timer timer1;
        private System.Windows.Forms.Button button_Exit;
        private System.Windows.Forms.Label label30;
        private System.Windows.Forms.TextBox textBox_StateMachine;
        private System.Windows.Forms.GroupBox groupBox5;
        private System.Windows.Forms.RichTextBox richTextBox_Message;
        private System.Windows.Forms.Label label32;
        private System.Windows.Forms.Button button_SoftwareReset;
        private System.Windows.Forms.TextBox textBox_EthercatState;
        private System.Windows.Forms.Button button_HardwareReset;

    }
}

