using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using csLTDMC;
using System.Threading;

namespace 手轮运动
{
    public partial class Form1 : Form
    {
        private ushort usCardNum = 0;
        public Form1()
        {
            InitializeComponent();
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            short sNum = LTDMC.dmc_board_init();//获取卡数量
            if (sNum <= 0 || sNum > 8)
            {
                MessageBox.Show("初始卡失败!", "出错");
            }
            ushort usNum = 0;
            ushort[] arrusCardList = new ushort[8];
            uint[] arrunCardTypes = new uint[8];
            short sRtn = LTDMC.dmc_get_CardInfList(ref usNum, arrunCardTypes, arrusCardList);
            if (sRtn != 0)
            {
                MessageBox.Show("获取卡信息失败!");
            }
            usCardNum = arrusCardList[0];         
            timer1.Start();
            // 使能对应轴    
            sRtn = LTDMC.nmc_set_axis_enable(usCardNum, GetAxis());
        }  

        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            // 失能对应轴
            short sRtn = 0;
            sRtn = LTDMC.nmc_set_axis_disable(usCardNum, GetAxis());
      
            timer1.Stop();
            LTDMC.dmc_board_close();
        }

        private ushort GetAxis()
        {
            ushort usAxis = 0;
            if (radioButton_AxisX.Checked)
            {
                usAxis = 0;
            }
            else if (radioButton_AxisY.Checked)
            {
                usAxis = 1;
            }
            else if (radioButton_AxisZ.Checked)
            {
                usAxis = 2;
            }
            else if (radioButton_AxisU.Checked)
            {
                usAxis = 3;
            }
            return usAxis;
        }
        private ushort GetMode()
        {
            ushort usMode = 0;
            if (radioButton_PulseMode.Checked)
            {
                usMode = 0;
            }
            else if (radioButton_PulseDir.Checked)
            {
                usMode = 1;
            }
            return usMode;
        }   

        private void button_Start_Click(object sender, EventArgs e)
        {
            LTDMC.dmc_set_handwheel_inmode(usCardNum, GetAxis(), GetMode(), decimal.ToInt32(numericUpDown_MpgRadio.Value), 0);//设置手轮控制方式
            LTDMC.dmc_handwheel_move(usCardNum, GetAxis());//启动手轮控制
        }

        private void button_Stop_Click(object sender, EventArgs e)
        {
            LTDMC.dmc_emg_stop(usCardNum);//急停
        }

        private void button_Exit_Click(object sender, EventArgs e)
        {
            this.Close();
        }

        private void timer1_Tick(object sender, EventArgs e)
        {
            int nPos = LTDMC.dmc_get_position(usCardNum, GetAxis());
            texBox_CurrentPos.Text = nPos.ToString();      
         
            double dSpeed = LTDMC.dmc_read_current_speed(usCardNum, GetAxis());
            texBox_CurrentVel.Text = dSpeed.ToString();

            short sState = LTDMC.dmc_check_done(usCardNum, GetAxis());
            if (sState == 0)
                texBox_RunState.Text = "运动中";
            else
                texBox_RunState.Text = "停止";

            // 读取指定轴状态机
            ushort usAxisStateMachine = 0;
            LTDMC.nmc_get_axis_state_machine(usCardNum, GetAxis(), ref usAxisStateMachine);
            switch (usAxisStateMachine)
            {
                case 0: textBox_StateMachine.Text = "轴处于未启动状态";
                    textBox_StateMachine.BackColor = Color.Red;
                    break;
                case 1:
                    textBox_StateMachine.Text = "轴处于启动禁止状态";
                    textBox_StateMachine.BackColor = Color.Red;
                    break;
                case 2:
                    textBox_StateMachine.Text = "轴处于准备启动状态";
                    textBox_StateMachine.BackColor = Color.Red;
                    break;
                case 3:
                    textBox_StateMachine.Text = "轴处于启动状态";
                    textBox_StateMachine.BackColor = Color.Red;
                    break;
                case 4:
                    textBox_StateMachine.Text = "轴处于操作使能状态";
                    textBox_StateMachine.BackColor = Color.Green;
                    break;
                case 5:
                    textBox_StateMachine.Text = "轴处于停止状态";
                    textBox_StateMachine.BackColor = Color.Red;
                    break;
                case 6:
                    textBox_StateMachine.Text = "轴处于错误触发状态";
                    textBox_StateMachine.BackColor = Color.Red;
                    break;
                case 7:
                    textBox_StateMachine.Text = "轴处于错误状态";
                    textBox_StateMachine.BackColor = Color.Red;
                    break;
            };

            //读取总线状态
            ushort usErrorCode = 0;
            LTDMC.nmc_get_errcode(usCardNum, 2, ref usErrorCode);
            if (usErrorCode == 0)
            {
                textBox_EthercatState.Text = "EtherCAT总线正常";
                textBox_EthercatState.BackColor = Color.Green;
            }
            else
            {
                textBox_EthercatState.Text = "EtherCAT总线出错";
                textBox_EthercatState.BackColor = Color.Red;
            }
      
        }

        private void button_HardwareReset_Click(object sender, EventArgs e)
        {
            richTextBox_Message.Text = "";
            richTextBox_Message.AppendText("请勿操作，总线卡硬件复位进行中……" + "\n");
            button_HardwareReset.Enabled = false;
            button_SoftwareReset.Enabled = false;
            //Application.DoEvents();
            LTDMC.dmc_board_reset();
            LTDMC.dmc_board_close();
            for (int i = 0; i < 15; i++)//总线卡硬件复位耗时15s左右
            {
                Application.DoEvents();
                Thread.Sleep(1000);
            }
            LTDMC.dmc_board_init();
            richTextBox_Message.AppendText("总线卡硬件复位完成,请确认总线状态");
            button_HardwareReset.Enabled = true;
            button_SoftwareReset.Enabled = true;
            button_HardwareReset.Focus();
        }

        private void button_SoftwareReset_Click(object sender, EventArgs e)
        {
            richTextBox_Message.Text = "";
            richTextBox_Message.AppendText("请勿操作，总线卡软件复位进行中……" + "\n");
            button_HardwareReset.Enabled = false;
            button_SoftwareReset.Enabled = false;
            //Application.DoEvents();
            LTDMC.dmc_soft_reset(usCardNum);
            LTDMC.dmc_board_close();
            for (int i = 0; i < 15; i++)//总线卡软件复位耗时15s左右
            {
                Application.DoEvents();
                Thread.Sleep(1000);
            }
            LTDMC.dmc_board_init();
            richTextBox_Message.AppendText("总线卡软件复位完成,请确认总线状态");
            button_SoftwareReset.Enabled = true;
            button_HardwareReset.Enabled = true;
            button_HardwareReset.Focus();
        }

     }
 }

