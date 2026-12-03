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

namespace 高速一维位置比较_高速锁存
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
            sRtn = LTDMC.nmc_set_axis_enable(usCardId, 2);

            timer1.Start();
        }

        private void btn_Setcompareconfig_Click(object sender, EventArgs e)
        {
            ushort usHcmp = 0;				//比较器号
            ushort usAxis = 0;				//关联轴号
            ushort usCmpMode = 5;			// 比较模式，5线性
            ushort usCmpSource = 1;			//比较位置源编码器
            ushort usCmpLogic = 0;			//有效电平： 0：低电平， 1：高电平
            int nTime = 100000;						//脉冲宽度，单位： us，取值范围： 1us~20s
            int nCmpPos = 10000;						//添加比较位置
            int nIncrement = 10000;					//设置高速比较线性模式参数，位置增量值
            int nCount = 4;							//设置高速比较线性模式参数，比较次数

           LTDMC.dmc_hcmp_set_mode(usCardId, usHcmp, usCmpMode);//配置比较器0  比较模式
           LTDMC.dmc_hcmp_set_config(usCardId, usHcmp, usAxis, usCmpSource, usCmpLogic, nTime);//配置比较器0关联轴0，比较源为辅助编码器计数器
           LTDMC.dmc_hcmp_add_point_unit(usCardId, usHcmp, nCmpPos);//配置比较器0  添加比较点位置
           LTDMC.dmc_hcmp_set_liner_unit(usCardId, usHcmp, nIncrement, nCount);//配置比较器0  设置线性比较参数  
        }



        private void btn_Resetcmp_Click(object sender, EventArgs e)
        {
            short sRtn = 0;
            sRtn = LTDMC.dmc_hcmp_clear_points(usCardId, 0);
        }

        private void btn_Setlock_Click(object sender, EventArgs e)
        {
            short sRtn = 0;
            ushort usLatch = 0;
            ushort usAxis = 0;
            ushort usLatchSource = 1;										 //锁存源，0：指令位置计数器，1：编码器计数器
            ushort usLatchMode = 1;										 //锁存模式，0：单次锁存，1：连续锁存，3：触发延时停止
            double dFilter = 0;
            ushort usLatchLogic = 1;	                                 //锁存信号的触发方式，0：下降沿锁存，1：上升沿锁存，2：双边沿锁存

            sRtn = LTDMC.dmc_ltc_set_mode(usCardId, usLatch, usLatchMode, usLatchLogic, dFilter);     //设置指定轴的LTC
            sRtn = LTDMC.dmc_ltc_set_source(usCardId, usLatch, usAxis, usLatchSource); //设置锁存方式	
            sRtn = LTDMC.dmc_ltc_reset(usCardId, usLatch);							 //复位锁存
        }

        private void btn_Resetlock_Click(object sender, EventArgs e)
        {
           LTDMC.dmc_ltc_reset(usCardId, 0);							 //复位锁存
        }

        private void start_Click(object sender, EventArgs e)
        {
            LTDMC.dmc_set_profile_unit(usCardId, 0, 0, 10000, 0.1, 0.1, 0);
            LTDMC.dmc_pmove_unit(usCardId, 0, 50000, 1);
        }

        private void btn_Stop_Click(object sender, EventArgs e)
        {
            LTDMC.dmc_emg_stop(usCardId); //停止
        }

        private void btn_Clearpos_Click(object sender, EventArgs e)
        {

            for (ushort i = 0; i <= 2; i++)
            {
                LTDMC.dmc_set_position_unit(usCardId, i, 0);//位置清零
            }
        }

        private void btn_Exit_Click(object sender, EventArgs e)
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
            LTDMC.dmc_get_position_unit(usCardId, 0, ref nCmdPosX);
            double nCmdPosY = 0;
            LTDMC.dmc_get_position_unit(usCardId, 1, ref nCmdPosY);
            double nCmdPosZ = 0;
            LTDMC.dmc_get_position_unit(usCardId, 2, ref nCmdPosZ);
            tb_CurrentPos_X.Text = nCmdPosX.ToString();
            tb_CurrentPos_Y.Text = nCmdPosY.ToString();
            tb_CurrentPos_Z.Text = nCmdPosZ.ToString();

            double dCurrentVelX = 0;
            double dCurrentVelY = 0;
            double dCurrentVelZ = 0;
            LTDMC.dmc_read_current_speed_unit(usCardId, 0, ref dCurrentVelX);
            LTDMC.dmc_read_current_speed_unit(usCardId, 1, ref dCurrentVelY);
            LTDMC.dmc_read_current_speed_unit(usCardId, 2, ref dCurrentVelZ);
            tb_CurrentVel_X.Text = dCurrentVelX.ToString();
            tb_CurrentVel_Y.Text = dCurrentVelY.ToString();
            tb_CurrentVel_Z.Text = dCurrentVelZ.ToString();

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

            if (LTDMC.dmc_check_done(usCardId, 2) == 0)
            {
                tb_RunState_Z.Text = "运动中";
            }
            else
            {
                tb_RunState_Z.Text = "停止中";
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

            LTDMC.nmc_get_axis_state_machine(usCardId, 2, ref usAxisStateMachine);
            switch (usAxisStateMachine)
            {
                case 0: textBox_StateMachineZ.Text = "轴处于未启动状态";
                    textBox_StateMachineZ.BackColor = Color.Red;
                    break;
                case 1:
                    textBox_StateMachineZ.Text = "轴处于启动禁止状态";
                    textBox_StateMachineZ.BackColor = Color.Red;
                    break;
                case 2:
                    textBox_StateMachineZ.Text = "轴处于准备启动状态";
                    textBox_StateMachineZ.BackColor = Color.Red;
                    break;
                case 3:
                    textBox_StateMachineZ.Text = "轴处于启动状态";
                    textBox_StateMachineZ.BackColor = Color.Red;
                    break;
                case 4:
                    textBox_StateMachineZ.Text = "轴处于操作使能状态";
                    textBox_StateMachineZ.BackColor = Color.Green;
                    break;
                case 5:
                    textBox_StateMachineZ.Text = "轴处于停止状态";
                    textBox_StateMachineZ.BackColor = Color.Red;
                    break;
                case 6:
                    textBox_StateMachineZ.Text = "轴处于错误触发状态";
                    textBox_StateMachineZ.BackColor = Color.Red;
                    break;
                case 7:
                    textBox_StateMachineZ.Text = "轴处于错误状态";
                    textBox_StateMachineZ.BackColor = Color.Red;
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


            ushort usHcmp = 0;
            int nRemainPoints = 0;
            double dCurPointPosX = 0;
            int nRunnedPoints = 0;
            LTDMC.dmc_hcmp_get_current_state_unit(usCardId, usHcmp, ref nRemainPoints, ref dCurPointPosX, ref nRunnedPoints);
            tb_RemainCompare.Text = nRemainPoints.ToString();
            tb_CurCompared.Text = nRunnedPoints.ToString();
            tb_CurCompareIndex.Text = dCurPointPosX.ToString();

            
            int nLatchNum = 0;
            LTDMC.dmc_ltc_get_number(usCardId, 0, 0,ref nLatchNum);
            tb_LockNum.Text = nLatchNum.ToString();

            double dLatchPos = 0;
            LTDMC.dmc_ltc_get_value_unit(usCardId, 0, 0, ref dLatchPos);
            tb_LockPos.Text = dLatchPos.ToString();

           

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
