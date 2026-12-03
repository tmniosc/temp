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
using System.Drawing.Drawing2D;

namespace 连续插补运动
{
    public partial class Form1 : Form
    {
        private ushort usCardNum = 0;
        private List<PointF> arrPointList = new List<PointF>();
        private DateTime CStartTime = DateTime.Now;
        private List<PointF> arrVTPointList = new List<PointF>();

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
            usCardNum = arrusCardList[1];

            //设置脉冲当量
            LTDMC.dmc_set_equiv(usCardNum, GetAxisX(), decimal.ToDouble(numericUpDown_EquivX.Value));
            LTDMC.dmc_set_equiv(usCardNum, GetAxisY(), decimal.ToDouble(numericUpDown_EquivY.Value));
            LTDMC.dmc_set_equiv(usCardNum, GetAxisZ(), decimal.ToDouble(numericUpDown_EquivZ.Value));

            // 使能对应轴    
            sRtn = LTDMC.nmc_set_axis_enable(usCardNum, GetAxisX());
            sRtn = LTDMC.nmc_set_axis_enable(usCardNum, GetAxisY());
            sRtn = LTDMC.nmc_set_axis_enable(usCardNum, GetAxisZ());
            timer1.Start();
            DrawPosImage();
        }

        private void Form1_FormClosed(object sender, FormClosedEventArgs e)
        {
            // 失能对应轴
            short sRtn = 0;
            sRtn = LTDMC.nmc_set_axis_disable(usCardNum, GetAxisX());
            sRtn = LTDMC.nmc_set_axis_disable(usCardNum, GetAxisY());
            sRtn = LTDMC.nmc_set_axis_disable(usCardNum, GetAxisZ());
            LTDMC.dmc_board_close();
        }

        private void DrawVTImage()
        {
            int nWidth = pictureBox2.Width;
            int nHeight = pictureBox2.Height;

            Bitmap bm = new Bitmap(nWidth, nHeight);

            Graphics g = Graphics.FromImage(bm);
            Matrix matrix = new Matrix(1, 0, 0, -1, 0, nHeight);
            g.Transform = matrix;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            //网格绘制
            Pen pen = new Pen(Color.Black);
            g.DrawLine(pen, new Point(0, 20), new Point(nWidth, 20));
            g.DrawLine(pen, new Point(20, 0), new Point(20, nHeight));

            SolidBrush brush = new SolidBrush(Color.Black);
            g.ResetTransform();
            g.DrawString("0", this.Font, brush, 5, nHeight - 15);
            g.Transform = matrix;

            pen = new Pen(Color.Green);
            pen.DashPattern = new float[] { 3f, 5f };
            int n = (int)((nWidth - 20) / 30);
            for (int i = 0; i < n; i++)
            {
                int nX = (i + 1) * 30 + 20;
                g.DrawLine(pen, new Point(nX, 20), new Point(nX, nHeight));
                //
                g.ResetTransform();
                string txt = (i + 1).ToString();
                g.DrawString(txt, this.Font, brush, nX - 5, nHeight - 15);
                g.Transform = matrix;
            }
            n = (int)((nHeight - 20) / 30);
            for (int i = 0; i < n; i++)
            {
                int nY = (i + 1) * 30 + 20;
                g.DrawLine(pen, new Point(20, nY), new Point(nWidth, nY));
                //
                g.ResetTransform();
                string txt = ((i + 1) * 2000).ToString();
                g.DrawString(txt, this.Font, brush, 25, nHeight - nY - 5);
                g.Transform = matrix;
            }

            //轨迹绘制
            pen = new Pen(Color.Red);
            float fX = 1f / 30f;
            float fY = 2000f / 30f;
            for (int i = 0; i < arrVTPointList.Count; i++)
            {
                if (i > 0)
                {
                    g.DrawLine(pen, new PointF(arrVTPointList[i].X / fX + 20, arrVTPointList[i].Y / fY + 20), new PointF(arrVTPointList[i - 1].X / fX + 20, arrVTPointList[i - 1].Y / fY + 20));
                }
            }
            g.Dispose();

            pictureBox2.Image = bm;
        }

