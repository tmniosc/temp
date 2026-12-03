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

namespace DA跟随
{
    public partial class Form1 : Form
    {
        private ushort usCardNum = 0;
        private List<double> arrPointListX = new List<double>();
        private List<double> arrPointListY = new List<double>();
        private List<double> arrPointListZ = new List<double>();
        private DateTime CDateTime = DateTime.Now;
        private List<PointF> arrVTPointList = new List<PointF>();
        private List<PointF> arrDVTPointList = new List<PointF>();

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
            DrawVTImage();

        }

        private void Form1_FormClosed(object sender, FormClosedEventArgs e)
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
            Pen pen = new Pen(Color.Green);
            g.DrawLine(pen, new Point(nWidth / 3, nHeight / 2), new Point(0, nHeight / 2 - nWidth / 3));
            g.DrawLine(pen, new Point(nWidth / 3, nHeight / 2), new Point(nWidth, nHeight / 2));
            g.DrawLine(pen, new Point(nWidth / 3, nHeight / 2), new Point(nWidth / 3, nHeight));
            //
            SolidBrush brush = new SolidBrush(Color.Black);
            g.ResetTransform();
            g.DrawString("0", this.Font, brush, nWidth / 3 - 15, nHeight / 2 - 15);
            g.Transform = matrix;
            //
            DrawLine(g, 0, 1000, 0, 0, 2000, 0, 0);
            DrawLine(g, 0, 2000, 0, 1000, 3000, 0, 0);
            DrawLine(g, 1000, 3000, 0, 2000, 3000, 0, 0);
            DrawLine(g, 2000, 3000, 0, 3000, 2000, 0, 0);
            DrawLine(g, 3000, 2000, 0, 3000, 1000, 0, 0);
            DrawLine(g, 3000, 1000, 0, 2000, 0, 0, 0);
            DrawLine(g, 2000, 0, 0, 1000, 0, 0, 0);
            DrawLine(g, 1000, 0, 0, 0, 1000, 0, 0);

            DrawMarkPoint(g, 0, 3650, 0, "Y+");
            DrawMarkPoint(g, 2600, 0, 0, "X+");
            DrawMarkPoint(g, 0, 0, 2500, "Z+");
                        
            //
            DrawMarkPoint(g, 0, 1000, 0, "A");
            DrawMarkPoint(g, 0, 2000, 0, "B");
            DrawMarkPoint(g, 1000, 3000, 0, "C");
            DrawMarkPoint(g, 2000, 3000, 0, "D");
            DrawMarkPoint(g, 3000, 2000, 0, "E");
            DrawMarkPoint(g, 3000, 1000, 0, "F");
            DrawMarkPoint(g, 2000, 0, 0, "G");
            DrawMarkPoint(g, 1000, 0, 0, "H");

            //轨迹绘制
            pen = new Pen(Color.Black);

            for (int i = 0; i < arrPointListX.Count - 1; i++)
            {
                PointF p1 = ToPointF(arrPointListX[i], arrPointListY[i], arrPointListZ[i]);
                PointF p2 = ToPointF(arrPointListX[i + 1], arrPointListY[i + 1], arrPointListZ[i + 1]);
                g.DrawLine(pen, p1, p2);
            }

