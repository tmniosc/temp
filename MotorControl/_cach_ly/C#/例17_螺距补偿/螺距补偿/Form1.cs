using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using csLTDMC;
using System.Drawing.Drawing2D;
using System.Threading;

namespace 螺距补偿
{
    public partial class Form1 : Form
    {
        private ushort usCardNum = 0;
        private List<PointF> arrPonitList = new List<PointF>();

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

            sRtn = LTDMC.nmc_set_axis_enable(usCardNum, 0);
            sRtn = LTDMC.nmc_set_axis_enable(usCardNum, 1);
            sRtn = LTDMC.nmc_set_axis_enable(usCardNum, 2);


            DrawPosImage();
        }

        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            LTDMC.dmc_board_close();
        }

 
        private void DrawPosImage()
        {
            int nWidth = pictureBox1.Width;
            int nHeight = pictureBox1.Height;
            //
            Bitmap bm = new Bitmap(nWidth, nHeight);
            //
            Graphics g = Graphics.FromImage(bm);
            Matrix matrix = new Matrix(1, 0, 0, -1, 0, nHeight);
            g.Transform = matrix;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            //网格绘制
            Pen pen = new Pen(Color.Black);
            g.DrawLine(pen, new Point(0, nHeight / 3), new Point(nWidth, nHeight / 3));
            g.DrawLine(pen, new Point(nWidth / 2, 0), new Point(nWidth / 2, nHeight));
            //
            SolidBrush brush = new SolidBrush(Color.Black);
            g.ResetTransform();
            g.DrawString("0", this.Font, brush, nWidth / 2 + 5, nHeight * 2 / 3 + 5);
            g.Transform = matrix;
            //
            pen = new Pen(Color.Green);
            pen.DashPattern = new float[] { 3f, 5f };
            int n = (int)((nWidth / 2) / 50);
            for (int i = 0; i < n; i++)
            {
                int fX = (i + 1) * 50 + nWidth / 2;
                g.DrawLine(pen, new Point(fX, 0), new Point(fX, nHeight));
                //
                g.ResetTransform();
                string txt = ((i + 1) * 2000).ToString();
                g.DrawString(txt, this.Font, brush, fX - 15, nHeight * 2 / 3 + 5);
                g.Transform = matrix;
            }
            for (int i = 0; i < n; i++)
            {
                int fX = nWidth / 2 - (i + 1) * 50;
                g.DrawLine(pen, new Point(fX, 0), new Point(fX, nHeight));
                //
                g.ResetTransform();
                string txt = (-(i + 1) * 2000).ToString();
                g.DrawString(txt, this.Font, brush, fX - 20, nHeight * 2 / 3 + 5);
                g.Transform = matrix;
            }
            n = (int)((nHeight * 2 / 3) / 50);
            for (int i = 0; i < n; i++)
            {
                int fY = (i + 1) * 50 + nHeight / 3;
                g.DrawLine(pen, new Point(0, fY), new Point(nWidth, fY));
                //
                g.ResetTransform();
                string txt = ((i + 1) * 2000).ToString();
                g.DrawString(txt, this.Font, brush, nWidth / 2 + 5, nHeight - fY - 5);
                g.Transform = matrix;
            }
            n = (int)((nHeight / 3) / 50);
            for (int i = 0; i < n; i++)
            {
                int fY = nHeight / 3 - (i + 1) * 50;
                g.DrawLine(pen, new Point(0, fY), new Point(nWidth, fY));
                //
                g.ResetTransform();
                string txt = (-(i + 1) * 2000).ToString();
                g.DrawString(txt, this.Font, brush, nWidth / 2 + 5, nHeight - fY - 5);
                g.Transform = matrix;
            }
            //轨迹绘制
            pen = new Pen(Color.Red);
            float fXRadio = 2000f / 50f;
            float fYRadio = 2000f / 50f;
            for (int i = 0; i < arrPonitList.Count; i++)
            {
                if (i > 0)
                {
                    g.DrawLine(pen, new PointF(arrPonitList[i].X / fXRadio + nWidth / 2, arrPonitList[i].Y / fYRadio + nHeight / 3), new PointF(arrPonitList[i - 1].X / fXRadio + nWidth / 2, arrPonitList[i - 1].Y / fYRadio + nHeight / 3));
                }
            }
            //
            DrawMarkPoint(g, 1000, 0, "start");
            DrawMarkPoint(g, 5000, 0, "end");          


            g.Dispose();
            //
            pictureBox1.Image = bm;
        }
        private void DrawMarkPoint(Graphics g, double x, double y, string txt)
        {
            int nWidth = pictureBox1.Width;
            int nHeight = pictureBox1.Height;
            float fXRadio = 2000f / 50f;
            float fYRadio = 2000f / 50f;
            float fX = (float)(x / fXRadio + nWidth / 2);
            float fY = (float)(y / fYRadio + nHeight / 3);
            g.FillEllipse(new SolidBrush(Color.Blue), new RectangleF(fX - 2f, fY - 2f, 4f, 4f));
            //
            Matrix matrix = g.Transform;
            g.ResetTransform();
            g.DrawString(txt, this.Font, new SolidBrush(Color.Blue), fX, nHeight - fY);
            g.Transform = matrix;
        }        

        private void button_SetPichCompensation_Click(object sender, EventArgs e)
        {
            ushort usAxisX = 0;
            ushort usEnable, usCount;
            Int32 nStartPos, nLength;
            usEnable = 1;                    //设置螺距补偿使能
            usCount = 8;                      //螺距补偿点数
            nStartPos = 1000;               //补偿的起始位置
            nLength = 4000;                 //补偿的长度
            double[] arrdComPosi = new double[] { 3, 10, 14, 8, 7, -1, -6, -4, 10, 10 }; // 正方向运动时，各点位置需要补偿的脉冲数，一共8个点
            double[] arrdComNeg = new double[] { -12, -9, -6, -4, 0, 2, 5, 3 }; // 负方向运动时，各点位置需要补偿的脉冲数，一共8个点
            short sRtn = LTDMC.dmc_enable_leadscrew_comp(usCardNum, usAxisX, usEnable); //使能轴的螺距补偿
            sRtn = LTDMC.dmc_set_leadscrew_comp_config_unit(usCardNum, usAxisX, usCount, nStartPos, nLength, arrdComPosi, arrdComNeg);  //配置螺距补偿参数     
        }

        private void button_SetEquiv_Click(object sender, EventArgs e)
        {
            //设置脉冲当量
            LTDMC.dmc_set_equiv(usCardNum, 0, decimal.ToDouble(numericUpDown_EquivX.Value));
            LTDMC.dmc_set_equiv(usCardNum, 1, decimal.ToDouble(numericUpDown_EquivY.Value));
            LTDMC.dmc_set_equiv(usCardNum, 2, decimal.ToDouble(numericUpDown_EquivZ.Value));
        }

        private void button_PMove_Click(object sender, EventArgs e)
        {
            ushort usAxisX =0; //轴号
            double dMaxVel;//运行速度
            double dTacc;//加速时间
            double dTdec;//减速时间
            double dDist;//目标位置
            ushort usPosMode; //运动模式0：相对坐标模式，1：绝对坐标模式
            short sRtn = 0;

            dMaxVel = decimal.ToDouble(numericUpDown_Speed.Value);
            dTacc = decimal.ToDouble(numericUpDown_AccTime.Value);
            dTdec = decimal.ToDouble(numericUpDown_AccTime.Value);
            dDist = decimal.ToDouble(numericUpDown_Distance.Value);
            usPosMode = 0;

            sRtn = LTDMC.dmc_set_profile_unit(usCardNum, usAxisX, 0, dMaxVel, dTacc, dTdec, 0);//设置速度参数
            sRtn = LTDMC.dmc_set_s_profile(usCardNum, usAxisX, 0, 0);//设置S段速度参数 
            sRtn = LTDMC.dmc_pmove_unit(usCardNum, usAxisX, dDist, usPosMode);//定长运动
        }

        private void button_Line_Click(object sender, EventArgs e)
        {
            ushort usAxisX = 0, usAxisY = 1;
            ushort usAxisNum = 2;
            ushort[] arrusAxisList = new ushort[] { usAxisX, usAxisY };
            ushort usCoordNum = 0;
            double dSpeed = Convert.ToDouble(numericUpDown_Speed.Text);
            short sRtn = 0;

            //设置插补速度曲线
            sRtn = LTDMC.dmc_set_vector_profile_unit(usCardNum, usCoordNum, 0, decimal.ToDouble(numericUpDown_Speed.Value), decimal.ToDouble(numericUpDown_AccTime.Value), 0.1, 0);
            sRtn = LTDMC.dmc_line_unit(usCardNum, usCoordNum, usAxisNum, arrusAxisList, new double[] { decimal.ToDouble(numericUpDown_Distance.Value), 1000 }, 0);

        }

        private void button_ContiList_Click(object sender, EventArgs e)
        {
            ushort usAxisX = 0, usAxisY = 1, usAxisZ = 2;
            ushort usAxisNum = 3;
            ushort[] arrusAxisList = new ushort[] { usAxisX, usAxisY, usAxisZ };
            ushort usCoordNum = 0;
            double dSpeed = Convert.ToDouble(numericUpDown_Speed.Text);//最大速度            
            short sRtn = 0;   
          
            //位置清零
            LTDMC.dmc_set_position_unit(usCardNum, usAxisX, 0);
            LTDMC.dmc_set_position_unit(usCardNum, usAxisY, 0);
            LTDMC.dmc_set_position_unit(usCardNum, usAxisZ, 0);

            arrPonitList.Clear();
            DrawPosImage();

            LTDMC.dmc_conti_open_list(usCardNum, usCoordNum, usAxisNum, arrusAxisList);
            sRtn = LTDMC.dmc_conti_set_lookahead_mode(usCardNum, usCoordNum, 0, 200, 0, 2000 * 1000);//设置前瞻 

            //设置插补速度曲线
            sRtn = LTDMC.dmc_set_vector_profile_unit(usCardNum, usCoordNum, 0, decimal.ToDouble(numericUpDown_Speed.Value), decimal.ToDouble(numericUpDown_AccTime.Value), 0.1, 0);
            sRtn = LTDMC.dmc_conti_line_unit(usCardNum, usCoordNum, usAxisNum, arrusAxisList, new double[] { 0, 4000, 0 }, 1, 0);     // AB 段   

            sRtn = LTDMC.dmc_conti_arc_move_radius_unit(usCardNum, usCoordNum, usAxisNum, arrusAxisList, new double[] { 2000, 6000, 0 }, 2000, 0, 0, 1, 0);//BC段
            sRtn = LTDMC.dmc_conti_line_unit(usCardNum, usCoordNum, usAxisNum, arrusAxisList, new double[] { 4000, 6000, 0 }, 1, 0); //CD段     

            sRtn = LTDMC.dmc_conti_arc_move_radius_unit(usCardNum, usCoordNum, usAxisNum, arrusAxisList, new double[] { 6000, 4000, 0 }, 2000, 0, 0, 1, 0);//DE段
            sRtn = LTDMC.dmc_conti_line_unit(usCardNum, usCoordNum, usAxisNum, arrusAxisList, new double[] { 6000, 2000, 0 }, 1, 0);//EF段

            sRtn = LTDMC.dmc_conti_arc_move_center_unit(usCardNum, usCoordNum, usAxisNum, arrusAxisList, new double[] { 4000, 0, 0 }, new double[] { 4000, 2000, 0 }, 0, 0, 1, 0);//FG段
            sRtn = LTDMC.dmc_conti_line_unit(usCardNum, usCoordNum, usAxisNum, arrusAxisList, new double[] { 0, 0, 0 }, 1, 0);//GH段

            sRtn = LTDMC.dmc_conti_start_list(usCardNum, usCoordNum);
            sRtn = LTDMC.dmc_conti_close_list(usCardNum, usCoordNum);
        }

        private void button_Stop_Click(object sender, EventArgs e)
        {
            LTDMC.dmc_emg_stop(usCardNum); 
        }

        private void button_ClearPos_Click(object sender, EventArgs e)
        {
            short sRtn = 0;
            sRtn = LTDMC.dmc_set_position_unit(usCardNum, 0, 0);//位置清零
            sRtn = LTDMC.dmc_set_position_unit(usCardNum, 1, 0);//位置清零
            sRtn = LTDMC.dmc_set_position_unit(usCardNum, 2, 0);//位置清零
        }

        private void button_Exit_Click(object sender, EventArgs e)
        {
            LTDMC.nmc_set_axis_disable(0, 0);
            LTDMC.nmc_set_axis_disable(0, 1);
            LTDMC.nmc_set_axis_disable(0, 2);
            
            this.Close();
        }

        private void timer1_Tick(object sender, EventArgs e)
        {
            //获取当前位置
            double dPosX = 0;
            LTDMC.dmc_get_position_unit(usCardNum, 0, ref dPosX);
            textBox_PosX.Text = dPosX.ToString();
            double dPosY = 0;
            LTDMC.dmc_get_position_unit(usCardNum, 1, ref dPosY);
            textBox_PosY.Text = dPosY.ToString();
            double dPosZ = 0;
            LTDMC.dmc_get_position_unit(usCardNum, 2, ref dPosZ);
            textBox_PosZ.Text = dPosZ.ToString();

            //读取当前编码器位置
            double dEncPos = 0;
            LTDMC.dmc_get_encoder_unit(usCardNum, 0, ref dEncPos);
            textBox_EncPosX.Text = dEncPos.ToString();

            LTDMC.dmc_get_encoder_unit(usCardNum, 1, ref dEncPos);
            textBox_EncPosY.Text = dEncPos.ToString();

            LTDMC.dmc_get_encoder_unit(usCardNum, 2, ref dEncPos);
            textBox_EncPosZ.Text = dEncPos.ToString();


            //读取当前速度
            double dSpeed = 0;
            LTDMC.dmc_read_current_speed_unit(usCardNum, 0, ref dSpeed);
            textBox_SpeedX.Text = dSpeed.ToString();

            LTDMC.dmc_read_current_speed_unit(usCardNum, 1, ref dSpeed);
            textBox_SpeedY.Text = dSpeed.ToString();

            LTDMC.dmc_read_current_speed_unit(usCardNum, 2, ref dSpeed);
            textBox_SpeedZ.Text = dSpeed.ToString();

            //读取当前轴的运动状态
            if (LTDMC.dmc_check_done(usCardNum, 0) == 0) 
            {
                textBox_StatusX.Text = "运行中";
            }
            else
            {
                textBox_StatusX.Text = "停止中";
            }
            if (LTDMC.dmc_check_done(usCardNum, 1) == 0) 
            {
                textBox_StatusY.Text = "运行中";
            }
            else
            {
                textBox_StatusY.Text = "停止中";
            }
            if (LTDMC.dmc_check_done(usCardNum, 2) == 0) 
            {
                textBox_StatusZ.Text = "运行中";
            }
            else
            {
                textBox_StatusZ.Text = "停止中";
            }

            //读取当前缓冲区剩余空间和段号
            long lRemainSpace = LTDMC.dmc_conti_remain_space(usCardNum, 0);
            textBox_CoordRemain.Text = lRemainSpace.ToString();
            long lCrrentMask = LTDMC.dmc_conti_read_current_mark(usCardNum, 0);
            textBox_CoordMask.Text = lCrrentMask.ToString();

            //读取坐标系状态
            switch (LTDMC.dmc_conti_get_run_state(usCardNum, 0))
            {
                case 0:
                    textBox_CoordStatus.Text = "运动中";
                    break;
                case 1:
                    textBox_CoordStatus.Text = "暂停中";
                    break;
                case 2:
                    textBox_CoordStatus.Text = "正常停止";
                    break;
                case 3:
                    textBox_CoordStatus.Text = "未启动";
                    break;
                case 4:
                    textBox_CoordStatus.Text = "空闲";
                    break;
            }

            //绘制轨迹
            if (arrPonitList.Count > 0)
            {
                if (arrPonitList[arrPonitList.Count - 1].X != dPosX || arrPonitList[arrPonitList.Count - 1].X != dPosY)
                {
                    arrPonitList.Add(new PointF((float)dPosX, (float)dPosY));
                    DrawPosImage();
                }
            }
            else
            {
                arrPonitList.Add(new PointF((float)dPosX, (float)dPosY));
            }


            ushort usAxisStateMachine = 0;
            LTDMC.nmc_get_axis_state_machine(usCardNum, 0, ref usAxisStateMachine);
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


            LTDMC.nmc_get_axis_state_machine(usCardNum, 1, ref usAxisStateMachine);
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

            LTDMC.nmc_get_axis_state_machine(usCardNum, 2, ref usAxisStateMachine);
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