        private void DrawPosImage()
        {
            int nWidth = pictureBox1.Width;
            int nHeight = pictureBox1.Height;

            Bitmap bm = new Bitmap(nWidth, nHeight);

            Graphics g = Graphics.FromImage(bm);
            Matrix matrix = new Matrix(1, 0, 0, -1, 0, nHeight);
            g.Transform = matrix;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            //网格绘制
            Pen pen = new Pen(Color.Black);
            g.DrawLine(pen, new Point(0, nHeight / 3), new Point(nWidth, nHeight / 3));
            g.DrawLine(pen, new Point(nWidth / 2, 0), new Point(nWidth / 2, nHeight));

            SolidBrush brush = new SolidBrush(Color.Black);
            g.ResetTransform();
            g.DrawString("0", this.Font, brush, nWidth / 2 + 5, nHeight * 2 / 3 + 5);
            g.Transform = matrix;

            pen = new Pen(Color.Green);
            pen.DashPattern = new float[] { 3f, 5f };
            int n = (int)((nWidth / 2) / 40);
            for (int i = 0; i < n; i++)
            {
                int nX = (i + 1) * 40 + nWidth / 2;
                g.DrawLine(pen, new Point(nX, 0), new Point(nX, nHeight));
                //
                g.ResetTransform();
                string txt = ((i + 1) * 2000).ToString();
                g.DrawString(txt, this.Font, brush, nX - 15, nHeight * 2 / 3 + 5);
                g.Transform = matrix;
            }
            for (int i = 0; i < n; i++)
            {
                int nX = nWidth / 2 - (i + 1) * 40;
                g.DrawLine(pen, new Point(nX, 0), new Point(nX, nHeight));
                //
                g.ResetTransform();
                string txt = (-(i + 1) * 2000).ToString();
                g.DrawString(txt, this.Font, brush, nX - 20, nHeight * 2 / 3 + 5);
                g.Transform = matrix;
            }
            n = (int)((nHeight * 2 / 3) / 40);
            for (int i = 0; i < n; i++)
            {
                int nY = (i + 1) * 40 + nHeight / 3;
                g.DrawLine(pen, new Point(0, nY), new Point(nWidth, nY));
                //
                g.ResetTransform();
                string txt = ((i + 1) * 2000).ToString();
                g.DrawString(txt, this.Font, brush, nWidth / 2 + 5, nHeight - nY - 5);
                g.Transform = matrix;
            }
            n = (int)((nHeight / 3) / 40);
            for (int i = 0; i < n; i++)
            {
                int nY = nHeight / 3 - (i + 1) * 40;
                g.DrawLine(pen, new Point(0, nY), new Point(nWidth, nY));

                g.ResetTransform();
                string txt = (-(i + 1) * 2000).ToString();
                g.DrawString(txt, this.Font, brush, nWidth / 2 + 5, nHeight - nY - 5);
                g.Transform = matrix;
            }
            //轨迹绘制
            pen = new Pen(Color.Red);
            float fX = 2000f / 40f;
            float fY = 2000f / 40f;
            for (int i = 0; i < arrPointList.Count; i++)
            {
                if (i > 0)
                {
                    g.DrawLine(pen, new PointF(arrPointList[i].X / fX + nWidth / 2, arrPointList[i].Y / fY + nHeight / 3), new PointF(arrPointList[i - 1].X / fX + nWidth / 2, arrPointList[i - 1].Y / fY + nHeight / 3));
                }
            }

            DrawMarkPoint(g, -3000, 3000, "A");
            DrawMarkPoint(g, 1000, 6000, "B");
            DrawMarkPoint(g, 2000, 6000, "C");
            DrawMarkPoint(g, 3000, 6000, "D");
            DrawMarkPoint(g, 4000, 0, "E");

            g.Dispose();
            pictureBox1.Image = bm;
        }
        private void DrawMarkPoint(Graphics g, double x, double y, string txt)
        {
            int nWidth = pictureBox1.Width;
            int nHeight = pictureBox1.Height;
            float fX = 2000f / 40f;
            float fY = 2000f / 40f;
            float nX = (float)(x / fX + nWidth / 2);
            float nY = (float)(y / fY + nHeight / 3);
            g.FillEllipse(new SolidBrush(Color.Blue), new RectangleF(nX - 2f, nY - 2f, 4f, 4f));
            //
            Matrix matrix = g.Transform;
            g.ResetTransform();
            g.DrawString(txt, this.Font, new SolidBrush(Color.Blue), nX, nHeight - nY);
            g.Transform = matrix;
        }


