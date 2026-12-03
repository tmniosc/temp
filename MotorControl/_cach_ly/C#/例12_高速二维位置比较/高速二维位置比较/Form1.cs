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

namespace 高速二维位置比较
{
    public partial class Form1 : Form
    {
        private ushort usCardId = 0;

        public Form1()
        {
            InitializeComponent();

            loadGrid(posdata);
            posdata.Rows[0].Cells[1].Value = 0;
            posdata.Rows[0].Cells[2].Value = 1000;
            posdata.Rows[1].Cells[1].Value = 0;
            posdata.Rows[1].Cells[2].Value = 2000;
            posdata.Rows[2].Cells[1].Value = 1000;
            posdata.Rows[2].Cells[2].Value = 3000;
            posdata.Rows[3].Cells[1].Value = 2000;
            posdata.Rows[3].Cells[2].Value = 3000;
            posdata.Rows[4].Cells[1].Value = 3000;
            posdata.Rows[4].Cells[2].Value = 2000;
            posdata.Rows[5].Cells[1].Value = 3000;
            posdata.Rows[5].Cells[2].Value = 1000;
            posdata.Rows[6].Cells[1].Value = 2000;
            posdata.Rows[6].Cells[2].Value = 0;
            posdata.Rows[7].Cells[1].Value = 1000;
            posdata.Rows[7].Cells[2].Value = 0;  
            
        }
        private void Form1_Load(object sender, EventArgs e)
        {
            short snum = LTDMC.dmc_board_init();//获取卡数量
            if (snum <= 0 || snum > 8)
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
        private void loadGrid(DataGridView dgv)
        {

            List<string> configType = new List<string>();

            int nAxisNum = 2;
            ///生成表头
            DataGridViewColumn column = new DataGridViewTextBoxColumn();

            column.HeaderText = "编号";

            column.DefaultCellStyle.BackColor = SystemColors.Control;

            column.Width -= 40;

            column.SortMode = DataGridViewColumnSortMode.NotSortable;

            //设置对齐

            column.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;

            column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;

            int width = dgv.Width - column.Width - 25;

            dgv.Columns.Insert(0, column);

            column = new DataGridViewTextBoxColumn();

            column.HeaderText = "X比较点";

            column.Width = width / nAxisNum;

            column.SortMode = DataGridViewColumnSortMode.NotSortable;

            //设置对齐
            column.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;

            column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;

            dgv.Columns.Insert(1, column);

            column = new DataGridViewTextBoxColumn();

            column.HeaderText = "Y比较点";

            column.Width = width / nAxisNum;

            column.SortMode = DataGridViewColumnSortMode.NotSortable;

            //设置对齐
            column.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;

            column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;

            dgv.Columns.Insert(2, column);

            


            dgv.Rows.Clear();

            dgv.DataSource = null;

            DataGridViewRow dataRow = new DataGridViewRow();
            //行名
            DataGridViewTextBoxCell childcCell = new DataGridViewTextBoxCell();

            childcCell.Value = "1";

            dataRow.Cells.Add(childcCell);

            for (int i = 0; i < nAxisNum; i++)
            {
                childcCell = new DataGridViewTextBoxCell();
                childcCell.Value = 0;
                dataRow.Cells.Add(childcCell);
            }

            dgv.Rows.Add(dataRow);

            DataGridViewRow dataRow2 = new DataGridViewRow();
            //行名
            DataGridViewTextBoxCell childcCell2 = new DataGridViewTextBoxCell();

            childcCell2.Value = "2";

            dataRow2.Cells.Add(childcCell2);

            for (int i = 0; i < nAxisNum; i++)
            {
                childcCell2 = new DataGridViewTextBoxCell();
                childcCell2.Value = 0;
                dataRow2.Cells.Add(childcCell2);
            }

            dgv.Rows.Add(dataRow2);

            DataGridViewRow dataRow3 = new DataGridViewRow();
            //行名
            DataGridViewTextBoxCell childcCell3 = new DataGridViewTextBoxCell();

            childcCell3.Value = "3";

            dataRow3.Cells.Add(childcCell3);

            for (int i = 0; i < nAxisNum; i++)
            {
                childcCell3 = new DataGridViewTextBoxCell();
                childcCell3.Value = "0";
                dataRow3.Cells.Add(childcCell3);
            }

            dgv.Rows.Add(dataRow3);

            DataGridViewRow dataRow4 = new DataGridViewRow();
            //行名
            DataGridViewTextBoxCell childcCell4 = new DataGridViewTextBoxCell();

            childcCell4.Value = "4";

            dataRow4.Cells.Add(childcCell4);

            for (int i = 0; i < nAxisNum; i++)
            {
                childcCell4 = new DataGridViewTextBoxCell();
                childcCell4.Value = "0";
                dataRow4.Cells.Add(childcCell4);
            }

            dgv.Rows.Add(dataRow4);

            DataGridViewRow dataRow5 = new DataGridViewRow();
            //行名
            DataGridViewTextBoxCell childcCell5 = new DataGridViewTextBoxCell();

            childcCell5.Value = "5";

            dataRow5.Cells.Add(childcCell5);

            for (int i = 0; i < nAxisNum; i++)
            {
                childcCell5 = new DataGridViewTextBoxCell();
                childcCell5.Value = "0";
                dataRow5.Cells.Add(childcCell5);
            }

            dgv.Rows.Add(dataRow5);

            DataGridViewRow dataRow6 = new DataGridViewRow();
            //行名
            DataGridViewTextBoxCell childcCell6 = new DataGridViewTextBoxCell();

            childcCell6.Value = "6";

            dataRow6.Cells.Add(childcCell6);

            for (int i = 0; i < nAxisNum; i++)
            {
                childcCell6 = new DataGridViewTextBoxCell();
                childcCell6.Value = "0";
                dataRow6.Cells.Add(childcCell6);
            }

            dgv.Rows.Add(dataRow6);

            DataGridViewRow dataRow7 = new DataGridViewRow();
            //行名
            DataGridViewTextBoxCell childcCell7 = new DataGridViewTextBoxCell();

            childcCell7.Value = "7";

            dataRow7.Cells.Add(childcCell7);

            for (int i = 0; i < nAxisNum; i++)
            {
                childcCell7 = new DataGridViewTextBoxCell();
                childcCell7.Value = "0";
                dataRow7.Cells.Add(childcCell7);
            }

            dgv.Rows.Add(dataRow7);

            DataGridViewRow dataRow8 = new DataGridViewRow();
            //行名
            DataGridViewTextBoxCell childcCell8 = new DataGridViewTextBoxCell();

            childcCell8.Value = "8";

            dataRow8.Cells.Add(childcCell8);

            for (int i = 0; i < nAxisNum; i++)
            {
                childcCell8 = new DataGridViewTextBoxCell();
                childcCell8.Value = "0";
                dataRow8.Cells.Add(childcCell8);
            }

            dgv.Rows.Add(dataRow8);

            dgv.ClearSelection();//清除选中*/

        }



        private void btn_Comaddpoint_Click(object sender, EventArgs e)
        {
            short sRtn = 0;
            ushort usHcmp = 0;
            ushort usBitno = 2; //比较输出口号

            sRtn = LTDMC.dmc_hcmp_2d_add_point_unit(usCardId, usHcmp, 0, 1000, usBitno);   //添加第一个比较区域:A
            sRtn = LTDMC.dmc_hcmp_2d_add_point_unit(usCardId, usHcmp, 0, 2000, usBitno);   //添加第二个比较区域:B
            sRtn = LTDMC.dmc_hcmp_2d_add_point_unit(usCardId, usHcmp, 1000, 3000, usBitno);   //添加第三个比较区域:C
            sRtn = LTDMC.dmc_hcmp_2d_add_point_unit(usCardId, usHcmp, 2000, 3000, usBitno);   //添加第三个比较区域:D
            sRtn = LTDMC.dmc_hcmp_2d_add_point_unit(usCardId, usHcmp, 3000, 2000, usBitno);   //添加第三个比较区域:E
            sRtn = LTDMC.dmc_hcmp_2d_add_point_unit(usCardId, usHcmp, 3000, 1000, usBitno);   //添加第三个比较区域:F
            sRtn = LTDMC.dmc_hcmp_2d_add_point_unit(usCardId, usHcmp, 2000, 0, usBitno);   //添加第三个比较区域:G
            sRtn = LTDMC.dmc_hcmp_2d_add_point_unit(usCardId, usHcmp, 1000, 0, usBitno);   //添加第三个比较区域:H

            posdata.Rows[0].Cells[1].Value = 0;
            posdata.Rows[0].Cells[2].Value = 1000;
            posdata.Rows[1].Cells[1].Value = 0;
            posdata.Rows[1].Cells[2].Value = 2000;
            posdata.Rows[2].Cells[1].Value = 1000;
            posdata.Rows[2].Cells[2].Value = 3000;
            posdata.Rows[3].Cells[1].Value = 2000;
            posdata.Rows[3].Cells[2].Value = 3000;
            posdata.Rows[4].Cells[1].Value = 3000;
            posdata.Rows[4].Cells[2].Value = 2000;
            posdata.Rows[5].Cells[1].Value = 3000;
            posdata.Rows[5].Cells[2].Value = 1000;
            posdata.Rows[6].Cells[1].Value = 2000;
            posdata.Rows[6].Cells[2].Value = 0;
            posdata.Rows[7].Cells[1].Value = 1000;
            posdata.Rows[7].Cells[2].Value = 0;       
        }

        private void btn_Compareenanble_Click(object sender, EventArgs e)
        {
            ushort usHcmp = 0;
            short sRtn = 0;
            sRtn = LTDMC.dmc_hcmp_2d_set_enable(usCardId, usHcmp, 1);//比较器使能
        }

        private void btn_Comparestop_Click(object sender, EventArgs e)
        {
            ushort usHcmp = 0;
            short sRtn = 0;
            sRtn = LTDMC.dmc_hcmp_2d_set_enable(usCardId, usHcmp, 0);//比较器禁止
        }

        private void btn_Comclearpoint_Click(object sender, EventArgs e)
        {
            LTDMC.dmc_hcmp_2d_clear_points(usCardId, 0);
        }

        private void btn_Forceoutput_Click(object sender, EventArgs e)
        {
            ushort usHcmp = 0;
            short sRtn = 0;
            double dDuty = 0.5;                     //PWM输出占空比
            int nFreq = 2;                        //PWM输出频率
            ushort usPortNum = 2;                //输出端口号
            ushort usPwmNum = 10;                //输出PWM脉冲个数

            sRtn = LTDMC.dmc_hcmp_2d_set_pwmoutput(usCardId, usHcmp, 1, dDuty, nFreq, usPwmNum);
            sRtn = LTDMC.dmc_hcmp_2d_force_output(usCardId, usHcmp, usPortNum);
        }

        private void btn_Forceoutputcancle_Click(object sender, EventArgs e)
        {
            ushort usHcmp = 0;
            short sRtn = 0;
            double dDuty = 0.5;                     //PWM输出占空比
            int nFreq = 2;                        //PWM输出频率
            ushort usPortNum = 2;                //输出端口号
            ushort usPwmNum = 10;                //输出PWM脉冲个数

            sRtn = LTDMC.dmc_hcmp_2d_set_pwmoutput(usCardId, usHcmp, 0, dDuty, nFreq, usPwmNum);
            sRtn = LTDMC.dmc_hcmp_2d_force_output(usCardId, usHcmp, usPortNum);
        }

        private void btn_Setcompareconfig_Click(object sender, EventArgs e)
        {
            short sRtn = 0;
            ushort usHcmp = 0;
            ushort usCmpMode = 0;                  //比较输出模式：进入误差带后触发
            ushort usAxisX = 0;                    //X轴轴号
            ushort usCmpSourceX = 0;             //X轴比较源：指令位置
            ushort usAxisY = 1;                   //Y轴轴号
            ushort usCmpSourceY = 0;             //Y轴比较源：指令位置
            int nError = 50;                      //误差带：50pulse
            ushort usCmpLogic = 0;                //输出有效电平：低电平
            int nTime = 2000;                  //输出脉冲宽度：200us


            sRtn = LTDMC.dmc_hcmp_2d_clear_points(usCardId, usHcmp);//清除比较点
            sRtn = LTDMC.dmc_hcmp_2d_set_config_unit(usCardId, usHcmp, usCmpMode, usAxisX, usCmpSourceX,nError, usAxisY, usCmpSourceY, nError, usCmpLogic, nTime);//配置比较器
         
        }

        private void start_Click(object sender, EventArgs e)
        {
            ushort usAxisX = 0, usAxisY = 1, usAxisZ = 2;
            ushort usAxisNum = 3;
            ushort[] arrusAxisList = new ushort[] { usAxisX, usAxisY, usAxisZ };
            ushort usCrd = 0;


            //位置清零
            LTDMC.dmc_set_position_unit(usCardId, usAxisX, 0);
            LTDMC.dmc_set_position_unit(usCardId, usAxisY, 0);
            LTDMC.dmc_set_position_unit(usCardId, usAxisZ, 0);


            LTDMC.dmc_conti_open_list(usCardId, usCrd, usAxisNum, arrusAxisList);    // 打开缓冲区
            //设置插补速度曲线
            LTDMC.dmc_set_vector_profile_unit(usCardId, usCrd, 0, 2000, 0.1, 0.1, 0);

            //  LTDMC.dmc_conti_set_lookahead_mode(_CardID, crd, 1, 200, 30, 2000 * 1000);//设置前瞻 decimal.ToDouble(MaxVel.Value)


            LTDMC.dmc_conti_line_unit(usCardId, usCrd, usAxisNum, arrusAxisList, new double[] { 0, 0, 0 }, 1, 0);
            LTDMC.dmc_conti_line_unit(usCardId, usCrd, usAxisNum, arrusAxisList, new double[] { 0, 2000, 0 }, 1, 0);     // AB 段      
            LTDMC.dmc_conti_arc_move_radius_unit(usCardId, usCrd, usAxisNum, arrusAxisList, new double[] { 1000, 3000, 0 }, 1000, 0, 0, 1, 0);//BC段
            LTDMC.dmc_conti_line_unit(usCardId, usCrd, usAxisNum, arrusAxisList, new double[] { 2000, 3000, 0 }, 1, 0); //CD段         
            LTDMC.dmc_conti_arc_move_radius_unit(usCardId, usCrd, usAxisNum, arrusAxisList, new double[] { 3000, 2000, 0 }, 1000, 0, 0, 1, 0);//DE段
            LTDMC.dmc_conti_line_unit(usCardId, usCrd, usAxisNum, arrusAxisList, new double[] { 3000, 1000, 0 }, 1, 0);//EF段
            LTDMC.dmc_conti_arc_move_center_unit(usCardId, usCrd, usAxisNum, arrusAxisList, new double[] { 2000, 0, 0 }, new double[] { 2000, 1000, 0 }, 0, 0, 1, 0);//FG段
            LTDMC.dmc_conti_line_unit(usCardId, usCrd, usAxisNum, arrusAxisList, new double[] { 0, 0, 0 }, 1, 0);//GH段

            LTDMC.dmc_conti_start_list(usCardId, usCrd);
            LTDMC.dmc_conti_close_list(usCardId, usCrd);


        }

        private void btn_Stop_Click(object sender, EventArgs e)
        {
            short sRtn = 0;
            sRtn = LTDMC.dmc_emg_stop(usCardId); //停止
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
            ushort usHcmp = 0;
            int nRemainPoints = 0;
            int dCurPointPosX = 0;
            int dCurPointPosY = 0;
            int nRunnedPoints = 0;
            ushort usCurState = 0;

            LTDMC.dmc_hcmp_2d_get_current_state(usCardId, usHcmp, ref nRemainPoints, ref dCurPointPosX, ref dCurPointPosY, ref nRunnedPoints, ref usCurState);

            tb_RemainCompare.Text = nRemainPoints.ToString();
            tb_CurCompared.Text = nRunnedPoints.ToString();

            if (usCurState == 1)
            {
                tb_CompareStatus.Text = "正在输出";
            }
            else
            {
                tb_CompareStatus.Text = "输出完成";
            }


            tb_CurCompareIndex.Text = dCurPointPosX.ToString() + "," + dCurPointPosY.ToString();



          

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
