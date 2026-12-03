namespace 高速一维位置比较_高速锁存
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
            this.tb_LockPos = new System.Windows.Forms.TextBox();
            this.label1 = new System.Windows.Forms.Label();
            this.tb_LockNum = new System.Windows.Forms.TextBox();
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
            this.groupBox1 = new System.Windows.Forms.GroupBox();
            this.btn_Resetcmp = new System.Windows.Forms.Button();
            this.btn_Setcompareconfig = new System.Windows.Forms.Button();
            this.groupBox2 = new System.Windows.Forms.GroupBox();
            this.btn_Resetlock = new System.Windows.Forms.Button();
            this.btn_Setlock = new System.Windows.Forms.Button();
            this.btn_Exit = new System.Windows.Forms.Button();
            this.btn_Stop = new System.Windows.Forms.Button();
            this.btn_Clearpos = new System.Windows.Forms.Button();
            this.start = new System.Windows.Forms.Button();
            this.timer1 = new System.Windows.Forms.Timer(this.components);
            this.groupBox3 = new System.Windows.Forms.GroupBox();
            this.richTextBox_Message = new System.Windows.Forms.RichTextBox();
            this.label32 = new System.Windows.Forms.Label();
            this.button_SoftwareReset = new System.Windows.Forms.Button();
            this.textBox_EthercatState = new System.Windows.Forms.TextBox();
            this.button_HardwareReset = new System.Windows.Forms.Button();
            this.groupBox4.SuspendLayout();
            this.groupBox1.SuspendLayout();
            this.groupBox2.SuspendLayout();
            this.groupBox3.SuspendLayout();
            this.SuspendLayout();
            // 
            // groupBox4
            // 
            this.groupBox4.Controls.Add(this.textBox_StateMachineZ);
            this.groupBox4.Controls.Add(this.textBox_StateMachineY);
            this.groupBox4.Controls.Add(this.label30);
            this.groupBox4.Controls.Add(this.textBox_StateMachineX);
            this.groupBox4.Controls.Add(this.tb_LockPos);
            this.groupBox4.Controls.Add(this.label1);
            this.groupBox4.Controls.Add(this.tb_LockNum);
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
            this.groupBox4.Size = new System.Drawing.Size(784, 136);
            this.groupBox4.TabIndex = 76;
            this.groupBox4.TabStop = false;
            this.groupBox4.Text = "信息显示";
            // 
            // textBox_StateMachineZ
            // 
            this.textBox_StateMachineZ.Location = new System.Drawing.Point(296, 97);
            this.textBox_StateMachineZ.Name = "textBox_StateMachineZ";
            this.textBox_StateMachineZ.ReadOnly = true;
            this.textBox_StateMachineZ.Size = new System.Drawing.Size(121, 21);
            this.textBox_StateMachineZ.TabIndex = 38;
            // 
            // textBox_StateMachineY
            // 
            this.textBox_StateMachineY.Location = new System.Drawing.Point(296, 70);
            this.textBox_StateMachineY.Name = "textBox_StateMachineY";
            this.textBox_StateMachineY.ReadOnly = true;
            this.textBox_StateMachineY.Size = new System.Drawing.Size(121, 21);
            this.textBox_StateMachineY.TabIndex = 37;
            // 
            // label30
            // 
            this.label30.AutoSize = true;
            this.label30.Location = new System.Drawing.Point(328, 22);
            this.label30.Name = "label30";
            this.label30.Size = new System.Drawing.Size(53, 12);
            this.label30.TabIndex = 36;
            this.label30.Text = "轴状态机";
            // 
            // textBox_StateMachineX
            // 
            this.textBox_StateMachineX.Location = new System.Drawing.Point(296, 42);
            this.textBox_StateMachineX.Name = "textBox_StateMachineX";
            this.textBox_StateMachineX.ReadOnly = true;
            this.textBox_StateMachineX.Size = new System.Drawing.Size(121, 21);
            this.textBox_StateMachineX.TabIndex = 35;
            // 
            // tb_LockPos
            // 
            this.tb_LockPos.Location = new System.Drawing.Point(671, 96);
            this.tb_LockPos.Name = "tb_LockPos";
            this.tb_LockPos.ReadOnly = true;
            this.tb_LockPos.Size = new System.Drawing.Size(66, 21);
            this.tb_LockPos.TabIndex = 34;
            // 
            // label1
            // 
            this.label1.AutoSize = true;
            this.label1.Location = new System.Drawing.Point(599, 99);
            this.label1.Name = "label1";
            this.label1.Size = new System.Drawing.Size(59, 12);
            this.label1.TabIndex = 33;
            this.label1.Text = "锁存位置:";
            // 
            // tb_LockNum
            // 
            this.tb_LockNum.Location = new System.Drawing.Point(671, 69);
            this.tb_LockNum.Name = "tb_LockNum";
            this.tb_LockNum.ReadOnly = true;
            this.tb_LockNum.Size = new System.Drawing.Size(66, 21);
            this.tb_LockNum.TabIndex = 32;
            // 
            // tb_RemainCompare
            // 
            this.tb_RemainCompare.Location = new System.Drawing.Point(515, 96);
            this.tb_RemainCompare.Name = "tb_RemainCompare";
            this.tb_RemainCompare.ReadOnly = true;
            this.tb_RemainCompare.Size = new System.Drawing.Size(66, 21);
            this.tb_RemainCompare.TabIndex = 32;
            // 
            // tb_CurCompared
            // 
            this.tb_CurCompared.Location = new System.Drawing.Point(515, 69);
            this.tb_CurCompared.Name = "tb_CurCompared";
            this.tb_CurCompared.ReadOnly = true;
            this.tb_CurCompared.Size = new System.Drawing.Size(66, 21);
            this.tb_CurCompared.TabIndex = 32;
            // 
            // tb_CurCompareIndex
            // 
            this.tb_CurCompareIndex.Location = new System.Drawing.Point(515, 39);
            this.tb_CurCompareIndex.Name = "tb_CurCompareIndex";
            this.tb_CurCompareIndex.ReadOnly = true;
            this.tb_CurCompareIndex.Size = new System.Drawing.Size(66, 21);
            this.tb_CurCompareIndex.TabIndex = 32;
            // 
            // tb_RunState_X
            // 
            this.tb_RunState_X.Location = new System.Drawing.Point(220, 42);
            this.tb_RunState_X.Name = "tb_RunState_X";
            this.tb_RunState_X.ReadOnly = true;
            this.tb_RunState_X.Size = new System.Drawing.Size(66, 21);
            this.tb_RunState_X.TabIndex = 32;
            // 
            // tb_RunState_Z
            // 
            this.tb_RunState_Z.Location = new System.Drawing.Point(220, 96);
            this.tb_RunState_Z.Name = "tb_RunState_Z";
            this.tb_RunState_Z.ReadOnly = true;
            this.tb_RunState_Z.Size = new System.Drawing.Size(66, 21);
            this.tb_RunState_Z.TabIndex = 30;
            // 
            // label10
            // 
            this.label10.AutoSize = true;
            this.label10.Location = new System.Drawing.Point(599, 72);
            this.label10.Name = "label10";
            this.label10.Size = new System.Drawing.Size(59, 12);
            this.label10.TabIndex = 31;
            this.label10.Text = "锁存个数:";
            // 
            // label9
            // 
            this.label9.AutoSize = true;
            this.label9.Location = new System.Drawing.Point(431, 99);
            this.label9.Name = "label9";
            this.label9.Size = new System.Drawing.Size(83, 12);
            this.label9.TabIndex = 31;
            this.label9.Text = "剩余比较点数:";
            // 
            // tb_RunState_Y
            // 
            this.tb_RunState_Y.Location = new System.Drawing.Point(220, 70);
            this.tb_RunState_Y.Name = "tb_RunState_Y";
            this.tb_RunState_Y.ReadOnly = true;
            this.tb_RunState_Y.Size = new System.Drawing.Size(66, 21);
            this.tb_RunState_Y.TabIndex = 30;
            // 
            // label8
            // 
            this.label8.AutoSize = true;
            this.label8.Location = new System.Drawing.Point(443, 72);
            this.label8.Name = "label8";
            this.label8.Size = new System.Drawing.Size(71, 12);
            this.label8.TabIndex = 31;
            this.label8.Text = "已比较点数:";
            // 
            // label7
            // 
            this.label7.AutoSize = true;
            this.label7.Location = new System.Drawing.Point(431, 44);
            this.label7.Name = "label7";
            this.label7.Size = new System.Drawing.Size(83, 12);
            this.label7.TabIndex = 31;
            this.label7.Text = "当前比较位置:";
            // 
            // label14
            // 
            this.label14.AutoSize = true;
            this.label14.Location = new System.Drawing.Point(227, 22);
            this.label14.Name = "label14";
            this.label14.Size = new System.Drawing.Size(53, 12);
            this.label14.TabIndex = 31;
            this.label14.Text = "运动状态";
            // 
            // label6
            // 
            this.label6.AutoSize = true;
            this.label6.Location = new System.Drawing.Point(139, 22);
            this.label6.Name = "label6";
            this.label6.Size = new System.Drawing.Size(53, 12);
            this.label6.TabIndex = 20;
            this.label6.Text = "当前位置";
            // 
            // label5
            // 
            this.label5.AutoSize = true;
            this.label5.Location = new System.Drawing.Point(57, 21);
            this.label5.Name = "label5";
            this.label5.Size = new System.Drawing.Size(53, 12);
            this.label5.TabIndex = 19;
            this.label5.Text = "当前速度";
            // 
            // tb_CurrentVel_Z
            // 
            this.tb_CurrentVel_Z.Location = new System.Drawing.Point(139, 96);
            this.tb_CurrentVel_Z.Name = "tb_CurrentVel_Z";
            this.tb_CurrentVel_Z.Size = new System.Drawing.Size(72, 21);
            this.tb_CurrentVel_Z.TabIndex = 18;
            // 
            // tb_CurrentPos_Z
            // 
            this.tb_CurrentPos_Z.Location = new System.Drawing.Point(57, 96);
            this.tb_CurrentPos_Z.Name = "tb_CurrentPos_Z";
            this.tb_CurrentPos_Z.Size = new System.Drawing.Size(76, 21);
            this.tb_CurrentPos_Z.TabIndex = 17;
            // 
            // label4
            // 
            this.label4.AutoSize = true;
            this.label4.Location = new System.Drawing.Point(18, 99);
            this.label4.Name = "label4";
            this.label4.Size = new System.Drawing.Size(35, 12);
            this.label4.TabIndex = 16;
            this.label4.Text = "Z轴：";
            // 
            // tb_CurrentVel_Y
            // 
            this.tb_CurrentVel_Y.Location = new System.Drawing.Point(139, 69);
            this.tb_CurrentVel_Y.Name = "tb_CurrentVel_Y";
            this.tb_CurrentVel_Y.Size = new System.Drawing.Size(72, 21);
            this.tb_CurrentVel_Y.TabIndex = 15;
            // 
            // tb_CurrentPos_Y
            // 
            this.tb_CurrentPos_Y.Location = new System.Drawing.Point(57, 69);
            this.tb_CurrentPos_Y.Name = "tb_CurrentPos_Y";
            this.tb_CurrentPos_Y.Size = new System.Drawing.Size(76, 21);
            this.tb_CurrentPos_Y.TabIndex = 14;
            // 
            // label3
            // 
            this.label3.AutoSize = true;
            this.label3.Location = new System.Drawing.Point(18, 72);
            this.label3.Name = "label3";
            this.label3.Size = new System.Drawing.Size(35, 12);
            this.label3.TabIndex = 13;
            this.label3.Text = "Y轴：";
            // 
            // tb_CurrentVel_X
            // 
            this.tb_CurrentVel_X.Location = new System.Drawing.Point(139, 42);
            this.tb_CurrentVel_X.Name = "tb_CurrentVel_X";
            this.tb_CurrentVel_X.Size = new System.Drawing.Size(72, 21);
            this.tb_CurrentVel_X.TabIndex = 12;
            // 
            // tb_CurrentPos_X
            // 
            this.tb_CurrentPos_X.Location = new System.Drawing.Point(57, 42);
            this.tb_CurrentPos_X.Name = "tb_CurrentPos_X";
            this.tb_CurrentPos_X.Size = new System.Drawing.Size(76, 21);
            this.tb_CurrentPos_X.TabIndex = 11;
            // 
            // label2
            // 
            this.label2.AutoSize = true;
            this.label2.Location = new System.Drawing.Point(18, 45);
            this.label2.Name = "label2";
            this.label2.Size = new System.Drawing.Size(35, 12);
            this.label2.TabIndex = 8;
            this.label2.Text = "X轴：";
            // 
            // groupBox1
            // 
            this.groupBox1.Controls.Add(this.btn_Resetcmp);
            this.groupBox1.Controls.Add(this.btn_Setcompareconfig);
            this.groupBox1.Location = new System.Drawing.Point(12, 157);
            this.groupBox1.Name = "groupBox1";
            this.groupBox1.Size = new System.Drawing.Size(235, 105);
            this.groupBox1.TabIndex = 77;
            this.groupBox1.TabStop = false;
            this.groupBox1.Text = "高速一维位置比较";
            // 
            // btn_Resetcmp
            // 
            this.btn_Resetcmp.Location = new System.Drawing.Point(116, 46);
            this.btn_Resetcmp.Name = "btn_Resetcmp";
            this.btn_Resetcmp.Size = new System.Drawing.Size(100, 32);
            this.btn_Resetcmp.TabIndex = 79;
            this.btn_Resetcmp.Text = "复位比较器";
            this.btn_Resetcmp.UseVisualStyleBackColor = true;
            this.btn_Resetcmp.Click += new System.EventHandler(this.btn_Resetcmp_Click);
            // 
            // btn_Setcompareconfig
            // 
            this.btn_Setcompareconfig.Location = new System.Drawing.Point(10, 46);
            this.btn_Setcompareconfig.Name = "btn_Setcompareconfig";
            this.btn_Setcompareconfig.Size = new System.Drawing.Size(100, 32);
            this.btn_Setcompareconfig.TabIndex = 78;
            this.btn_Setcompareconfig.Text = "配置比较器";
            this.btn_Setcompareconfig.UseVisualStyleBackColor = true;
            this.btn_Setcompareconfig.Click += new System.EventHandler(this.btn_Setcompareconfig_Click);
            // 
            // groupBox2
            // 
            this.groupBox2.Controls.Add(this.btn_Resetlock);
            this.groupBox2.Controls.Add(this.btn_Setlock);
            this.groupBox2.Location = new System.Drawing.Point(257, 157);
            this.groupBox2.Name = "groupBox2";
            this.groupBox2.Size = new System.Drawing.Size(232, 105);
            this.groupBox2.TabIndex = 80;
            this.groupBox2.TabStop = false;
            this.groupBox2.Text = "高速锁存";
            // 
            // btn_Resetlock
            // 
            this.btn_Resetlock.Location = new System.Drawing.Point(112, 46);
            this.btn_Resetlock.Name = "btn_Resetlock";
            this.btn_Resetlock.Size = new System.Drawing.Size(100, 32);
            this.btn_Resetlock.TabIndex = 79;
            this.btn_Resetlock.Text = "复位锁存器";
            this.btn_Resetlock.UseVisualStyleBackColor = true;
            this.btn_Resetlock.Click += new System.EventHandler(this.btn_Resetlock_Click);
            // 
            // btn_Setlock
            // 
            this.btn_Setlock.Location = new System.Drawing.Point(6, 46);
            this.btn_Setlock.Name = "btn_Setlock";
            this.btn_Setlock.Size = new System.Drawing.Size(100, 32);
            this.btn_Setlock.TabIndex = 78;
            this.btn_Setlock.Text = "配置锁存器";
            this.btn_Setlock.UseVisualStyleBackColor = true;
            this.btn_Setlock.Click += new System.EventHandler(this.btn_Setlock_Click);
            // 
            // btn_Exit
            // 
            this.btn_Exit.Location = new System.Drawing.Point(551, 316);
            this.btn_Exit.Name = "btn_Exit";
            this.btn_Exit.Size = new System.Drawing.Size(77, 38);
            this.btn_Exit.TabIndex = 100;
            this.btn_Exit.Text = "退出程序";
            this.btn_Exit.UseVisualStyleBackColor = true;
            this.btn_Exit.Click += new System.EventHandler(this.btn_Exit_Click);
            // 
            // btn_Stop
            // 
            this.btn_Stop.Location = new System.Drawing.Point(229, 316);
            this.btn_Stop.Name = "btn_Stop";
            this.btn_Stop.Size = new System.Drawing.Size(77, 38);
            this.btn_Stop.TabIndex = 99;
            this.btn_Stop.Text = "停止";
            this.btn_Stop.UseVisualStyleBackColor = true;
            this.btn_Stop.Click += new System.EventHandler(this.btn_Stop_Click);
            // 
            // btn_Clearpos
            // 
            this.btn_Clearpos.Location = new System.Drawing.Point(390, 316);
            this.btn_Clearpos.Name = "btn_Clearpos";
            this.btn_Clearpos.Size = new System.Drawing.Size(77, 38);
            this.btn_Clearpos.TabIndex = 98;
            this.btn_Clearpos.Text = "指令清零";
            this.btn_Clearpos.UseVisualStyleBackColor = true;
            this.btn_Clearpos.Click += new System.EventHandler(this.btn_Clearpos_Click);
            // 
            // start
            // 
            this.start.Location = new System.Drawing.Point(68, 316);
            this.start.Name = "start";
            this.start.Size = new System.Drawing.Size(77, 38);
            this.start.TabIndex = 97;
            this.start.Text = "启动";
            this.start.UseVisualStyleBackColor = true;
            this.start.Click += new System.EventHandler(this.start_Click);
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
            this.groupBox3.Location = new System.Drawing.Point(513, 159);
            this.groupBox3.Name = "groupBox3";
            this.groupBox3.Size = new System.Drawing.Size(236, 147);
            this.groupBox3.TabIndex = 101;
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
            this.label32.Location = new System.Drawing.Point(19, 87);
            this.label32.Name = "label32";
            this.label32.Size = new System.Drawing.Size(59, 12);
            this.label32.TabIndex = 20;
            this.label32.Text = "总线状态:";
            // 
            // button_SoftwareReset
            // 
            this.button_SoftwareReset.Location = new System.Drawing.Point(127, 109);
            this.button_SoftwareReset.Name = "button_SoftwareReset";
            this.button_SoftwareReset.Size = new System.Drawing.Size(75, 30);
            this.button_SoftwareReset.TabIndex = 23;
            this.button_SoftwareReset.Text = "软件复位";
            this.button_SoftwareReset.UseVisualStyleBackColor = true;
            this.button_SoftwareReset.Click += new System.EventHandler(this.button_SoftwareReset_Click);
            // 
            // textBox_EthercatState
            // 
            this.textBox_EthercatState.Location = new System.Drawing.Point(84, 82);
            this.textBox_EthercatState.Name = "textBox_EthercatState";
            this.textBox_EthercatState.ReadOnly = true;
            this.textBox_EthercatState.Size = new System.Drawing.Size(121, 21);
            this.textBox_EthercatState.TabIndex = 21;
            // 
            // button_HardwareReset
            // 
            this.button_HardwareReset.Location = new System.Drawing.Point(18, 109);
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
            this.ClientSize = new System.Drawing.Size(826, 377);
            this.Controls.Add(this.groupBox3);
            this.Controls.Add(this.btn_Exit);
            this.Controls.Add(this.btn_Stop);
            this.Controls.Add(this.btn_Clearpos);
            this.Controls.Add(this.start);
            this.Controls.Add(this.groupBox2);
            this.Controls.Add(this.groupBox1);
            this.Controls.Add(this.groupBox4);
            this.Name = "Form1";
            this.Text = "高速一维位置比较+高速锁存";
            this.Load += new System.EventHandler(this.Form1_Load);
            this.groupBox4.ResumeLayout(false);
            this.groupBox4.PerformLayout();
            this.groupBox1.ResumeLayout(false);
            this.groupBox2.ResumeLayout(false);
            this.groupBox3.ResumeLayout(false);
            this.groupBox3.PerformLayout();
            this.ResumeLayout(false);

        }

        #endregion

        private System.Windows.Forms.GroupBox groupBox4;
        private System.Windows.Forms.TextBox tb_LockNum;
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
        private System.Windows.Forms.TextBox tb_LockPos;
        private System.Windows.Forms.Label label1;
        private System.Windows.Forms.GroupBox groupBox1;
        private System.Windows.Forms.Button btn_Resetcmp;
        private System.Windows.Forms.Button btn_Setcompareconfig;
        private System.Windows.Forms.GroupBox groupBox2;
        private System.Windows.Forms.Button btn_Resetlock;
        private System.Windows.Forms.Button btn_Setlock;
        private System.Windows.Forms.Button btn_Exit;
        private System.Windows.Forms.Button btn_Stop;
        private System.Windows.Forms.Button btn_Clearpos;
        private System.Windows.Forms.Button start;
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

