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
using System.Threading;

namespace PVT运动
{
    public partial class Form1 : Form
    {
        private ushort usCardNum = 0;
        private int[] arrnPosX = null;
        private int[] arrnPosY = null;
        private int[] arrnPosZ = null;
        private double[] arrdTime = null;
        private double[] arrdSpeedX = null;
        private double[] arrdSpeedY = null;
        private double[] arrdSpeedZ = null;
        private bool bIsRun = false;

        private DateTime CStartTime = DateTime.Now;
        private List<PointF> arrVTPointX = new List<PointF>();
        private List<PointF> arrPTPointX = new List<PointF>();
        private List<PointF> arrVTPointY = new List<PointF>();
        private List<PointF> arrPTPointY = new List<PointF>();
        private List<PointF> arrVTPointZ = new List<PointF>();
        private List<PointF> arrPTPointZ = new List<PointF>();
        private List<double> arrPointX = new List<double>();
        private List<double> arrPointY = new List<double>();
        private List<double> arrPointZ = new List<double>();

        public Form1()
        {
            InitializeComponent();
            //
            int nCount = 11;
            arrnPosX = new int[nCount];
            arrnPosY = new int[nCount];
            arrnPosZ = new int[nCount];
            arrdTime = new double[nCount];
            arrdSpeedX = new double[nCount];
            arrdSpeedY = new double[nCount];
            arrdSpeedZ = new double[nCount];
            //
            double dR = 15000;
            for (int i = 0; i < nCount; i++)
            {
                arrnPosX[i] = (int)(dR * Math.Cos(Math.PI / 6) * Math.Cos((10 - i) * Math.PI / 10) + dR * Math.Cos(Math.PI / 6));
                arrnPosY[i] = (int)(dR * Math.Sin(Math.PI / 6) * Math.Cos((10 - i) * Math.PI / 10) + dR * Math.Sin(Math.PI / 6));
                arrnPosZ[i] = (int)(dR * Math.Sin((10 - i) * Math.PI / 10));
            }
            for (int i = 0; i < nCount; i++)
            {
                arrdTime[i] = i;
            }
            double dVel = -Math.PI / 10;
            for (int i = 1; i < nCount - 1; i++)
            {
                arrdSpeedX[i] = -dR * Math.Cos(Math.PI / 6) * Math.Sin((10 - i) * Math.PI / 10) * dVel;
                arrdSpeedY[i] = -dR * Math.Sin(Math.PI / 6) * Math.Sin((10 - i) * Math.PI / 10) * dVel;
                arrdSpeedZ[i] = dR * Math.Cos((10 - i) * Math.PI / 10) * dVel;

            }
            arrdSpeedX[0] = 0;
            arrdSpeedY[0] = 0;
            arrdSpeedZ[0] = 0;
            arrdSpeedX[nCount - 1] = 0;
            arrdSpeedY[nCount - 1] = 0;
            arrdSpeedZ[nCount - 1] = 0;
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
            //
          
            //
            RefreshText();
            //
            DrawVTImage();
            DrawPTImage();
            DrawPosImage();

            // 使能对应轴    
            sRtn = LTDMC.nmc_set_axis_enable(usCardNum, 0);
            sRtn = LTDMC.nmc_set_axis_enable(usCardNum, 1);
            sRtn = LTDMC.nmc_set_axis_enable(usCardNum, 2);

            timer1.Start();
        }

        private void Form1_FormClosed(object sender, FormClosedEventArgs e)
        {
            // 失能对应轴
            short sRtn = 0;
            sRtn = LTDMC.nmc_set_axis_disable(usCardNum, 0);
            sRtn = LTDMC.nmc_set_axis_disable(usCardNum, 1);
            sRtn = LTDMC.nmc_set_axis_disable(usCardNum, 2);
            LTDMC.dmc_board_close();
        }

