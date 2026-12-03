using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using System.Drawing.Drawing2D;
using csLTDMC;
using System.Threading;


namespace 低速二维位置比较
{
    public partial class Form1 : Form
    {

        private ushort usCardId = 0;
        private int[] arrComparePosX = null;
        private int[] arrComparePosY = null;
        public Form1()
        {
            InitializeComponent();
            arrComparePosX = new int[] { -5000, 5000 };
            arrComparePosY = new int[] { 5000, 5000 };
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            short snum = LTDMC.dmc_board_init();//获取卡数量
            if (snum <= 0 || snum > 8)
            {
                MessageBox.Show("初始卡失败!", "出错");
            }
            ushort usNum = 0;
            ushort[] arrwCardList = new ushort[8];
            uint[] arrdwCardTypeList = new uint[8];
            short sRtn = LTDMC.dmc_get_CardInfList(ref usNum, arrdwCardTypeList, arrwCardList);
            if (sRtn != 0)
            {
                MessageBox.Show("获取卡信息失败!");
            }
            usCardId = arrwCardList[0];
            LTDMC.dmc_set_position(usCardId, 0, 0);
            LTDMC.dmc_set_position(usCardId, 1, 0);
            //

            sRtn = LTDMC.nmc_set_axis_enable(usCardId, 0);
            sRtn = LTDMC.nmc_set_axis_enable(usCardId, 1);

            timer1.Start();
            DrawPosImage();
        }

        private List<PointF> _Points = new List<PointF>();

        private void DrawPosImage()
        {
            int nwidth = pictureBox2.Width;
            int nheight = pictureBox2.Height;
            //
            Bitmap bm = new Bitmap(nwidth, nheight);
            //
            Graphics g = Graphics.FromImage(bm);
            Matrix matrix = new Matrix(1, 0, 0, -1, 0, nheight);
            g.Transform = matrix;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            //网格绘制
            Pen pen = new Pen(Color.Black);
            g.DrawLine(pen, new Point(0, 20), new Point(nwidth, 20));
            g.DrawLine(pen, new Point(nwidth / 2, 0), new Point(nwidth / 2, nheight));
            //
            SolidBrush brush = new SolidBrush(Color.Black);
            g.ResetTransform();
            g.DrawString("0", this.Font, brush, nwidth / 2 + 5, nheight - 15);
            g.Transform = matrix;
            //
            pen = new Pen(Color.Green);
            pen.DashPattern = new float[] { 3f, 5f };
            int nn = (int)((nwidth / 2) / 40);
            for (int i = 0; i < nn; i++)
            {
                int _x = (i + 1) * 40 + nwidth / 2;
                g.DrawLine(pen, new Point(_x, 20), new Point(_x, nheight));
                //
                g.ResetTransform();
                string txt = ((i + 1) * 2000).ToString();
                g.DrawString(txt, this.Font, brush, _x - 15, nheight - 15);
                g.Transform = matrix;
            }
            for (int i = 0; i < nn; i++)
            {
                int _x = nwidth / 2 - (i + 1) * 40;
                g.DrawLine(pen, new Point(_x, 20), new Point(_x, nheight));
                //
                g.ResetTransform();
                string txt = (-(i + 1) * 2000).ToString();
                g.DrawString(txt, this.Font, brush, _x - 20, nheight - 15);
                g.Transform = matrix;
            }
            nn = (int)((nheight - 20) / 40);
            for (int i = 0; i < nn; i++)
            {
                int _y = (i + 1) * 40 + 20;
                g.DrawLine(pen, new Point(0, _y), new Point(nwidth, _y));
                //
                g.ResetTransform();
                string txt = ((i + 1) * 2000).ToString();
                g.DrawString(txt, this.Font, brush, nwidth / 2 + 5, nheight - _y - 5);
                g.Transform = matrix;
            }
            //轨迹绘制
            pen = new Pen(Color.Red);
            float nx = 2000f / 40f;
            float ny = 2000f / 40f;
            for (int i = 0; i < _Points.Count; i++)
            {
                if (i > 0)
                {
                    g.DrawLine(pen, new PointF(_Points[i].X / nx + nwidth / 2, _Points[i].Y / ny + 20), new PointF(_Points[i - 1].X / nx + nwidth / 2, _Points[i - 1].Y / ny + 20));
                }
            }

            //绘制比较点
            for (int i = 0; i < arrComparePosX.Length; i++)
            {
                float _x = (float)arrComparePosX[i] / nx + nwidth / 2;
                float _y = (float)arrComparePosY[i] / ny + 20;
                g.FillEllipse(new SolidBrush(Color.Blue), new RectangleF(_x - 2f, _y - 2f, 4f, 4f));
            }

            g.Dispose();
            //
            pictureBox2.Image = bm;
        }

        private void btn_Start_Click(object sender, EventArgs e)
        {
            _Points.Clear();
            DrawPosImage();

            //
            LTDMC.dmc_compare_set_config_extern(usCardId, 1, 0);//设置比较器，二维位置比较使能，比较源指令位置
            LTDMC.dmc_compare_clear_points_extern(usCardId);

            LTDMC.dmc_compare_add_point_cycle_2d(usCardId, new ushort[] { 0, 1 }, new double[] { -5000, 5000 }, new ushort[] { 1, 1 }, 0, 500, 0);
            LTDMC.dmc_compare_add_point_cycle_2d(usCardId, new ushort[] { 0, 1 }, new double[] { 5000, 5000 }, new ushort[] { 1, 1 }, 3, 0, 1);

            LTDMC.dmc_set_vector_profile_unit(usCardId, 0, 0, 3000, 0.1, 0.1, 0);
            LTDMC.dmc_arc_move_center_unit(usCardId, 0, 2, new ushort[] { 0, 1 }, new double[] { 0, 0 }, new double[] { 0, 5000 }, 0, 0, 0);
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
            LTDMC.dmc_set_position(usCardId, 0, 0);
            LTDMC.dmc_set_position(usCardId, 1, 0);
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
            LTDMC.dmc_get_position_unit(usCardId, 0, ref nCmdPosX);
            double nCmdPosY = 0;
            LTDMC.dmc_get_position_unit(usCardId, 1, ref nCmdPosY);

            double dCurrentVelX = 0;
            double dCurrentVelY = 0;
            LTDMC.dmc_read_current_speed_unit(usCardId, 0, ref dCurrentVelX);
            LTDMC.dmc_read_current_speed_unit(usCardId, 1, ref dCurrentVelY);

            tb_CurrentVel_X.Text = dCurrentVelX.ToString();
            tb_CurrentVel_Y.Text = dCurrentVelY.ToString();


            if (_Points.Count > 0)
            {
                if (_Points[_Points.Count - 1].X != nCmdPosX || _Points[_Points.Count - 1].Y != nCmdPosY)
                {
                    _Points.Add(new PointF((float)nCmdPosX, (float)nCmdPosY));
                    DrawPosImage();
                }
            }
            else
            {
                _Points.Add(new PointF((float)nCmdPosX, (float)nCmdPosY));
                DrawPosImage();
            }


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


            tb_CurrentPos_X.Text = nCmdPosX.ToString();
            tb_CurrentPos_Y.Text = nCmdPosY.ToString();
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
