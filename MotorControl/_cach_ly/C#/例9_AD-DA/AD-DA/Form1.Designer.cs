namespace AD_DA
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
            this.groupBox4 = new System.Windows.Forms.GroupBox();
            this.textBox_DANum = new System.Windows.Forms.TextBox();
            this.label17 = new System.Windows.Forms.Label();
            this.textBox_ADNum = new System.Windows.Forms.TextBox();
            this.label18 = new System.Windows.Forms.Label();
            this.label10 = new System.Windows.Forms.Label();
            this.button_SetADControl = new System.Windows.Forms.Button();
            this.groupBox2 = new System.Windows.Forms.GroupBox();
            this.label4 = new System.Windows.Forms.Label();
            this.label2 = new System.Windows.Forms.Label();
            this.button_SetDA1 = new System.Windows.Forms.Button();
            this.label3 = new System.Windows.Forms.Label();
            this.label1 = new System.Windows.Forms.Label();
            this.textBox_DA0 = new System.Windows.Forms.TextBox();
            this.textBox_DA1 = new System.Windows.Forms.TextBox();
            this.button_SetDA0 = new System.Windows.Forms.Button();
            this.textBox_AD3 = new System.Windows.Forms.TextBox();
            this.label35 = new System.Windows.Forms.Label();
            this.textBox_AD2 = new System.Windows.Forms.TextBox();
            this.label32 = new System.Windows.Forms.Label();
            this.textBox_AD1 = new System.Windows.Forms.TextBox();
            this.label34 = new System.Windows.Forms.Label();
            this.label33 = new System.Windows.Forms.Label();
            this.textBox_AD0 = new System.Windows.Forms.TextBox();
            this.groupBox1 = new System.Windows.Forms.GroupBox();
            this.label9 = new System.Windows.Forms.Label();
            this.label8 = new System.Windows.Forms.Label();
            this.label6 = new System.Windows.Forms.Label();
            this.label5 = new System.Windows.Forms.Label();
            this.groupBox3 = new System.Windows.Forms.GroupBox();
            this.richTextBox_Message = new System.Windows.Forms.RichTextBox();
            this.label7 = new System.Windows.Forms.Label();
            this.button_SoftwareReset = new System.Windows.Forms.Button();
            this.textBox_EthercatState = new System.Windows.Forms.TextBox();
            this.button_HardwareReset = new System.Windows.Forms.Button();
            this.button_Exit = new System.Windows.Forms.Button();
            this.groupBox4.SuspendLayout();
            this.groupBox2.SuspendLayout();
            this.groupBox1.SuspendLayout();
            this.groupBox3.SuspendLayout();
            this.SuspendLayout();
            // 
            // timer1
            // 
            this.timer1.Tick += new System.EventHandler(this.timer1_Tick);
            // 
            // groupBox4
            // 
            this.groupBox4.Controls.Add(this.textBox_DANum);
            this.groupBox4.Controls.Add(this.label17);
            this.groupBox4.Controls.Add(this.textBox_ADNum);
            this.groupBox4.Controls.Add(this.label18);
            this.groupBox4.Location = new System.Drawing.Point(203, 12);
            this.groupBox4.Name = "groupBox4";
            this.groupBox4.Size = new System.Drawing.Size(249, 74);
            this.groupBox4.TabIndex = 119;
            this.groupBox4.TabStop = false;
            this.groupBox4.Text = "EtherCAT AD/DA";
            // 
            // textBox_DANum
            // 
            this.textBox_DANum.Location = new System.Drawing.Point(115, 44);
            this.textBox_DANum.Name = "textBox_DANum";
            this.textBox_DANum.ReadOnly = true;
            this.textBox_DANum.Size = new System.Drawing.Size(81, 21);
            this.textBox_DANum.TabIndex = 1;
            // 
            // label17
            // 
            this.label17.AutoSize = true;
            this.label17.Location = new System.Drawing.Point(20, 50);
            this.label17.Name = "label17";
            this.label17.Size = new System.Drawing.Size(89, 12);
            this.label17.TabIndex = 0;
            this.label17.Text = "EtherCAT DA数:";
            // 
            // textBox_ADNum
            // 
            this.textBox_ADNum.Location = new System.Drawing.Point(115, 18);
            this.textBox_ADNum.Name = "textBox_ADNum";
            this.textBox_ADNum.ReadOnly = true;
            this.textBox_ADNum.Size = new System.Drawing.Size(81, 21);
            this.textBox_ADNum.TabIndex = 1;
            // 
            // label18
            // 
            this.label18.AutoSize = true;
            this.label18.Location = new System.Drawing.Point(20, 24);
            this.label18.Name = "label18";
            this.label18.Size = new System.Drawing.Size(89, 12);
            this.label18.TabIndex = 0;
            this.label18.Text = "EtherCAT AD数:";
            // 
            // label10
            // 
            this.label10.AutoSize = true;
            this.label10.Location = new System.Drawing.Point(229, 268);
            this.label10.Name = "label10";
            this.label10.Size = new System.Drawing.Size(197, 48);
            this.label10.TabIndex = 123;
            this.label10.Text = "本模拟量例程为DMC-E5032总线卡\r\n连接一个EM06AX-E1 EtherCAT模\r\n拟量模块，配置OK后点击下面按钮，\r\n设置AD/DA控制模式";
            // 
            // button_SetADControl
            // 
            this.button_SetADControl.Location = new System.Drawing.Point(214, 333);
            this.button_SetADControl.Name = "button_SetADControl";
            this.button_SetADControl.Size = new System.Drawing.Size(98, 31);
            this.button_SetADControl.TabIndex = 122;
            this.button_SetADControl.Text = "设置ADControl";
            this.button_SetADControl.UseVisualStyleBackColor = true;
            this.button_SetADControl.Click += new System.EventHandler(this.button_SetADControl_Click);
            // 
            // groupBox2
            // 
            this.groupBox2.Controls.Add(this.label4);
            this.groupBox2.Controls.Add(this.label2);
            this.groupBox2.Controls.Add(this.button_SetDA1);
            this.groupBox2.Controls.Add(this.label3);
            this.groupBox2.Controls.Add(this.label1);
            this.groupBox2.Controls.Add(this.textBox_DA0);
            this.groupBox2.Controls.Add(this.textBox_DA1);
            this.groupBox2.Controls.Add(this.button_SetDA0);
            this.groupBox2.Location = new System.Drawing.Point(12, 171);
            this.groupBox2.Name = "groupBox2";
            this.groupBox2.Size = new System.Drawing.Size(177, 193);
            this.groupBox2.TabIndex = 121;
            this.groupBox2.TabStop = false;
            this.groupBox2.Text = "模拟量输出";
            // 
            // label4
            // 
            this.label4.AutoSize = true;
            this.label4.Location = new System.Drawing.Point(139, 112);
            this.label4.Name = "label4";
            this.label4.Size = new System.Drawing.Size(11, 12);
            this.label4.TabIndex = 123;
            this.label4.Text = "V";
            // 
            // label2
            // 
            this.label2.AutoSize = true;
            this.label2.Location = new System.Drawing.Point(139, 31);
            this.label2.Name = "label2";
            this.label2.Size = new System.Drawing.Size(11, 12);
            this.label2.TabIndex = 122;
            this.label2.Text = "V";
            // 
            // button_SetDA1
            // 
            this.button_SetDA1.Location = new System.Drawing.Point(54, 136);
            this.button_SetDA1.Name = "button_SetDA1";
            this.button_SetDA1.Size = new System.Drawing.Size(79, 31);
            this.button_SetDA1.TabIndex = 121;
            this.button_SetDA1.Text = "设置DA1输出";
            this.button_SetDA1.UseVisualStyleBackColor = true;
            this.button_SetDA1.Click += new System.EventHandler(this.button_SetDA1_Click);
            // 
            // label3
            // 
            this.label3.AutoSize = true;
            this.label3.Location = new System.Drawing.Point(19, 112);
            this.label3.Name = "label3";
            this.label3.Size = new System.Drawing.Size(29, 12);
            this.label3.TabIndex = 120;
            this.label3.Text = "DA1:";
            // 
            // label1
            // 
            this.label1.AutoSize = true;
            this.label1.Location = new System.Drawing.Point(19, 31);
            this.label1.Name = "label1";
            this.label1.Size = new System.Drawing.Size(29, 12);
            this.label1.TabIndex = 119;
            this.label1.Text = "DA0:";
            // 
            // textBox_DA0
            // 
            this.textBox_DA0.Location = new System.Drawing.Point(54, 28);
            this.textBox_DA0.Name = "textBox_DA0";
            this.textBox_DA0.Size = new System.Drawing.Size(79, 21);
            this.textBox_DA0.TabIndex = 99;
            this.textBox_DA0.Text = "5";
            // 
            // textBox_DA1
            // 
            this.textBox_DA1.Location = new System.Drawing.Point(54, 108);
            this.textBox_DA1.Name = "textBox_DA1";
            this.textBox_DA1.Size = new System.Drawing.Size(79, 21);
            this.textBox_DA1.TabIndex = 101;
            this.textBox_DA1.Text = "3";
            // 
            // button_SetDA0
            // 
            this.button_SetDA0.Location = new System.Drawing.Point(54, 55);
            this.button_SetDA0.Name = "button_SetDA0";
            this.button_SetDA0.Size = new System.Drawing.Size(79, 31);
            this.button_SetDA0.TabIndex = 114;
            this.button_SetDA0.Text = "设置DA0输出";
            this.button_SetDA0.UseVisualStyleBackColor = true;
            this.button_SetDA0.Click += new System.EventHandler(this.button_SetDA0_Click);
            // 
            // textBox_AD3
            // 
            this.textBox_AD3.Location = new System.Drawing.Point(54, 116);
            this.textBox_AD3.Name = "textBox_AD3";
            this.textBox_AD3.ReadOnly = true;
            this.textBox_AD3.Size = new System.Drawing.Size(79, 21);
            this.textBox_AD3.TabIndex = 105;
            // 
            // label35
            // 
            this.label35.AutoSize = true;
            this.label35.Location = new System.Drawing.Point(19, 121);
            this.label35.Name = "label35";
            this.label35.Size = new System.Drawing.Size(29, 12);
            this.label35.TabIndex = 104;
            this.label35.Text = "AD3:";
            // 
            // textBox_AD2
            // 
            this.textBox_AD2.Location = new System.Drawing.Point(54, 85);
            this.textBox_AD2.Name = "textBox_AD2";
            this.textBox_AD2.ReadOnly = true;
            this.textBox_AD2.Size = new System.Drawing.Size(79, 21);
            this.textBox_AD2.TabIndex = 103;
            // 
            // label32
            // 
            this.label32.AutoSize = true;
            this.label32.Location = new System.Drawing.Point(19, 91);
            this.label32.Name = "label32";
            this.label32.Size = new System.Drawing.Size(29, 12);
            this.label32.TabIndex = 102;
            this.label32.Text = "AD2:";
            // 
            // textBox_AD1
            // 
            this.textBox_AD1.Location = new System.Drawing.Point(54, 53);
            this.textBox_AD1.Name = "textBox_AD1";
            this.textBox_AD1.ReadOnly = true;
            this.textBox_AD1.Size = new System.Drawing.Size(79, 21);
            this.textBox_AD1.TabIndex = 101;
            // 
            // label34
            // 
            this.label34.AutoSize = true;
            this.label34.Location = new System.Drawing.Point(19, 57);
            this.label34.Name = "label34";
            this.label34.Size = new System.Drawing.Size(29, 12);
            this.label34.TabIndex = 100;
            this.label34.Text = "AD1:";
            // 
            // label33
            // 
            this.label33.AutoSize = true;
            this.label33.Location = new System.Drawing.Point(19, 25);
            this.label33.Name = "label33";
            this.label33.Size = new System.Drawing.Size(29, 12);
            this.label33.TabIndex = 98;
            this.label33.Text = "AD0:";
            // 
            // textBox_AD0
            // 
            this.textBox_AD0.Location = new System.Drawing.Point(54, 21);
            this.textBox_AD0.Name = "textBox_AD0";
            this.textBox_AD0.ReadOnly = true;
            this.textBox_AD0.Size = new System.Drawing.Size(79, 21);
            this.textBox_AD0.TabIndex = 99;
            // 
            // groupBox1
            // 
            this.groupBox1.Controls.Add(this.label9);
            this.groupBox1.Controls.Add(this.label8);
            this.groupBox1.Controls.Add(this.label6);
            this.groupBox1.Controls.Add(this.label5);
            this.groupBox1.Controls.Add(this.textBox_AD0);
            this.groupBox1.Controls.Add(this.label33);
            this.groupBox1.Controls.Add(this.label34);
            this.groupBox1.Controls.Add(this.textBox_AD1);
            this.groupBox1.Controls.Add(this.label32);
            this.groupBox1.Controls.Add(this.textBox_AD2);
            this.groupBox1.Controls.Add(this.label35);
            this.groupBox1.Controls.Add(this.textBox_AD3);
            this.groupBox1.Location = new System.Drawing.Point(12, 12);
            this.groupBox1.Name = "groupBox1";
            this.groupBox1.Size = new System.Drawing.Size(177, 150);
            this.groupBox1.TabIndex = 120;
            this.groupBox1.TabStop = false;
            this.groupBox1.Text = "模拟量输入";
            // 
            // label9
            // 
            this.label9.AutoSize = true;
            this.label9.Location = new System.Drawing.Point(139, 120);
            this.label9.Name = "label9";
            this.label9.Size = new System.Drawing.Size(11, 12);
            this.label9.TabIndex = 126;
            this.label9.Text = "V";
            // 
            // label8
            // 
            this.label8.AutoSize = true;
            this.label8.Location = new System.Drawing.Point(139, 87);
            this.label8.Name = "label8";
            this.label8.Size = new System.Drawing.Size(11, 12);
            this.label8.TabIndex = 125;
            this.label8.Text = "V";
            // 
            // label6
            // 
            this.label6.AutoSize = true;
            this.label6.Location = new System.Drawing.Point(139, 55);
            this.label6.Name = "label6";
            this.label6.Size = new System.Drawing.Size(11, 12);
            this.label6.TabIndex = 124;
            this.label6.Text = "V";
            // 
            // label5
            // 
            this.label5.AutoSize = true;
            this.label5.Location = new System.Drawing.Point(139, 23);
            this.label5.Name = "label5";
            this.label5.Size = new System.Drawing.Size(11, 12);
            this.label5.TabIndex = 123;
            this.label5.Text = "V";
            // 
            // groupBox3
            // 
            this.groupBox3.Controls.Add(this.richTextBox_Message);
            this.groupBox3.Controls.Add(this.label7);
            this.groupBox3.Controls.Add(this.button_SoftwareReset);
            this.groupBox3.Controls.Add(this.textBox_EthercatState);
            this.groupBox3.Controls.Add(this.button_HardwareReset);
            this.groupBox3.Location = new System.Drawing.Point(203, 103);
            this.groupBox3.Name = "groupBox3";
            this.groupBox3.Size = new System.Drawing.Size(249, 156);
            this.groupBox3.TabIndex = 124;
            this.groupBox3.TabStop = false;
            this.groupBox3.Text = "复位及总线操作";
            // 
            // richTextBox_Message
            // 
            this.richTextBox_Message.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(224)))), ((int)(((byte)(224)))), ((int)(((byte)(224)))));
            this.richTextBox_Message.Location = new System.Drawing.Point(26, 85);
            this.richTextBox_Message.Name = "richTextBox_Message";
            this.richTextBox_Message.ReadOnly = true;
            this.richTextBox_Message.Size = new System.Drawing.Size(192, 53);
            this.richTextBox_Message.TabIndex = 24;
            this.richTextBox_Message.Text = "";
            // 
            // label7
            // 
            this.label7.AutoSize = true;
            this.label7.Location = new System.Drawing.Point(16, 25);
            this.label7.Name = "label7";
            this.label7.Size = new System.Drawing.Size(59, 12);
            this.label7.TabIndex = 20;
            this.label7.Text = "总线状态:";
            // 
            // button_SoftwareReset
            // 
            this.button_SoftwareReset.Location = new System.Drawing.Point(145, 47);
            this.button_SoftwareReset.Name = "button_SoftwareReset";
            this.button_SoftwareReset.Size = new System.Drawing.Size(75, 30);
            this.button_SoftwareReset.TabIndex = 23;
            this.button_SoftwareReset.Text = "软件复位";
            this.button_SoftwareReset.UseVisualStyleBackColor = true;
            this.button_SoftwareReset.Click += new System.EventHandler(this.button_SoftwareReset_Click);
            // 
            // textBox_EthercatState
            // 
            this.textBox_EthercatState.Location = new System.Drawing.Point(81, 20);
            this.textBox_EthercatState.Name = "textBox_EthercatState";
            this.textBox_EthercatState.ReadOnly = true;
            this.textBox_EthercatState.Size = new System.Drawing.Size(121, 21);
            this.textBox_EthercatState.TabIndex = 21;
            // 
            // button_HardwareReset
            // 
            this.button_HardwareReset.Location = new System.Drawing.Point(36, 47);
            this.button_HardwareReset.Name = "button_HardwareReset";
            this.button_HardwareReset.Size = new System.Drawing.Size(75, 30);
            this.button_HardwareReset.TabIndex = 22;
            this.button_HardwareReset.Text = "硬件复位";
            this.button_HardwareReset.UseVisualStyleBackColor = true;
            this.button_HardwareReset.Click += new System.EventHandler(this.button_HardwareReset_Click);
            // 
            // button_Exit
            // 
            this.button_Exit.Location = new System.Drawing.Point(339, 333);
            this.button_Exit.Name = "button_Exit";
            this.button_Exit.Size = new System.Drawing.Size(98, 31);
            this.button_Exit.TabIndex = 122;
            this.button_Exit.Text = "退出程序";
            this.button_Exit.UseVisualStyleBackColor = true;
            this.button_Exit.Click += new System.EventHandler(this.button_Exit_Click);
            // 
            // Form1
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 12F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(473, 386);
            this.Controls.Add(this.groupBox3);
            this.Controls.Add(this.label10);
            this.Controls.Add(this.groupBox2);
            this.Controls.Add(this.button_Exit);
            this.Controls.Add(this.button_SetADControl);
            this.Controls.Add(this.groupBox1);
            this.Controls.Add(this.groupBox4);
            this.Name = "Form1";
            this.Text = "AD-DA";
            this.Load += new System.EventHandler(this.Form1_Load);
            this.groupBox4.ResumeLayout(false);
            this.groupBox4.PerformLayout();
            this.groupBox2.ResumeLayout(false);
            this.groupBox2.PerformLayout();
            this.groupBox1.ResumeLayout(false);
            this.groupBox1.PerformLayout();
            this.groupBox3.ResumeLayout(false);
            this.groupBox3.PerformLayout();
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion

        private System.Windows.Forms.Timer timer1;
        private System.Windows.Forms.GroupBox groupBox4;
        private System.Windows.Forms.TextBox textBox_DANum;
        private System.Windows.Forms.Label label17;
        private System.Windows.Forms.TextBox textBox_ADNum;
        private System.Windows.Forms.Label label18;
        private System.Windows.Forms.GroupBox groupBox2;
        private System.Windows.Forms.TextBox textBox_DA0;
        private System.Windows.Forms.TextBox textBox_DA1;
        private System.Windows.Forms.Button button_SetDA0;
        private System.Windows.Forms.Label label3;
        private System.Windows.Forms.Label label1;
        private System.Windows.Forms.TextBox textBox_AD3;
        private System.Windows.Forms.Label label35;
        private System.Windows.Forms.TextBox textBox_AD2;
        private System.Windows.Forms.Label label32;
        private System.Windows.Forms.TextBox textBox_AD1;
        private System.Windows.Forms.Label label34;
        private System.Windows.Forms.Label label33;
        private System.Windows.Forms.TextBox textBox_AD0;
        private System.Windows.Forms.GroupBox groupBox1;
        private System.Windows.Forms.Button button_SetDA1;
        private System.Windows.Forms.Label label4;
        private System.Windows.Forms.Label label2;
        private System.Windows.Forms.Label label9;
        private System.Windows.Forms.Label label8;
        private System.Windows.Forms.Label label6;
        private System.Windows.Forms.Label label5;
        private System.Windows.Forms.Button button_SetADControl;
        private System.Windows.Forms.Label label10;
        private System.Windows.Forms.GroupBox groupBox3;
        private System.Windows.Forms.RichTextBox richTextBox_Message;
        private System.Windows.Forms.Label label7;
        private System.Windows.Forms.Button button_SoftwareReset;
        private System.Windows.Forms.TextBox textBox_EthercatState;
        private System.Windows.Forms.Button button_HardwareReset;
        private System.Windows.Forms.Button button_Exit;
    }
}