        private void RefreshText()
        {
            StringBuilder sb = new StringBuilder();
            bool bPvt = radioButton_PVT.Checked;
            if (bPvt)
            {
                label12.Visible = true;
            }
            else
            {
                label12.Visible = false;
            }
            if (radioButton_DataX.Checked)
            {
                for (int i = 0; i < arrnPosX.Length; i++)
                {
                    sb.AppendFormat(" {0}\t", i + 1);
                    sb.AppendFormat(" {0}\t\t", arrnPosX[i]);
                    sb.AppendFormat(" {0}\t", arrdTime[i]);
                    if (bPvt)
                    {
                        sb.AppendFormat(" {0}\t\t", arrdSpeedX[i]);
                    }
                    sb.AppendLine();
                }
            }
            else if (radioButton_DataY.Checked)
            {
                for (int i = 0; i < arrnPosY.Length; i++)
                {
                    sb.AppendFormat(" {0}\t", i + 1);
                    sb.AppendFormat(" {0}\t\t", arrnPosY[i]);
                    sb.AppendFormat(" {0}\t", arrdTime[i]);
                    if (bPvt)
                    {
                        sb.AppendFormat(" {0}\t\t", arrdSpeedY[i]);
                    }
                    sb.AppendLine();
                }
            }
            else if (radioButton_DataZ.Checked)
            {
                for (int i = 0; i < arrnPosZ.Length; i++)
                {
                    sb.AppendFormat(" {0}\t", i + 1);
                    sb.AppendFormat(" {0}\t\t", arrnPosZ[i]);
                    sb.AppendFormat(" {0}\t", arrdTime[i]);
                    if (bPvt)
                    {
                        sb.AppendFormat(" {0}\t\t", arrdSpeedZ[i]);
                    }
                    sb.AppendLine();
                }
            }
            textBox_DataList.Text = sb.ToString();
        }

        private void DrawVTImage()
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
            g.DrawLine(pen, new Point(0, nHeight / 2), new Point(nWidth, nHeight / 2));
            g.DrawLine(pen, new Point(20, 0), new Point(20, nHeight));
            //
            SolidBrush brush = new SolidBrush(Color.Black);
            g.ResetTransform();
            g.DrawString("0", this.Font, brush, 5, nHeight / 2);
            g.Transform = matrix;
            //
            pen = new Pen(Color.Green);
            pen.DashPattern = new float[] { 3f, 5f };
            int n = (int)((nWidth - 20) / 25);
            for (int i = 0; i < n; i++)
            {
                int _x = (i + 1) * 25 + 20;
                g.DrawLine(pen, new Point(_x, 0), new Point(_x, nHeight));
                //
                g.ResetTransform();
                string txt = (i + 1).ToString();
                g.DrawString(txt, this.Font, brush, _x - 5, nHeight / 2);
                g.Transform = matrix;
            }
            n = (int)((nHeight / 2) / 25);
            for (int i = 0; i < n; i++)
            {
                int _y = (i + 1) * 25 + nHeight / 2;
                g.DrawLine(pen, new Point(20, _y), new Point(nWidth, _y));
                //
                g.ResetTransform();
                string txt = ((i + 1) * 2000).ToString();
                g.DrawString(txt, this.Font, brush, 25, nHeight - _y - 5);
                g.Transform = matrix;
            }

            for (int i = 0; i < n; i++)
            {
                int _y = nHeight / 2 - (i + 1) * 25;
                g.DrawLine(pen, new Point(20, _y), new Point(nWidth, _y));
                //
                g.ResetTransform();
                string txt = (-(i + 1) * 2000).ToString();
                g.DrawString(txt, this.Font, brush, 25, nHeight - _y - 5);
                g.Transform = matrix;
            }
            //轨迹绘制
            pen = new Pen(Color.Red);
            float nx = 1f / 25f;
            float ny = 2000f / 25f;
            for (int i = 0; i < arrVTPointX.Count; i++)
            {
                if (i > 0)
                {
                    g.DrawLine(pen, new PointF(arrVTPointX[i].X / nx + 20, arrVTPointX[i].Y / ny + nHeight / 2), new PointF(arrVTPointX[i - 1].X / nx + 20, arrVTPointX[i - 1].Y / ny + nHeight / 2));
                }
            }
            pen = new Pen(Color.Brown);
            for (int i = 0; i < arrVTPointY.Count; i++)
            {
                if (i > 0)
                {
                    g.DrawLine(pen, new PointF(arrVTPointY[i].X / nx + 20, arrVTPointY[i].Y / ny + nHeight / 2), new PointF(arrVTPointY[i - 1].X / nx + 20, arrVTPointY[i - 1].Y / ny + nHeight / 2));
                }


            }
            pen = new Pen(Color.Blue);
            for (int i = 0; i < arrVTPointZ.Count; i++)
            {
                if (i > 0 && i < 45)
                {
                    g.DrawLine(pen, new PointF(arrVTPointZ[i].X / nx + 20, arrVTPointZ[i].Y / ny + nHeight / 2), new PointF(arrVTPointZ[i - 1].X / nx + 20, arrVTPointZ[i - 1].Y / ny + nHeight / 2));
                }
                if (i > 45)
                {
                    g.DrawLine(pen, new PointF(arrVTPointZ[i].X / nx + 20, (arrVTPointZ[i].Y / -ny + nHeight / 2)), new PointF(arrVTPointZ[i - 1].X / nx + 20, (arrVTPointZ[i - 1].Y / -ny + nHeight / 2)));
                }
            }