        private void timer1_Tick(object sender, EventArgs e)
        {
            double dPosX = 0;
            LTDMC.dmc_get_position_unit(usCardNum, GetAxisX(), ref dPosX);
            texBox_CurPosX.Text = dPosX.ToString();
            double dPosY = 0;
            LTDMC.dmc_get_position_unit(usCardNum, GetAxisY(), ref dPosY);
            texBox_CurPosY.Text = dPosY.ToString();
            //
            if (arrPointList.Count > 0)
            {
                if (arrPointList[arrPointList.Count - 1].X != dPosX || arrPointList[arrPointList.Count - 1].X != dPosY)
                {
                    arrPointList.Add(new PointF((float)dPosX, (float)dPosY));
                    DrawPosImage();
                }
            }
            else
            {
                arrPointList.Add(new PointF((float)dPosX, (float)dPosY));
            }


            double dSpeed = 0;
            LTDMC.dmc_read_current_speed_unit(usCardNum, GetAxisX(), ref dSpeed);
            arrVTPointList.Add(new PointF((float)((DateTime.Now - CStartTime).TotalSeconds), (float)dSpeed));
            DrawVTImage();
            textBox6.Text = dSpeed.ToString();

            if (LTDMC.dmc_conti_check_done(usCardNum, GetCrd()) == 0)
            {
                textBox_CoordStatus.Text = "运动中";
            }
            else
            {
                textBox_CoordStatus.Text = "空闲中";
            }
            switch (LTDMC.dmc_conti_get_run_state(usCardNum, GetCrd()))
            {
                case 0:
                    textBox6.Text = "运动中";
                    break;
                case 1:
                    textBox6.Text = "暂停中";
                    break;
                case 2:
                    textBox6.Text = "正常停止";
                    break;
                case 3:
                    textBox6.Text = "未启动";
                    break;
                case 4:
                    textBox6.Text = "空闲";
                    break;
            }
            textBox_CoordRemain.Text = LTDMC.dmc_conti_remain_space(usCardNum, GetCrd()).ToString();
            textBox_CurMask.Text = LTDMC.dmc_conti_read_current_mark(usCardNum, GetCrd()).ToString();

            for (int i = 0; i <= 5; i++)
            {
                Panel panel = null;
                foreach (Control control in groupBox4.Controls)
                {
                    if (control is Panel && control.Tag.ToString() == i.ToString())
                    {
                        panel = control as Panel;
                        break;
                    }
                }
                if (panel != null)
                {
                    if (LTDMC.dmc_read_outbit(usCardNum, (ushort)i) == 0)
                    {
                        panel.BackColor = Color.Green;
                    }
                    else
                    {
                        panel.BackColor = Color.Red;
                    }
                }
            }
        }