            g.Dispose();
            //
            pictureBox1.Image = bm;
        }

        private PointF ToPointF(double x, double y, double z)
        {
            int nWidth = pictureBox1.Width;
            int nHeight = pictureBox1.Height;
            //
            double dX = y - x * Math.Cos(Math.PI / 4);
            double dY = z - x * Math.Cos(Math.PI / 4);
            //
            double n = 1000 / 60;
            dX = dX / n + nWidth / 3;
            dY = dY / n + nHeight / 2;
            //
            return new PointF((float)dX, (float)dY);
        }

        private void DrawMarkPoint(Graphics g, double x, double y, double z, string txt)
        {
            PointF pt = ToPointF(x, y, z);
            g.FillEllipse(new SolidBrush(Color.Blue), new RectangleF(pt.X - 2f, pt.Y - 2f, 4f, 4f));
            //
            Matrix matrix = g.Transform;
            g.ResetTransform();
            int nHeight = pictureBox1.Height;
            double dX = pt.X;
            double dY = nHeight - pt.Y - 15;

            g.DrawString(txt, this.Font, new SolidBrush(Color.Blue), new PointF((float)dX, (float)dY));
            g.Transform = matrix;
        }

        private void DrawLine(Graphics g, double sx, double sy, double sz, double ex, double ey, double ez, int style)
        {
            Pen pen = new Pen(Color.Red);
            if (style == 0)
            {
                pen.DashStyle = DashStyle.Solid;
            }
            else
            {
                pen.DashPattern = new float[] { 3f, 5f };
            }
            PointF p1 = ToPointF(sx, sy, sz);
            PointF p2 = ToPointF(ex, ey, ez);
            g.DrawLine(pen, p1, p2);
        }

        private void DrawVTImage()
        {
            int nWidth = pictureBox2.Width;
            int nHeight = pictureBox2.Height;
            //
            Bitmap bm = new Bitmap(nWidth, nHeight);
            //
            Graphics g = Graphics.FromImage(bm);
            Matrix matrix = new Matrix(1, 0, 0, -1, 0, nHeight);
            g.Transform = matrix;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            //网格绘制
            Pen pen = new Pen(Color.Black);
            Pen pen1 = new Pen(Color.Blue);
            g.DrawLine(pen, new Point(0, 20), new Point(nWidth, 20));
            g.DrawLine(pen, new Point(20, 0), new Point(20, nHeight));
            //
            SolidBrush brush = new SolidBrush(Color.Black);
            g.ResetTransform();
            g.DrawString("0", this.Font, brush, 5, nHeight - 15);
            g.Transform = matrix;
            //
            pen = new Pen(Color.Green);
            pen.DashPattern = new float[] { 3f, 5f };
            int n = (int)((nWidth - 20) / 50);
            for (int i = 0; i < n; i++)
            {
                int dX = (i + 1) * 50 + 20;
                g.DrawLine(pen, new Point(dX, 20), new Point(dX, nHeight));
                //
                g.ResetTransform();
                string txt = (i + 1).ToString();
                g.DrawString(txt, this.Font, brush, dX - 5, nHeight - 15);
                g.Transform = matrix;
            }
            n = (int)((nHeight - 20) / 50);
            for (int i = 0; i < n; i++)
            {
                int dY = (i + 1) * 50 + 20;
                g.DrawLine(pen, new Point(20, dY), new Point(nWidth, dY));
                //
                g.ResetTransform();
                string txt = ((i + 1) * 500).ToString();
                g.DrawString(txt, this.Font, brush, 25, nHeight - dY - 5);
                g.Transform = matrix;
            }

            //轨迹绘制
            pen = new Pen(Color.Red);

            float nx = 1f / 50f;
            float ny = 1000f / 100f;
            for (int i = 0; i < arrVTPointList.Count; i++)
            {
                if (i > 0)
                {
                    g.DrawLine(pen, new PointF(arrVTPointList[i].X / nx + 20, arrVTPointList[i].Y / ny + 20), new PointF(arrVTPointList[i - 1].X / nx + 20, arrVTPointList[i - 1].Y / ny + 20));
                    g.DrawLine(pen1, new PointF(arrDVTPointList[i].X / nx + 20, arrDVTPointList[i].Y / ny + 20), new PointF(arrDVTPointList[i - 1].X / nx + 20, arrDVTPointList[i - 1].Y / ny + 20));
                }
            }
            g.Dispose();
            //
            pictureBox2.Image = bm;
        }    
        
        private void button_StartList_Click(object sender, EventArgs e)
        {
            ushort usAxisX = 0, usAxisY = 1, usAxisZ = 2;
            ushort usAxisNum = 3;
            ushort[] arrusAxis = new ushort[] { usAxisX, usAxisY, usAxisZ };//
            ushort usCoordNum = 0;
            double dSPara = 0;
            double dMaxSpeed = Convert.ToDouble(numericUpDown_Speed.Text);//DA跟随的最大速度            
            double dMaxV = Convert.ToDouble(textBox_MaxV.Text);//DA跟随的最大电压值
            double dAccOffset = Convert.ToDouble(textBox_AccV.Text);//DA加速段偏差
            double dDecOffset = Convert.ToDouble(textBox_DecV.Text);//DA减速段偏差
            double dAccDist = 0;//
            double dDecDist = 0;//
            short sRtn = 0;


            //位置清零
            LTDMC.dmc_set_position_unit(usCardNum, usAxisX, 0);
            LTDMC.dmc_set_position_unit(usCardNum, usAxisY, 0);
            LTDMC.dmc_set_position_unit(usCardNum, usAxisZ, 0);

            CDateTime = DateTime.Now;
            arrVTPointList.Clear();
            arrDVTPointList.Clear();
            DrawVTImage();

            sRtn = LTDMC.dmc_conti_close_list(usCardNum, usCoordNum);
            sRtn = LTDMC.dmc_conti_open_list(usCardNum, usCoordNum, usAxisNum, arrusAxis);    // 打开缓冲区
            //设置插补速度曲线
            sRtn = LTDMC.dmc_set_vector_profile_unit(usCardNum, usCoordNum, 0, decimal.ToDouble(numericUpDown_Speed.Value), decimal.ToDouble(numericUpDown_AccTime.Value), 0.1, 0);
            sRtn = LTDMC.dmc_set_vector_s_profile(usCardNum, usCoordNum, 0, dSPara);
            //err = LTDMC.dmc_get_vector_s_profile(usCardNum, usCoordNum, 0, ref dSPara);            
            sRtn = LTDMC.dmc_conti_set_lookahead_mode(usCardNum, usCoordNum, 0, 200, 0, 2000 * 1000);//设置前瞻 
            ushort enable = 0;
            ushort axis = 0;
            sRtn = LTDMC.dmc_conti_set_encoder_da_follow_enable(usCardNum, usCoordNum, 0, 0);//编码器跟随，0禁止 1使能
            sRtn = LTDMC.dmc_conti_get_encoder_da_follow_enable(usCardNum, usCoordNum, ref axis, ref enable);//编码器跟随，0禁止 1使能
            sRtn = LTDMC.dmc_conti_set_da_enable(usCardNum, usCoordNum, 1, 0, 0);
            sRtn = LTDMC.dmc_conti_set_da_follow_speed(usCardNum, usCoordNum, 0, dMaxSpeed, dMaxV, dAccOffset, dDecOffset, dAccDist, dDecDist);//设置DA跟随参数
            sRtn = LTDMC.dmc_conti_get_da_follow_speed(usCardNum, usCoordNum, 0, ref dMaxSpeed, ref dMaxV, ref dAccOffset, ref dDecOffset, ref dAccDist, ref dDecDist);
            //


            sRtn = LTDMC.dmc_conti_line_unit(usCardNum, usCoordNum, usAxisNum, arrusAxis, new double[] { 0, 2000, 0 }, 1, 0);     // AB 段   

            sRtn = LTDMC.dmc_conti_arc_move_radius_unit(usCardNum, usCoordNum, usAxisNum, arrusAxis, new double[] { 1000, 3000, 0 }, 1000, 0, 0, 1, 0);//BC段
            sRtn = LTDMC.dmc_conti_line_unit(usCardNum, usCoordNum, usAxisNum, arrusAxis, new double[] { 2000, 3000, 0 }, 1, 0); //CD段     

            sRtn = LTDMC.dmc_conti_arc_move_radius_unit(usCardNum, usCoordNum, usAxisNum, arrusAxis, new double[] { 3000, 2000, 0 }, 1000, 0, 0, 1, 0);//DE段
            sRtn = LTDMC.dmc_conti_line_unit(usCardNum, usCoordNum, usAxisNum, arrusAxis, new double[] { 3000, 1000, 0 }, 1, 0);//EF段

            sRtn = LTDMC.dmc_conti_arc_move_center_unit(usCardNum, usCoordNum, usAxisNum, arrusAxis, new double[] { 2000, 0, 0 }, new double[] { 2000, 1000, 0 }, 0, 0, 1, 0);//FG段
            sRtn = LTDMC.dmc_conti_line_unit(usCardNum, usCoordNum, usAxisNum, arrusAxis, new double[] { 0, 0, 0 }, 1, 0);//GH段

            sRtn = LTDMC.dmc_conti_start_list(usCardNum, usCoordNum);
            sRtn = LTDMC.dmc_conti_close_list(usCardNum, usCoordNum);
        }

        private void button_HoldList_Click(object sender, EventArgs e)
        {
            if (LTDMC.dmc_conti_get_run_state(usCardNum, 0) == 0)
            {
                LTDMC.dmc_conti_pause_list(usCardNum, 0);
                button_HoldList.Text = "继续";
            }
            else if (LTDMC.dmc_conti_get_run_state(usCardNum, 0) == 1)
            {
                LTDMC.dmc_conti_start_list(usCardNum, 0);
                button_HoldList.Text = "暂停";
            }    
        }

        private void button_StopList_Click(object sender, EventArgs e)
        {
            LTDMC.dmc_conti_stop_list(usCardNum, 0, 1);
        }

        private void button_ForceV_Click(object sender, EventArgs e)
        {

            short sRtn = LTDMC.dmc_set_da_enable(usCardNum, 1);
            sRtn = LTDMC.dmc_set_da_output(usCardNum, 0, Convert.ToDouble(textBox_MaxV.Text));
        }

        private void button_ClearPos_Click(object sender, EventArgs e)
        {
            arrPointListX.Clear();
            arrPointListY.Clear();
            arrPointListZ.Clear();
            DrawPosImage();
            CDateTime = DateTime.Now;
            arrVTPointList.Clear();
            arrDVTPointList.Clear();

        
            for (ushort axis = 0; axis < 3; axis++)
            {
                LTDMC.dmc_set_position_unit(usCardNum, axis, 0);//位置清零
            }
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

            //获取当前速度
            double dSpeedX = 0;
            LTDMC.dmc_read_current_speed_unit(usCardNum, 0, ref dSpeedX);
            textBox_SpeedX.Text = dSpeedX.ToString();
            double dSpeedY = 0;
            LTDMC.dmc_read_current_speed_unit(usCardNum, 1, ref dSpeedY);
            textBox_SpeedY.Text = dSpeedY.ToString();
            double dSpeedZ = 0;
            LTDMC.dmc_read_current_speed_unit(usCardNum, 2, ref dSpeedZ);
            textBox_SpeedZ.Text = dSpeedZ.ToString();

            //获取编码器位置
            double dEncPosX = 0;
            LTDMC.dmc_get_encoder_unit(usCardNum, 0, ref dEncPosX);
            textBox_EncPosX.Text = dEncPosX.ToString();
            double dEncPosY = 0;
            LTDMC.dmc_get_encoder_unit(usCardNum, 1, ref dEncPosY);
            textBox_EncPosY.Text = dEncPosY.ToString();
            double dEncPosZ = 0;
            LTDMC.dmc_get_encoder_unit(usCardNum, 2, ref dEncPosZ);
            textBox_EncPosZ.Text = dEncPosZ.ToString();

            long lRemainSpace = LTDMC.dmc_conti_remain_space(usCardNum, 0);
            textBox_CoordRemain.Text = lRemainSpace.ToString();
            long lCrrentMask = LTDMC.dmc_conti_read_current_mark(usCardNum, 0);
            textBox_CoordMask.Text = lCrrentMask.ToString();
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

            double dSpeed = 0;
            double dVOut = 0;
            LTDMC.dmc_read_current_speed_unit(usCardNum, 0, ref dSpeed);
            LTDMC.dmc_get_da_output(usCardNum, 0, ref dVOut);
            textBox_DAValue.Text = dVOut.ToString();
            arrVTPointList.Add(new PointF((float)((DateTime.Now - CDateTime).TotalSeconds), (float)dSpeed));
            arrDVTPointList.Add(new PointF((float)((DateTime.Now - CDateTime).TotalSeconds), (float)(dVOut * 100)));
            DrawVTImage();
           
            //绘制轨迹
            if (arrPointListX.Count > 0)
            {
                if (arrPointListX[arrPointListX.Count - 1] != dPosX || arrPointListY[arrPointListY.Count - 1] != dPosY || arrPointListZ[arrPointListZ.Count - 1] != dPosZ)
                {
                    arrPointListX.Add(dPosX);
                    arrPointListY.Add(dPosY);
                    arrPointListZ.Add(dPosZ);
                    DrawPosImage();
                }
            }
            else
            {
                arrPointListX.Add(dPosX);
                arrPointListY.Add(dPosY);
                arrPointListZ.Add(dPosZ);
            }


            // 读取指定轴状态机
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

    }
}