            //绘制原始数据
            for (int i = 0; i < arrdSpeedX.Length; i++)
            {
                float _x = (float)arrdTime[i] / nx + 20;
                float _y = (float)arrdSpeedX[i] / ny + nHeight / 2;
                g.FillEllipse(new SolidBrush(Color.Red), new RectangleF(_x - 2f, _y - 2f, 4f, 4f));
            }
            for (int i = 0; i < arrdSpeedY.Length; i++)
            {
                float _x = (float)arrdTime[i] / nx + 20;
                float _y = (float)arrdSpeedY[i] / ny + nHeight / 2;
                g.FillEllipse(new SolidBrush(Color.Brown), new RectangleF(_x - 2f, _y - 2f, 4f, 4f));
            }
            for (int i = 0; i < arrdSpeedZ.Length; i++)
            {
                float _x = (float)arrdTime[i] / nx + 20;
                float _y = (float)arrdSpeedZ[i] / ny + nHeight / 2;
                g.FillEllipse(new SolidBrush(Color.Blue), new RectangleF(_x - 2f, _y - 2f, 4f, 4f));
            }
            g.Dispose();
            //
            pictureBox1.Image = bm;
        }
        private void DrawPTImage()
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
            int n = (int)((nWidth - 20) / 25);
            for (int i = 0; i < n; i++)
            {
                int _x = (i + 1) * 25 + 20;
                g.DrawLine(pen, new Point(_x, 20), new Point(_x, nHeight));
                //
                g.ResetTransform();
                string txt = (i + 1).ToString();
                g.DrawString(txt, this.Font, brush, _x - 5, nHeight - 15);
                g.Transform = matrix;
            }
            n = (int)((nHeight - 20) / 25);
            for (int i = 0; i < n; i++)
            {
                int _y = (i + 1) * 25 + 20;
                g.DrawLine(pen, new Point(20, _y), new Point(nWidth, _y));
                //
                g.ResetTransform();
                string txt = ((i + 1) * 3000).ToString();
                g.DrawString(txt, this.Font, brush, 25, nHeight - _y - 5);
                g.Transform = matrix;
            }
            //轨迹绘制
            pen = new Pen(Color.Red);
            float nx = 1f / 25f;
            float ny = 3000f / 25f;
            for (int i = 0; i < arrPTPointX.Count; i++)
            {
                if (i > 0)
                {
                    g.DrawLine(pen, new PointF(arrPTPointX[i].X / nx + 20, (arrPTPointX[i].Y / ny + 20)), new PointF(arrPTPointX[i - 1].X / nx + 20, (arrPTPointX[i - 1].Y / ny + 20)));
                }
            }
            pen = new Pen(Color.Brown);
            for (int i = 0; i < arrPTPointY.Count; i++)
            {
                if (i > 0)
                {
                    g.DrawLine(pen, new PointF(arrPTPointY[i].X / nx + 20, arrPTPointY[i].Y / ny + 20), new PointF(arrPTPointY[i - 1].X / nx + 20, arrPTPointY[i - 1].Y / ny + 20));
                }
            }
            pen = new Pen(Color.Blue);
            for (int i = 0; i < arrPTPointZ.Count; i++)
            {
                if (i > 0)
                {
                    g.DrawLine(pen, new PointF(arrPTPointZ[i].X / nx + 20, arrPTPointZ[i].Y / ny + 20), new PointF(arrPTPointZ[i - 1].X / nx + 20, arrPTPointZ[i - 1].Y / ny + 20));
                }
            }
            //绘制原始数据
            for (int i = 0; i < arrnPosX.Length; i++)
            {
                float _x = (float)arrdTime[i] / nx + 20;
                float _y = (float)arrnPosX[i] / ny + 20;
                g.FillEllipse(new SolidBrush(Color.Red), new RectangleF(_x - 2f, _y - 2f, 4f, 4f));
            }
            for (int i = 0; i < arrnPosY.Length; i++)
            {
                float _x = (float)arrdTime[i] / nx + 20;
                float _y = (float)arrnPosY[i] / ny + 20;
                g.FillEllipse(new SolidBrush(Color.Brown), new RectangleF(_x - 2f, _y - 2f, 4f, 4f));
            }
            for (int i = 0; i < arrnPosZ.Length; i++)
            {
                float _x = (float)arrdTime[i] / nx + 20;
                float _y = (float)arrnPosZ[i] / ny + 20;
                g.FillEllipse(new SolidBrush(Color.Blue), new RectangleF(_x - 2f, _y - 2f, 4f, 4f));
            }

