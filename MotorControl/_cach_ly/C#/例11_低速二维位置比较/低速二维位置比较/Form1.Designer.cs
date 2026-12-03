namespace 低速二维位置比较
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
            this.btn_ClearPos = new System.Windows.Forms.Button();
            this.btn_Stop = new System.Windows.Forms.Button();
            this.groupBox2 = new System.Windows.Forms.GroupBox();
            this.panel1 = new System.Windows.Forms.Panel();
            this.label1 = new System.Windows.Forms.Label();
            this.label2 = new System.Windows.Forms.Label();
            this.panel2 = new System.Windows.Forms.Panel();
            this.groupBox4 = new System.Windows.Forms.GroupBox();
            this.textBox_StateMachineY = new System.Windows.Forms.TextBox();
            this.label30 = new System.Windows.Forms.Label();
            this.textBox_StateMachineX = new System.Windows.Forms.TextBox();
            this.label10 = new System.Windows.Forms.Label();
            this.label11 = new System.Windows.Forms.Label();
            this.label12 = new System.Windows.Forms.Label();
            this.tb_CurrentVel_Y = new System.Windows.Forms.TextBox();
            this.tb_RunState_X = new System.Windows.Forms.TextBox();
            this.label13 = new System.Windows.Forms.Label();
            this.tb_RunState_Y = new System.Windows.Forms.TextBox();
            this.tb_CurrentPos_Y = new System.Windows.Forms.TextBox();
            this.tb_CurrentVel_X = new System.Windows.Forms.TextBox();
            this.tb_CurrentPos_X = new System.Windows.Forms.TextBox();
            this.label14 = new System.Windows.Forms.Label();
            this.groupBox1 = new System.Windows.Forms.GroupBox();
            this.pictureBox2 = new System.Windows.Forms.PictureBox();
            this.btn_Esc = new System.Windows.Forms.Button();
            this.btn_SetOutbit_3 = new System.Windows.Forms.Button();
            this.btn_Start = new System.Windows.Forms.Button();
            this.timer1 = new System.Windows.Forms.Timer(this.components);
            this.groupBox3 = new System.Windows.Forms.GroupBox();
            this.richTextBox_Message = new System.Windows.Forms.RichTextBox();
            this.label32 = new System.Windows.Forms.Label();
            this.button_SoftwareReset = new System.Windows.Forms.Button();
            this.textBox_EthercatState = new System.Windows.Forms.TextBox();
            this.button_HardwareReset = new System.Windows.Forms.Button();
            this.groupBox2.SuspendLayout();
            this.groupBox4.SuspendLayout();
            this.groupBox1.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.pictureBox2)).BeginInit();
            this.groupBox3.SuspendLayout();
            this.SuspendLayout();
            // 
            // btn_ClearPos
            // 
            this.btn_ClearPos.Location = new System.Drawing.Point(356, 266);
            this.btn_ClearPos.Name = "btn_ClearPos";
            this.btn_ClearPos.Size = new System.Drawing.Size(75, 32);
            this.btn_ClearPos.TabIndex = 90;
            this.btn_ClearPos.Text = "指令清零";
            this.btn_ClearPos.UseVisualStyleBackColor = true;
            this.btn_ClearPos.Click += new System.EventHandler(this.btn_ClearPos_Click);
            // 
            // btn_Stop
            // 
            this.btn_Stop.Location = new System.Drawing.Point(170, 266);
            this.btn_Stop.Name = "btn_Stop";
            this.btn_Stop.Size = new System.Drawing.Size(57, 32);
            this.btn_Stop.TabIndex = 89;
            this.btn_Stop.Text = "停止";
            this.btn_Stop.UseVisualStyleBackColor = true;
            this.btn_Stop.Click += new System.EventHandler(this.btn_Stop_Click);
            // 
            // groupBox2
            // 
            this.groupBox2.Controls.Add(this.panel1);
            this.groupBox2.Controls.Add(this.label1);
            this.groupBox2.Controls.Add(this.label2);
            this.groupBox2.Controls.Add(this.panel2);
            this.groupBox2.Location = new System.Drawing.Point(437, 12);
            this.groupBox2.Name = "groupBox2";
            this.groupBox2.Size = new System.Drawing.Size(200, 127);
            this.groupBox2.TabIndex = 88;
            this.groupBox2.TabStop = false;
            this.groupBox2.Text = "IO状态";
            // 
            // panel1
            // 
            this.panel1.BackColor = System.Drawing.Color.Green;
            this.panel1.BorderStyle = System.Windows.Forms.BorderStyle.Fixed3D;
            this.panel1.Location = new System.Drawing.Point(21, 51);
            this.panel1.Name = "panel1";
            this.panel1.Size = new System.Drawing.Size(45, 30);
            this.panel1.TabIndex = 13;
            // 
            // label1
            // 
            this.label1.AutoSize = true;
            this.label1.Location = new System.Drawing.Point(19, 35);
            this.label1.Name = "label1";
            this.label1.Size = new System.Drawing.Size(47, 12);
            this.label1.TabIndex = 11;
            this.label1.Text = "输出口0";
            // 
            // label2
            // 
            this.label2.AutoSize = true;
            this.label2.Location = new System.Drawing.Point(95, 35);
            this.label2.Name = "label2";
            this.label2.Size = new System.Drawing.Size(47, 12);
            this.label2.TabIndex = 7;
            this.label2.Text = "输出口3";
            // 
            // panel2
            // 
            this.panel2.BackColor = System.Drawing.Color.Green;
            this.panel2.BorderStyle = System.Windows.Forms.BorderStyle.Fixed3D;
            this.panel2.Location = new System.Drawing.Point(97, 51);
            this.panel2.Name = "panel2";
            this.panel2.Size = new System.Drawing.Size(45, 30);
            this.panel2.TabIndex = 12;
            // 
            // groupBox4
            // 
            this.groupBox4.Controls.Add(this.textBox_StateMachineY);
            this.groupBox4.Controls.Add(this.label30);
            this.groupBox4.Controls.Add(this.textBox_StateMachineX);
            this.groupBox4.Controls.Add(this.label10);
            this.groupBox4.Controls.Add(this.label11);
            this.groupBox4.Controls.Add(this.label12);
            this.groupBox4.Controls.Add(this.tb_CurrentVel_Y);
            this.groupBox4.Controls.Add(this.tb_RunState_X);
            this.groupBox4.Controls.Add(this.label13);
            this.groupBox4.Controls.Add(this.tb_RunState_Y);
            this.groupBox4.Controls.Add(this.tb_CurrentPos_Y);
            this.groupBox4.Controls.Add(this.tb_CurrentVel_X);
            this.groupBox4.Controls.Add(this.tb_CurrentPos_X);
            this.groupBox4.Controls.Add(this.label14);
            this.groupBox4.Location = new System.Drawing.Point(5, 12);
            this.groupBox4.Name = "groupBox4";
            this.groupBox4.Size = new System.Drawing.Size(426, 127);
            this.groupBox4.TabIndex = 87;
            this.groupBox4.TabStop = false;
            this.groupBox4.Text = "信息显示";
            // 
            // textBox_StateMachineY
            // 
            this.textBox_StateMachineY.Location = new System.Drawing.Point(267, 74);
            this.textBox_StateMachineY.Name = "textBox_StateMachineY";
            this.textBox_StateMachineY.ReadOnly = true;
            this.textBox_StateMachineY.Size = new System.Drawing.Size(121, 21);
            this.textBox_StateMachineY.TabIndex = 37;
            // 
            // label30
            // 
            this.label30.AutoSize = true;
            this.label30.Location = new System.Drawing.Point(299, 26);
            this.label30.Name = "label30";
            this.label30.Size = new System.Drawing.Size(53, 12);
            this.label30.TabIndex = 36;
            this.label30.Text = "轴状态机";
            // 
            // textBox_StateMachineX
            // 
            this.textBox_StateMachineX.Location = new System.Drawing.Point(267, 46);
            this.textBox_StateMachineX.Name = "textBox_StateMachineX";
            this.textBox_StateMachineX.ReadOnly = true;
            this.textBox_StateMachineX.Size = new System.Drawing.Size(121, 21);
            this.textBox_StateMachineX.TabIndex = 35;
            // 
            // label10
            // 
            this.label10.AutoSize = true;
            this.label10.Location = new System.Drawing.Point(45, 26);
            this.label10.Name = "label10";
            this.label10.Size = new System.Drawing.Size(53, 12);
            this.label10.TabIndex = 20;
            this.label10.Text = "当前位置";
            // 
            // label11
            // 
            this.label11.AutoSize = true;
            this.label11.Location = new System.Drawing.Point(121, 26);
            this.label11.Name = "label11";
            this.label11.Size = new System.Drawing.Size(53, 12);
            this.label11.TabIndex = 19;
            this.label11.Text = "当前速度";
            // 
            // label12
            // 
            this.label12.AutoSize = true;
            this.label12.Location = new System.Drawing.Point(10, 77);
            this.label12.Name = "label12";
            this.label12.Size = new System.Drawing.Size(29, 12);
            this.label12.TabIndex = 13;
            this.label12.Text = "Y轴:";
            // 
            // tb_CurrentVel_Y
            // 
            this.tb_CurrentVel_Y.Location = new System.Drawing.Point(119, 74);
            this.tb_CurrentVel_Y.Name = "tb_CurrentVel_Y";
            this.tb_CurrentVel_Y.ReadOnly = true;
            this.tb_CurrentVel_Y.Size = new System.Drawing.Size(66, 21);
            this.tb_CurrentVel_Y.TabIndex = 30;
            // 
            // tb_RunState_X
            // 
            this.tb_RunState_X.Location = new System.Drawing.Point(195, 46);
            this.tb_RunState_X.Name = "tb_RunState_X";
            this.tb_RunState_X.ReadOnly = true;
            this.tb_RunState_X.Size = new System.Drawing.Size(66, 21);
            this.tb_RunState_X.TabIndex = 29;
            // 
            // label13
            // 
            this.label13.AutoSize = true;
            this.label13.Location = new System.Drawing.Point(10, 51);
            this.label13.Name = "label13";
            this.label13.Size = new System.Drawing.Size(29, 12);
            this.label13.TabIndex = 8;
            this.label13.Text = "X轴:";
            // 
            // tb_RunState_Y
            // 
            this.tb_RunState_Y.Location = new System.Drawing.Point(195, 77);
            this.tb_RunState_Y.Name = "tb_RunState_Y";
            this.tb_RunState_Y.ReadOnly = true;
            this.tb_RunState_Y.Size = new System.Drawing.Size(66, 21);
            this.tb_RunState_Y.TabIndex = 14;
            // 
            // tb_CurrentPos_Y
            // 
            this.tb_CurrentPos_Y.Location = new System.Drawing.Point(45, 73);
            this.tb_CurrentPos_Y.Name = "tb_CurrentPos_Y";
            this.tb_CurrentPos_Y.ReadOnly = true;
            this.tb_CurrentPos_Y.Size = new System.Drawing.Size(68, 21);
            this.tb_CurrentPos_Y.TabIndex = 15;
            // 
            // tb_CurrentVel_X
            // 
            this.tb_CurrentVel_X.Location = new System.Drawing.Point(119, 47);
            this.tb_CurrentVel_X.Name = "tb_CurrentVel_X";
            this.tb_CurrentVel_X.ReadOnly = true;
            this.tb_CurrentVel_X.Size = new System.Drawing.Size(66, 21);
            this.tb_CurrentVel_X.TabIndex = 31;
            // 
            // tb_CurrentPos_X
            // 
            this.tb_CurrentPos_X.Location = new System.Drawing.Point(45, 46);
            this.tb_CurrentPos_X.Name = "tb_CurrentPos_X";
            this.tb_CurrentPos_X.ReadOnly = true;
            this.tb_CurrentPos_X.Size = new System.Drawing.Size(68, 21);
            this.tb_CurrentPos_X.TabIndex = 16;
            // 
            // label14
            // 
            this.label14.AutoSize = true;
            this.label14.Location = new System.Drawing.Point(202, 26);
            this.label14.Name = "label14";
            this.label14.Size = new System.Drawing.Size(53, 12);
            this.label14.TabIndex = 21;
            this.label14.Text = "运动状态";
            // 
            // groupBox1
            // 
            this.groupBox1.Controls.Add(this.pictureBox2);
            this.groupBox1.Location = new System.Drawing.Point(643, 12);
            this.groupBox1.Name = "groupBox1";
            this.groupBox1.Size = new System.Drawing.Size(293, 265);
            this.groupBox1.TabIndex = 86;
            this.groupBox1.TabStop = false;
            this.groupBox1.Text = "轨迹图(XY)";
            // 
            // pictureBox2
            // 
            this.pictureBox2.Location = new System.Drawing.Point(10, 14);
            this.pictureBox2.Name = "pictureBox2";
            this.pictureBox2.Size = new System.Drawing.Size(277, 245);
            this.pictureBox2.TabIndex = 0;
            this.pictureBox2.TabStop = false;
            // 
            // btn_Esc
            // 
            this.btn_Esc.Location = new System.Drawing.Point(462, 266);
            this.btn_Esc.Name = "btn_Esc";
            this.btn_Esc.Size = new System.Drawing.Size(75, 32);
            this.btn_Esc.TabIndex = 83;
            this.btn_Esc.Text = "退出程序";
            this.btn_Esc.UseVisualStyleBackColor = true;
            this.btn_Esc.Click += new System.EventHandler(this.btn_Esc_Click);
            // 
            // btn_SetOutbit_3
            // 
            this.btn_SetOutbit_3.Location = new System.Drawing.Point(251, 266);
            this.btn_SetOutbit_3.Name = "btn_SetOutbit_3";
            this.btn_SetOutbit_3.Size = new System.Drawing.Size(75, 32);
            this.btn_SetOutbit_3.TabIndex = 84;
            this.btn_SetOutbit_3.Text = "输出口3设为低电平";
            this.btn_SetOutbit_3.UseVisualStyleBackColor = true;
            this.btn_SetOutbit_3.Click += new System.EventHandler(this.btn_SetOutbit_3_Click);
            // 
            // btn_Start
            // 
            this.btn_Start.Location = new System.Drawing.Point(83, 266);
            this.btn_Start.Name = "btn_Start";
            this.btn_Start.Size = new System.Drawing.Size(64, 32);
            this.btn_Start.TabIndex = 85;
            this.btn_Start.Text = "启动";
            this.btn_Start.UseVisualStyleBackColor = true;
            this.btn_Start.Click += new System.EventHandler(this.btn_Start_Click);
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
            this.groupBox3.Location = new System.Drawing.Point(5, 145);
            this.groupBox3.Name = "groupBox3";
            this.groupBox3.Size = new System.Drawing.Size(460, 87);
            this.groupBox3.TabIndex = 91;
            this.groupBox3.TabStop = false;
            this.groupBox3.Text = "复位及总线操作";
            // 
            // richTextBox_Message
            // 
            this.richTextBox_Message.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(224)))), ((int)(((byte)(224)))), ((int)(((byte)(224)))));
            this.richTextBox_Message.Location = new System.Drawing.Point(248, 20);
            this.richTextBox_Message.Name = "richTextBox_Message";
            this.richTextBox_Message.ReadOnly = true;
            this.richTextBox_Message.Size = new System.Drawing.Size(192, 53);
            this.richTextBox_Message.TabIndex = 24;
            this.richTextBox_Message.Text = "";
            // 
            // label32
            // 
            this.label32.AutoSize = true;
            this.label32.Location = new System.Drawing.Point(17, 25);
            this.label32.Name = "label32";
            this.label32.Size = new System.Drawing.Size(59, 12);
            this.label32.TabIndex = 20;
            this.label32.Text = "总线状态:";
            // 
            // button_SoftwareReset
            // 
            this.button_SoftwareReset.Location = new System.Drawing.Point(146, 47);
            this.button_SoftwareReset.Name = "button_SoftwareReset";
            this.button_SoftwareReset.Size = new System.Drawing.Size(75, 30);
            this.button_SoftwareReset.TabIndex = 23;
            this.button_SoftwareReset.Text = "软件复位";
            this.button_SoftwareReset.UseVisualStyleBackColor = true;
            this.button_SoftwareReset.Click += new System.EventHandler(this.button_SoftwareReset_Click);
            // 
            // textBox_EthercatState
            // 
            this.textBox_EthercatState.Location = new System.Drawing.Point(82, 20);
            this.textBox_EthercatState.Name = "textBox_EthercatState";
            this.textBox_EthercatState.ReadOnly = true;
            this.textBox_EthercatState.Size = new System.Drawing.Size(121, 21);
            this.textBox_EthercatState.TabIndex = 21;
            // 
            // button_HardwareReset
            // 
            this.button_HardwareReset.Location = new System.Drawing.Point(37, 47);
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
            this.ClientSize = new System.Drawing.Size(949, 324);
            this.Controls.Add(this.groupBox3);
            this.Controls.Add(this.btn_ClearPos);
            this.Controls.Add(this.btn_Stop);
            this.Controls.Add(this.groupBox2);
            this.Controls.Add(this.groupBox4);
            this.Controls.Add(this.groupBox1);
            this.Controls.Add(this.btn_Esc);
            this.Controls.Add(this.btn_SetOutbit_3);
            this.Controls.Add(this.btn_Start);
            this.Name = "Form1";
            this.Text = "低速二维位置比较";
            this.Load += new System.EventHandler(this.Form1_Load);
            this.groupBox2.ResumeLayout(false);
            this.groupBox2.PerformLayout();
            this.groupBox4.ResumeLayout(false);
            this.groupBox4.PerformLayout();
            this.groupBox1.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.pictureBox2)).EndInit();
            this.groupBox3.ResumeLayout(false);
            this.groupBox3.PerformLayout();
            this.ResumeLayout(false);

        }

        #endregion

        private System.Windows.Forms.Button btn_ClearPos;
        private System.Windows.Forms.Button btn_Stop;
        private System.Windows.Forms.GroupBox groupBox2;
        private System.Windows.Forms.Panel panel1;
        private System.Windows.Forms.Label label1;
        private System.Windows.Forms.Label label2;
        private System.Windows.Forms.Panel panel2;
        private System.Windows.Forms.GroupBox groupBox4;
        private System.Windows.Forms.Label label10;
        private System.Windows.Forms.Label label11;
        private System.Windows.Forms.Label label12;
        private System.Windows.Forms.TextBox tb_CurrentVel_Y;
        private System.Windows.Forms.TextBox tb_RunState_X;
        private System.Windows.Forms.Label label13;
        private System.Windows.Forms.TextBox tb_RunState_Y;
        private System.Windows.Forms.TextBox tb_CurrentPos_Y;
        private System.Windows.Forms.TextBox tb_CurrentVel_X;
        private System.Windows.Forms.TextBox tb_CurrentPos_X;
        private System.Windows.Forms.Label label14;
        private System.Windows.Forms.GroupBox groupBox1;
        private System.Windows.Forms.PictureBox pictureBox2;
        private System.Windows.Forms.Button btn_Esc;
        private System.Windows.Forms.Button btn_SetOutbit_3;
        private System.Windows.Forms.Button btn_Start;
        private System.Windows.Forms.Timer timer1;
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

