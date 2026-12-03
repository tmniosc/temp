using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using csLTDMC;
using System.Threading;

namespace 低速一维位置比较
{
    public partial class Form1 : Form
    {

        private ushort usCardId = 0;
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
            usCardId = arrusCardList[0];

            sRtn = LTDMC.nmc_set_axis_enable(usCardId, 0);
            sRtn = LTDMC.nmc_set_axis_enable(usCardId, 1);

            timer1.Start();
        }

        private void btn_Start_Click(object sender, EventArgs e)
        {
            ushort usAxisx = 0;
            ushort usAxisY = 1;
            ushort usDir = 1;//比较方向1：大于等于
            ushort usCycle = 300;//电平翻转持续周期数
            ushort usLevel = 0;//比较输口电平
            ushort usBitno = 0; //比较输出口号

            LTDMC.dmc_compare_clear_points(usCardId, usAxisx);//清除比较点
            LTDMC.dmc_compare_clear_points(usCardId, usAxisY);//清除比较点
            LTDMC.dmc_compare_set_config(usCardId, usAxisx, 1, 0);//设置比较器，单轴位置比较使能，比较源指令位置
            LTDMC.dmc_compare_set_config(usCardId, usAxisY, 1, 0);//设置比较器，单轴位置比较使能，比较源指令位置
            LTDMC.dmc_compare_add_point_cycle_unit(usCardId, usAxisx, 1000, usDir, usBitno, usCycle, usLevel);//添加比较点 
            usBitno = 3; //比较输出口号
            usCycle = 0;//电平保持
            usLevel = 1;//比较输出口
            LTDMC.dmc_compare_add_point_cycle_unit(usCardId, usAxisY, 1000, usDir, usBitno, usCycle, usLevel);//添加比较点 
            LTDMC.dmc_set_profile_unit(usCardId, usAxisx, 0, 1000, 0.1, 0.1, 0);
            LTDMC.dmc_set_profile_unit(usCardId, usAxisY, 0, 1000, 0.1, 0.1, 0);
            LTDMC.dmc_pmove_unit(usCardId, usAxisx, 2000, 1);
            LTDMC.dmc_pmove_unit(usCardId, usAxisY, 2000, 1);
        }

        private void btn_Stop_Click(object sender, EventArgs e)
        {
            LTDMC.dmc_stop(usCardId, 0, 1);
            LTDMC.dmc_stop(usCardId, 1, 1);

        }

        private void btn_SetOutbit_3_Click(object sender, EventArgs e)
        {
            LTDMC.dmc_write_outbit(usCardId, 3, 0);
        }

        private void btn_ClearPos_Click(object sender, EventArgs e)
        {
            LTDMC.dmc_set_position_unit(usCardId, 0, 0);
            LTDMC.dmc_set_position_unit(usCardId, 1, 0);
        }

        private void btn_Esc_Click(object sender, EventArgs e)
        {
            LTDMC.nmc_set_axis_disable(0, 0);
            LTDMC.nmc_set_axis_disable(0, 1);
            LTDMC.nmc_set_axis_disable(0, 2);

            LTDMC.dmc_board_close();
            timer1.Stop();
            this.Close();
        }