            g.Dispose();
            //
            pictureBox2.Image = bm;
        }
        private void DrawPosImage()
        {
            int nWidth = pictureBox3.Width;
            int nHeight = pictureBox3.Height;
            //
            Bitmap bm = new Bitmap(nWidth, nHeight);
            //
            Graphics g = Graphics.FromImage(bm);
            Matrix matrix = new Matrix(1, 0, 0, -1, 0, nHeight);
            g.Transform = matrix;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            //网格绘制
            Pen pen = new Pen(Color.Black);
            g.DrawLine(pen, new Point(50, nHeight / 2), new Point(nHeight / 2 + 50, 0));
            g.DrawLine(pen, new Point(50, nHeight / 2), new Point(nHeight / 2 + 50, nHeight));
            g.DrawLine(pen, new Point(50, nHeight / 2), new Point(50, nHeight));
            //
            SolidBrush brush = new SolidBrush(Color.Black);
            g.ResetTransform();
            g.DrawString("0", this.Font, brush, 40, nHeight / 2);
            g.Transform = matrix;
            //
            //轨迹绘制
            pen = new Pen(Color.Red);
            float nx = 5000f / 50f;
            float ny = 5000f / 50f;
            for (int i = 0; i < arrPointX.Count; i++)
            {
                if (i > 0)
                {
                    PointF _pt0 = ToPointF(arrPointX[i], arrPointY[i], arrPointZ[i]);
                    PointF _pt1 = ToPointF(arrPointX[i - 1], arrPointY[i - 1], arrPointZ[i - 1]);
                    g.DrawLine(pen, new PointF(_pt0.X / nx + 50, _pt0.Y / ny + nHeight / 2), new PointF(_pt1.X / nx + 50, _pt1.Y / ny + nHeight / 2));
                }
            }

            //绘制原始数据
            for (int i = 0; i < arrnPosX.Length; i++)
            {
                PointF _pt = ToPointF(arrnPosX[i], arrnPosY[i], arrnPosZ[i]);
                float _x = (float)_pt.X / nx + 50;
                float _y = (float)_pt.Y / ny + nHeight / 2;
                g.FillEllipse(new SolidBrush(Color.Red), new RectangleF(_x - 2f, _y - 2f, 4f, 4f));
            }

            g.Dispose();
            //
            pictureBox3.Image = bm;
        }
        private PointF ToPointF(double x, double y, double z)
        {
            double _x = (y + x) * Math.Cos(Math.PI / 4);
            double _y = (z + (y - x) * Math.Cos(Math.PI / 4));
            return new PointF((float)_x, (float)_y);
        }

        private ushort GetAxisX()
        {
            return decimal.ToUInt16(numericUpDown_AxisX.Value);
        }
        private ushort GetAxisY()
        {
            return decimal.ToUInt16(numericUpDown_AxisY.Value);
        }
        private ushort GetAxisZ()
        {
            return decimal.ToUInt16(numericUpDown_AxisZ.Value);
        }

        private void radioButton_DataX_CheckedChanged(object sender, EventArgs e)
        {
            RefreshText();
        }

        private void radioButton_DataY_CheckedChanged(object sender, EventArgs e)
        {
            RefreshText();
        }

        private void radioButton_DataZ_CheckedChanged(object sender, EventArgs e)
        {
            RefreshText();
        }

        private void button_StartPVT_Click(object sender, EventArgs e)
        {
            if (bIsRun)
                return;
            bIsRun = true;
            numericUpDown_AxisX.Enabled = false;
            numericUpDown_AxisY.Enabled = false;
            numericUpDown_AxisZ.Enabled = false;

            LTDMC.dmc_set_position(usCardNum, GetAxisX(), 0);
            LTDMC.dmc_set_position(usCardNum, GetAxisY(), 0);
            LTDMC.dmc_set_position(usCardNum, GetAxisZ(), 0);

            CStartTime = DateTime.Now;
            arrPointX.Clear();
            arrPointY.Clear();
            arrPointZ.Clear();
            arrVTPointX.Clear();
            arrPTPointX.Clear();
            arrVTPointY.Clear();
            arrPTPointY.Clear();
            arrVTPointZ.Clear();
            arrPTPointZ.Clear();
            arrPointX.Clear();
            arrPointY.Clear();
            arrPointZ.Clear();
            DrawVTImage();
            DrawPTImage();
            DrawPosImage();

            //下载数据
            bool bPvt = radioButton_PVT.Checked;
            ushort usAxisX = GetAxisX();
            ushort usAxisY = GetAxisY();
            ushort usAxisZ = GetAxisZ();
            if (bPvt)
            {
                LTDMC.dmc_PvtTable(usCardNum, usAxisX, (uint)arrnPosX.Length, arrdTime, arrnPosX, arrdSpeedX);
                LTDMC.dmc_PvtTable(usCardNum, usAxisY, (uint)arrnPosY.Length, arrdTime, arrnPosY, arrdSpeedY);
                LTDMC.dmc_PvtTable(usCardNum, usAxisZ, (uint)arrnPosZ.Length, arrdTime, arrnPosZ, arrdSpeedZ);
            }
            else
            {
                LTDMC.dmc_PvtsTable(usCardNum, usAxisX, (uint)arrnPosX.Length, arrdTime, arrnPosX, 0, 0);
                LTDMC.dmc_PvtsTable(usCardNum, usAxisY, (uint)arrnPosY.Length, arrdTime, arrnPosY, 0, 0);
                LTDMC.dmc_PvtsTable(usCardNum, usAxisZ, (uint)arrnPosZ.Length, arrdTime, arrnPosZ, 0, 0);
            }
            CStartTime = DateTime.Now;
            LTDMC.dmc_PvtMove(usCardNum, 3, new ushort[] { usAxisX, usAxisY, usAxisZ });

            //等待电机停止
            ThreadPool.QueueUserWorkItem(
                delegate
                {
                    while (bIsRun)
                    {
                        if (LTDMC.dmc_check_done(usCardNum, usAxisX) == 0 || LTDMC.dmc_check_done(usCardNum, usAxisY) == 0 || LTDMC.dmc_check_done(usCardNum, usAxisZ) == 0)
                        {
                            Thread.Sleep(10);
                            continue;
                        }
                        else
                        {
                            break;
                        }
                    }
                    bIsRun = false;
                    try
                    {
                        this.Invoke(
                            (MethodInvoker)delegate
                            {
                                numericUpDown_AxisX.Enabled = true;
                                numericUpDown_AxisY.Enabled = true;
                                numericUpDown_AxisZ.Enabled = true;
                            }
                            );
                    }
                    catch (System.Exception ex)
                    {

                    }
                }
                );
        }

        private void button_Stop_Click(object sender, EventArgs e)
        {
            bIsRun = false;
            ushort usAxisX = GetAxisX();
            ushort usAxisY = GetAxisY();
            ushort usAxisZ = GetAxisZ();
            LTDMC.dmc_stop(usCardNum, usAxisX, 1);
            LTDMC.dmc_stop(usCardNum, usAxisY, 1);
            LTDMC.dmc_stop(usCardNum, usAxisZ, 1);
        }

        private void button_ClearPos_Click(object sender, EventArgs e)
        {
            LTDMC.dmc_set_position(usCardNum, GetAxisX(), 0);
            LTDMC.dmc_set_position(usCardNum, GetAxisY(), 0);
            LTDMC.dmc_set_position(usCardNum, GetAxisZ(), 0);
            CStartTime = DateTime.Now;
            arrPointX.Clear();
            arrPointY.Clear();
            arrPointZ.Clear();
            arrVTPointX.Clear();
            arrPTPointX.Clear();
            arrVTPointY.Clear();
            arrPTPointY.Clear();
            arrVTPointZ.Clear();
            arrPTPointZ.Clear();
            arrPointX.Clear();
            arrPointY.Clear();
            arrPointZ.Clear();
            DrawVTImage();
            DrawPTImage();
            DrawPosImage();

        }

        private void button_Exit_Click(object sender, EventArgs e)
        {
            this.Close();
        }

        private void timer1_Tick(object sender, EventArgs e)
        {
            ushort usAxisX = GetAxisX();
            ushort usAxisY = GetAxisY();
            ushort usAxisZ = GetAxisZ();
     
            DateTime now = DateTime.Now;
            //读取轴位置
            double dPosX = 0;
            LTDMC.dmc_get_position_unit(usCardNum, usAxisX, ref dPosX);
            texBox_CurPosX.Text = dPosX.ToString();
            double dPosY = 0;
            LTDMC.dmc_get_position_unit(usCardNum, usAxisY, ref dPosY);
            texBox_CurPosY.Text = dPosY.ToString();
            double dPosZ = 0;
            LTDMC.dmc_get_position_unit(usCardNum, usAxisZ, ref dPosZ);
            texBox_CurPosZ.Text = dPosZ.ToString();

            //读取轴速度
            double dSpeedX = 0;
            LTDMC.dmc_read_current_speed_unit(usCardNum, GetAxisX(), ref dSpeedX);
            texBox_CurSpeedX.Text = dSpeedX.ToString();

            double dSpeedY = 0;
            LTDMC.dmc_read_current_speed_unit(usCardNum, GetAxisY(), ref dSpeedY);
            texBox_CurSpeedY.Text = dSpeedY.ToString();

            double dSpeedZ = 0;
            LTDMC.dmc_read_current_speed_unit(usCardNum, GetAxisZ(), ref dSpeedZ);
            texBox_CurSpeedZ.Text = dSpeedZ.ToString();

            //
            if (bIsRun)
            {
                TimeSpan ts = now - CStartTime;
                arrVTPointX.Add(new PointF((float)ts.TotalSeconds, (float)dSpeedX));
                arrPTPointX.Add(new PointF((float)ts.TotalSeconds, (float)dPosX));
                arrVTPointY.Add(new PointF((float)ts.TotalSeconds, (float)dSpeedY));
                arrPTPointY.Add(new PointF((float)ts.TotalSeconds, (float)dPosY));
                arrVTPointZ.Add(new PointF((float)ts.TotalSeconds, (float)dSpeedZ));
                arrPTPointZ.Add(new PointF((float)ts.TotalSeconds, (float)dPosZ));
                arrPointX.Add(dPosX);
                arrPointY.Add(dPosY);
                arrPointZ.Add(dPosZ);
                DrawVTImage();
                DrawPTImage();
                DrawPosImage();
                textBox_RunTime.Text = ts.TotalSeconds.ToString();
            }
            //读取轴的运动状态
            if (LTDMC.dmc_check_done(usCardNum, usAxisX) == 0 || LTDMC.dmc_check_done(usCardNum, usAxisY) == 0 || LTDMC.dmc_check_done(usCardNum, usAxisZ) == 0)
            {
                textBox_AxisStatus.Text = "运动中";
            }
            else
            {
                textBox_AxisStatus.Text = "停止中";
            }
            
            // 读取指定轴状态机
            ushort usAxisStateMachine = 0;
            LTDMC.nmc_get_axis_state_machine(usCardNum, usAxisX, ref usAxisStateMachine);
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

            LTDMC.nmc_get_axis_state_machine(usCardNum, usAxisY, ref usAxisStateMachine);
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

            LTDMC.nmc_get_axis_state_machine(usCardNum, usAxisZ, ref usAxisStateMachine);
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