        private void btn_StartList_Click(object sender, EventArgs e)
        {
            ushort usCoord = GetCrd();
            //位置清零
            LTDMC.dmc_set_position_unit(usCardNum, GetAxisX(), 0);
            LTDMC.dmc_set_position_unit(usCardNum, GetAxisY(), 0);
            //   画图
            arrPointList.Clear();
            DrawPosImage();
            CStartTime = DateTime.Now;
            arrVTPointList.Clear();
            DrawVTImage();

            //
            bool bClearIO = radioButton_ClearIO.Checked;
            //
            ushort axisnum = 2;
            ushort[] axises = new ushort[] { GetAxisX(), GetAxisY() };
            LTDMC.dmc_conti_open_list(usCardNum, usCoord, axisnum, axises);
            //设置插补速度           
            int nRtn = LTDMC.dmc_set_vector_profile_unit(usCardNum, usCoord, 0, decimal.ToDouble(numericUpDown_MaxVel.Value), decimal.ToDouble(numericUpDown_AccTime.Value), decimal.ToDouble(numericUpDown_DecTime.Value), 0);
            //
            nRtn = LTDMC.dmc_conti_set_blend(usCardNum, usCoord, (ushort)(radioButton_BlendEnable.Checked ? 0 : 1));
            LTDMC.dmc_conti_set_pause_output(usCardNum, usCoord, 3, 0x20, 0);//设置暂停连续插补时，OUT5输出低电平，恢复运行时OUT5电平恢复暂停前的电平状态
            // ******************第一段轨迹，半圆弧*********************
            LTDMC.dmc_conti_delay_outbit_to_start(usCardNum, usCoord, 0, 0, 3000 * Math.PI / 2, 1, 2);//相对轨迹起点滞后距离输出，OUT0输出低电平，输出后的电平延时翻转时间为2s
            if (bClearIO)
            {
                LTDMC.dmc_conti_clear_io_action(usCardNum, usCoord, 0x1);//清除段内 OUT0 未执行完的动作
            }
            LTDMC.dmc_conti_arc_move_3points_unit(usCardNum, usCoord, axisnum, axises, new double[] { 0, 6000 }, new double[] { -3000, 3000 }, 0, 0, 0);

            //'******************第二段轨迹，直线插补*********************'
            LTDMC.dmc_conti_delay_outbit_to_start(usCardNum, usCoord, 3, 0, 1000, 1, 4); //相对轨迹起点滞后距离输出，OUT3输出低电平，输出后的电平延时翻转时间为4s
            LTDMC.dmc_conti_delay_outbit_to_start(usCardNum, usCoord, 1, 0, 2000, 1, 4);//相对轨迹起点滞后距离输出，OUT1输出低电平，输出后的电平延时翻转时间为4s
            LTDMC.dmc_conti_ahead_outbit_to_stop(usCardNum, usCoord, 2, 0, 1000, 1, 0.5); //相对轨迹终点提前距离输出，OUT2输出低电平，输出后的电平延时翻转时间为0.5s
            if (bClearIO)
            {
                LTDMC.dmc_conti_clear_io_action(usCardNum, usCoord, 0xE);  //清除段内 OUT1,OUT2,OUT3 未执行完的动作，&H表示十六进制
            }

            LTDMC.dmc_conti_line_unit(usCardNum, usCoord, axisnum, axises, new double[] { 4000, 0 }, 0, 0);  //直线插补，相对模式

            //******************第三段轨迹，半圆弧*********************'
            LTDMC.dmc_conti_arc_move_center_unit(usCardNum, usCoord, axisnum, axises, new double[] { 0, -6000 }, new double[] { 0, -3000 }, 0, 0, 0, 0);   //XY平面圆弧插补，顺时针，相对坐标模式。   此函数是基于圆心圆弧扩展的螺旋线插补运动（可作两轴圆弧插补）

            LTDMC.dmc_conti_write_outbit(usCardNum, usCoord, 4, 0, 2);//OUT4立即输出低电平，输出后的电平延时翻转时间为2s

            //******************第四段轨迹，直线插补*********************'
            LTDMC.dmc_conti_line_unit(usCardNum, usCoord, axisnum, axises, new double[] { -4000, 0 }, 0, 0);   //直线插补，相对模式

            LTDMC.dmc_conti_start_list(usCardNum, usCoord);
            LTDMC.dmc_conti_close_list(usCardNum, usCoord);
        }

        private void btn_HoldList_Click(object sender, EventArgs e)
        {
            if (LTDMC.dmc_conti_get_run_state(usCardNum, GetCrd()) == 0)
            {

                LTDMC.dmc_conti_pause_list(usCardNum, GetCrd());
                btn_HoldList.Text = "继续插补";
            }
            else if (LTDMC.dmc_conti_get_run_state(usCardNum, GetCrd()) == 1)
            {
                LTDMC.dmc_conti_start_list(usCardNum, GetCrd());
                btn_HoldList.Text = "暂停插补";
            }
        }

        private void btn_StopList_Click(object sender, EventArgs e)
        {
            LTDMC.dmc_conti_stop_list(usCardNum, GetCrd(), 1);
            btn_HoldList.Text = "暂停插补";
        }

        private void btn_SetEquiv_Click(object sender, EventArgs e)
        {
            //设置脉冲当量
            LTDMC.dmc_set_equiv(usCardNum, GetAxisX(), decimal.ToDouble(numericUpDown_EquivX.Value));
            LTDMC.dmc_set_equiv(usCardNum, GetAxisY(), decimal.ToDouble(numericUpDown_EquivY.Value));
            LTDMC.dmc_set_equiv(usCardNum, GetAxisZ(), decimal.ToDouble(numericUpDown_EquivZ.Value));
        }

        private void btn_ClearPos_Click(object sender, EventArgs e)
        {
            //位置清零  
            LTDMC.dmc_set_position_unit(usCardNum, GetAxisX(), 0);
            LTDMC.dmc_set_position_unit(usCardNum, GetAxisY(), 0);
            LTDMC.dmc_set_position_unit(usCardNum, GetAxisZ(), 0);
        }

        private void btn_Exit_Click(object sender, EventArgs e)
        {
            this.Close();
        }