        private void timer1_Tick(object sender, EventArgs e)
        {
            double nCmdPosX = 0;
            LTDMC.dmc_get_position_unit(usCardId, 0,ref nCmdPosX);
            double nCmdPosY = 0;
            LTDMC.dmc_get_position_unit(usCardId, 1,ref nCmdPosY);
            tb_CurrentPos_X.Text = nCmdPosX.ToString();
            tb_CurrentPos_Y.Text = nCmdPosY.ToString();

            double dCurrentVelX = 0;
            double dCurrentVelY = 0;
            LTDMC.dmc_read_current_speed_unit(usCardId, 0, ref dCurrentVelX);
            LTDMC.dmc_read_current_speed_unit(usCardId, 1, ref dCurrentVelY);

            tb_CurrentVel_X.Text = dCurrentVelX.ToString();
            tb_CurrentVel_Y.Text = dCurrentVelY.ToString();


            if (LTDMC.dmc_check_done(usCardId, 0) == 0)
            {
                tb_RunState_X.Text = "运动中";
            }
            else
            {
                tb_RunState_X.Text = "停止中";
            }

            if (LTDMC.dmc_check_done(usCardId, 1) == 0)
            {
                tb_RunState_Y.Text = "运动中";
            }
            else
            {
                tb_RunState_Y.Text = "停止中";
            }



            if (LTDMC.dmc_read_outbit(usCardId, 0) == 0)
            {
                panel1.BackColor = Color.Green;
            }
            else
            {
                panel1.BackColor = Color.Red;
            }
            if (LTDMC.dmc_read_outbit(usCardId, 3) == 0)
            {
                panel2.BackColor = Color.Green;
            }
            else
            {
                panel2.BackColor = Color.Red;
            }


            ushort usAxisStateMachine = 0;
            LTDMC.nmc_get_axis_state_machine(usCardId, 0, ref usAxisStateMachine);
            switch (usAxisStateMachine)
            {
                case 0: textBox_StateMachineX.Text = "轴处于未启动状态";
                    textBox_StateMachineX.BackColor = Color.Red;
                    break;
                case 1:
                    textBox_StateMachineX.Text = "轴处于启动禁止状态";
                    textBox_StateMachineX.BackColor = Color.Red;
                    break;
                case 2:
                    textBox_StateMachineX.Text = "轴处于准备启动状态";
                    textBox_StateMachineX.BackColor = Color.Red;
                    break;
                case 3:
                    textBox_StateMachineX.Text = "轴处于启动状态";
                    textBox_StateMachineX.BackColor = Color.Red;
                    break;
                case 4:
                    textBox_StateMachineX.Text = "轴处于操作使能状态";
                    textBox_StateMachineX.BackColor = Color.Green;
                    break;
                case 5:
                    textBox_StateMachineX.Text = "轴处于停止状态";
                    textBox_StateMachineX.BackColor = Color.Red;
                    break;
                case 6:
                    textBox_StateMachineX.Text = "轴处于错误触发状态";
                    textBox_StateMachineX.BackColor = Color.Red;
                    break;
                case 7:
                    textBox_StateMachineX.Text = "轴处于错误状态";
                    textBox_StateMachineX.BackColor = Color.Red;
                    break;
            };


            LTDMC.nmc_get_axis_state_machine(usCardId, 1, ref usAxisStateMachine);
            switch (usAxisStateMachine)
            {
                case 0: textBox_StateMachineX.Text = "轴处于未启动状态";
                    textBox_StateMachineY.BackColor = Color.Red;
                    break;
                case 1:
                    textBox_StateMachineY.Text = "轴处于启动禁止状态";
                    textBox_StateMachineY.BackColor = Color.Red;
                    break;
                case 2:
                    textBox_StateMachineY.Text = "轴处于准备启动状态";
                    textBox_StateMachineY.BackColor = Color.Red;
                    break;
                case 3:
                    textBox_StateMachineY.Text = "轴处于启动状态";
                    textBox_StateMachineY.BackColor = Color.Red;
                    break;
                case 4:
                    textBox_StateMachineY.Text = "轴处于操作使能状态";
                    textBox_StateMachineY.BackColor = Color.Green;
                    break;
                case 5:
                    textBox_StateMachineY.Text = "轴处于停止状态";
                    textBox_StateMachineY.BackColor = Color.Red;
                    break;
                case 6:
                    textBox_StateMachineY.Text = "轴处于错误触发状态";
                    textBox_StateMachineY.BackColor = Color.Red;
                    break;
                case 7:
                    textBox_StateMachineY.Text = "轴处于错误状态";
                    textBox_StateMachineY.BackColor = Color.Red;
                    break;
            };

            //读取总线状态
            ushort usErrorCode = 0;
            LTDMC.nmc_get_errcode(usCardId, 2, ref usErrorCode);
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
            LTDMC.dmc_soft_reset(usCardId);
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