        private void timer1_Tick_1(object sender, EventArgs e)
        {
            //读取轴位置
            double dPosX = 0;
            LTDMC.dmc_get_position_unit(usCardNum, GetAxisX(), ref dPosX);
            texBox_CurPosX.Text = dPosX.ToString();
            double dPosY = 0;
            LTDMC.dmc_get_position_unit(usCardNum, GetAxisY(), ref dPosY);
            texBox_CurPosY.Text = dPosY.ToString();
            double dPosZ = 0;
            LTDMC.dmc_get_position_unit(usCardNum, GetAxisY(), ref dPosZ);
            texBox_CurPosZ.Text = dPosZ.ToString();

            if (arrPointList.Count > 0)
            {
                if (arrPointList[arrPointList.Count - 1].X != dPosX || arrPointList[arrPointList.Count - 1].X != dPosY)
                {
                    arrPointList.Add(new PointF((float)dPosX, (float)dPosY));
                    DrawPosImage();
                }
            }
            else
            {
                arrPointList.Add(new PointF((float)dPosX, (float)dPosY));
            }

            //读取轴速度
            double dSpeedX = 0;
            LTDMC.dmc_read_current_speed_unit(usCardNum, GetAxisX(), ref dSpeedX);
            arrVTPointList.Add(new PointF((float)((DateTime.Now - CStartTime).TotalSeconds), (float)dSpeedX));
            DrawVTImage();
            texBox_CurSpeedX.Text = dSpeedX.ToString();

            double dSpeedY = 0;
            LTDMC.dmc_read_current_speed_unit(usCardNum, GetAxisY(), ref dSpeedY);
            texBox_CurSpeedY.Text = dSpeedY.ToString();

            double dSpeedZ = 0;
            LTDMC.dmc_read_current_speed_unit(usCardNum, GetAxisZ(), ref dSpeedZ);
            texBox_CurSpeedZ.Text = dSpeedZ.ToString();


            if (LTDMC.dmc_conti_check_done(usCardNum, GetCrd()) == 0)
            {
                textBox_CoordStatus.Text = "运动中";
            }
            else
            {
                textBox_CoordStatus.Text = "空闲中";
            }
            switch (LTDMC.dmc_conti_get_run_state(usCardNum, GetCrd()))
            {
                case 0:
                    textBox6.Text = "运动中";
                    break;
                case 1:
                    textBox6.Text = "暂停中";
                    break;
                case 2:
                    textBox6.Text = "正常停止";
                    break;
                case 3:
                    textBox6.Text = "未启动";
                    break;
                case 4:
                    textBox6.Text = "空闲";
                    break;
            }
            textBox_CoordRemain.Text = LTDMC.dmc_conti_remain_space(usCardNum, GetCrd()).ToString();
            textBox_CurMask.Text = LTDMC.dmc_conti_read_current_mark(usCardNum, GetCrd()).ToString();
            //
            for (int i = 0; i <= 5; i++)
            {
                Panel panel = null;
                foreach (Control control in groupBox4.Controls)
                {
                    if (control is Panel && control.Tag.ToString() == i.ToString())
                    {
                        panel = control as Panel;
                        break;
                    }
                }
                if (panel != null)
                {
                    if (LTDMC.dmc_read_outbit(usCardNum, (ushort)i) == 0)
                    {
                        panel.BackColor = Color.Green;
                    }
                    else
                    {
                        panel.BackColor = Color.Red;
                    }
                }
            }



            // 读取指定轴状态机
            ushort usAxisStateMachine = 0;
            LTDMC.nmc_get_axis_state_machine(usCardNum, GetAxisX(), ref usAxisStateMachine);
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

            LTDMC.nmc_get_axis_state_machine(usCardNum, GetAxisY(), ref usAxisStateMachine);
            switch (usAxisStateMachine)
            {
                case 0: textBox_StateMachineY.Text = "轴处于未启动状态";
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

            LTDMC.nmc_get_axis_state_machine(usCardNum, GetAxisZ(), ref usAxisStateMachine);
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
        private ushort GetAxisX()
        {
            return decimal.ToUInt16(numericUpDown_AxisNumX.Value);
        }
        private ushort GetAxisY()
        {
            return decimal.ToUInt16(numericUpDown_AxisNumY.Value);
        }
        private ushort GetAxisZ()
        {
            return decimal.ToUInt16(numericUpDown_AxisNumZ.Value);
        }
        private ushort GetCrd()
        {
            return decimal.ToUInt16(numericUpDown_CoordNum.Value);
        }


    }
}
