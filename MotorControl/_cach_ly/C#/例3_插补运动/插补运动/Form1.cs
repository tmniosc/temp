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
using System.Drawing.Drawing2D;

namespace 插补运动
{
    public partial class Form1 : Form
    {
        private ushort usCardNum = 0;
        private ushort usCoord = 0;
        double dEquivX = 1;
        double dEquivY = 1;
        double dEquivZ = 1;   
        ushort usMode = 1;
        ushort usAxisX = 0;
        ushort usAxisY = 1;
        ushort usAxisZ = 2;
        private List<double> arrPointListX = new List<double>();
        private List<double> arrPointListY = new List<double>();
        private List<double> arrPointListZ = new List<double>();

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
            DrawPosImage();

            // 使能对应轴    
            sRtn = LTDMC.nmc_set_axis_enable(usCardNum, usAxisX);
            sRtn = LTDMC.nmc_set_axis_enable(usCardNum, usAxisY);
            sRtn = LTDMC.nmc_set_axis_enable(usCardNum, usAxisZ);
        }

        private void Form1_FormClosed(object sender, FormClosedEventArgs e)
        {
            // 失能对应轴
            short sRtn = 0;
            sRtn = LTDMC.nmc_set_axis_disable(usCardNum, usAxisX);
            sRtn = LTDMC.nmc_set_axis_disable(usCardNum, usAxisY);
            sRtn = LTDMC.nmc_set_axis_disable(usCardNum, usAxisZ);
            LTDMC.dmc_board_close();
        }

        private void DrawPosImage()
        {
            int width = pictureBox1.Width;
            int height = pictureBox1.Height;
      
            Bitmap bm = new Bitmap(width, height);
        
            Graphics g = Graphics.FromImage(bm);
            Matrix matrix = new Matrix(1, 0, 0, -1, 0, height);
            g.Transform = matrix;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            //网格绘制
            Pen pen = new Pen(Color.Green);
            g.DrawLine(pen, new Point(width / 3, height / 2), new Point(0, height / 2 - width / 3));
            g.DrawLine(pen, new Point(width / 3, height / 2), new Point(width, height / 2));
            g.DrawLine(pen, new Point(width / 3, height / 2), new Point(width / 3, height));
            //
            SolidBrush brush = new SolidBrush(Color.Black);
            g.ResetTransform();
            g.DrawString("0", this.Font, brush, width / 3 - 15, height / 2 - 15);

            g.Transform = matrix;
         
      

            //轨迹绘制
            pen = new Pen(Color.Black);
            
            for (int i = 0; i < arrPointListX.Count - 1; i++)
            {
                PointF p1 = ToPointF(arrPointListX[i], arrPointListY[i], arrPointListZ[i]);
                PointF p2 = ToPointF(arrPointListX[i + 1], arrPointListY[i + 1], arrPointListZ[i + 1]);
                g.DrawLine(pen, p1, p2);
            }

            g.Dispose();          
           
            pictureBox1.Image = bm;
        } 

        private PointF ToPointF(double x, double y, double z)
        {
            int width = pictureBox1.Width;
            int height = pictureBox1.Height;
          
            double _x = y - x * Math.Cos(Math.PI / 4);
            double _y = z - x * Math.Cos(Math.PI / 4);
         
            double n = 1000 / 60;
            _x = _x / n + width / 3;
            _y = _y / n + height / 2;
         
            return new PointF((float)_x, (float)_y);
        }
           


        private void btn_SetParam_Click(object sender, EventArgs e)
        {
            double dStartVel;           //起始速度
            double dMaxVel;             //运行速度
            double dTacc;               //加速时间
            double dTdec;               //减速时间
            double dStopVel;            //停止速度 

            usCoord = decimal.ToUInt16(numericUpDown_CoordNum.Value);   //坐标系号，取值范围：0~2
            usAxisX = decimal.ToUInt16(numericUpDown_AxisNumX.Value); //获取X轴号
            usAxisY = decimal.ToUInt16(numericUpDown_AxisNumY.Value); //获取Y轴号
            usAxisZ = decimal.ToUInt16(numericUpDown_AxisNumZ.Value); //获取Z轴号
            dEquivX = decimal.ToDouble(numericUpDown_EquivX.Value);// 获取X轴脉冲当量
            dEquivY = decimal.ToDouble(numericUpDown_EquivY.Value);// 获取Y轴脉冲当量
            dEquivZ = decimal.ToDouble(numericUpDown_EquivZ.Value);// 获取Z轴脉冲当量

            dStartVel = decimal.ToDouble(numericUpDown_StartVel.Value); //获取最小速度
            dMaxVel = decimal.ToDouble(numericUpDown_MaxVel.Value);//获取最大速度
            dTacc = decimal.ToDouble(numericUpDown_AccTime.Value);//获取加速时间
            dTdec = decimal.ToDouble(numericUpDown_DecTime.Value);//获取减速时间
            dStopVel = decimal.ToDouble(numericUpDownStopVel.Value);//获取停止速度


            //设置脉冲当量
            LTDMC.dmc_set_equiv(usCardNum, usAxisX, dEquivX);
            LTDMC.dmc_set_equiv(usCardNum, usAxisY, dEquivY);
            LTDMC.dmc_set_equiv(usCardNum, usAxisZ, dEquivZ);

            //设置插补速度曲线     
            LTDMC.dmc_set_vector_profile_unit(usCardNum, usCoord, dStartVel, dMaxVel, dTacc, dTdec, dStopVel);
        }

        private void btn_StopMove_Click(object sender, EventArgs e)
        {
            LTDMC.dmc_emg_stop(usCardNum);
        }

        private void btn_ClearPath_Click(object sender, EventArgs e)
        {
            for (ushort usAxis = 0; usAxis < 3; usAxis++)
            {
                LTDMC.dmc_set_position_unit(usCardNum, usAxis, 0);//位置清零
            }

            arrPointListX.Clear();
            arrPointListY.Clear();
            arrPointListZ.Clear();
            DrawPosImage();                       

        }

        private void btn_Exit_Click(object sender, EventArgs e)
        {
            this.Close();
        }

        private void btn_Line2D_Click(object sender, EventArgs e)
        {
            ushort usAxisNum = 2; //插补轴数
            //设置起始位置
            LTDMC.dmc_set_position_unit(usCardNum, usAxisX, 0);
            LTDMC.dmc_set_position_unit(usCardNum, usAxisY, 0);
            LTDMC.dmc_set_position_unit(usCardNum, usAxisZ, 0);

            LTDMC.dmc_line_unit(usCardNum, usCoord, usAxisNum, new ushort[] { usAxisX, usAxisY }, new double[] { 3000, 3000 }, usMode);
        }

        private void btn_Line3D_Click(object sender, EventArgs e)
        {
            ushort usAxisNum = 3; //插补轴数          
            //设置起始位置
            LTDMC.dmc_set_position_unit(usCardNum, usAxisX, 3000);
            LTDMC.dmc_set_position_unit(usCardNum, usAxisY, 3000);
            LTDMC.dmc_set_position_unit(usCardNum, usAxisZ, 0);

            LTDMC.dmc_line_unit(usCardNum, usCoord, usAxisNum, new ushort[] { usAxisX, usAxisY, usAxisZ },  new double[] { 0, 0, 3000 }, usMode);
        }

        private void btn_CircleRadius_Click(object sender, EventArgs e)
        {
            ushort usAxisNum = 2; //插补轴数
            ushort usRadius; //插补半径

            //设置起始位置
            LTDMC.dmc_set_position_unit(usCardNum, usAxisX, 0);
            LTDMC.dmc_set_position_unit(usCardNum, usAxisY, 0);
            LTDMC.dmc_set_position_unit(usCardNum, usAxisZ, 0);

            usRadius = 1500;
            LTDMC.dmc_arc_move_radius_unit(usCardNum, usCoord, usAxisNum, new ushort[] { usAxisX, usAxisY }, new double[] { 0, 3000 }, usRadius, 1, 0, usMode);//
        }

        private void btn_CircleRadius3D_Click(object sender, EventArgs e)
        {
            ushort usAxisNum = 3; //插补轴数
            ushort usRadius; //插补半径

            //设置起始位置
            LTDMC.dmc_set_position_unit(usCardNum, usAxisX, 0);
            LTDMC.dmc_set_position_unit(usCardNum, usAxisY, 0);
            LTDMC.dmc_set_position_unit(usCardNum, usAxisZ, 0);

            usRadius = 1500;
            LTDMC.dmc_arc_move_radius_unit(usCardNum, usCoord, usAxisNum, new ushort[] { usAxisX, usAxisY, usAxisZ }, new double[] { 0, 3000, 2000 }, usRadius, 1, 3, usMode);//
        }

        private void btn_ThreePoint_Click(object sender, EventArgs e)
        {           
            ushort usAxisNum = 3; //插补轴数
            int nCircle = -1;//设置空间圆弧，圆弧圈数为0
            //设置起始位置
            LTDMC.dmc_set_position_unit(usCardNum, usAxisX, 0);
            LTDMC.dmc_set_position_unit(usCardNum, usAxisY, 0);
            LTDMC.dmc_set_position_unit(usCardNum, usAxisZ, 0);

            LTDMC.dmc_arc_move_3points_unit(usCardNum, usCoord, usAxisNum, new ushort[] { usAxisX, usAxisY, usAxisZ }, new double[] { 3000, 3000, 0 }, new double[] { 1500, 1500, 1500 }, nCircle, usMode);
        }

        private void btn_ThreePoint3D_Click(object sender, EventArgs e)
        {
            ushort usAxisNum = 3; //插补轴数
            int nCircle = 3;//设置空间圆弧，圆弧圈数为0
            //设置起始位置
            LTDMC.dmc_set_position_unit(usCardNum, usAxisX, 0);
            LTDMC.dmc_set_position_unit(usCardNum, usAxisY, 0);
            LTDMC.dmc_set_position_unit(usCardNum, usAxisZ, 0);

            LTDMC.dmc_arc_move_3points_unit(usCardNum, usCoord, usAxisNum, new ushort[] { usAxisX, usAxisY, usAxisZ }, new double[] { 0, 3000, 2000 }, new double[] { 1000, 1000, 1000 }, nCircle, usMode);
        }

        private void btn_Center_Click(object sender, EventArgs e)
        {
            ushort usAxisNum = 2; //插补轴数
            //设置起始位置
            LTDMC.dmc_set_position_unit(usCardNum, usAxisX, 0);
            LTDMC.dmc_set_position_unit(usCardNum, usAxisY, 0);
            LTDMC.dmc_set_position_unit(usCardNum, usAxisZ, 0);

            LTDMC.dmc_arc_move_center_unit(usCardNum, usCoord, usAxisNum, new ushort[] { usAxisX, usAxisY }, new double[] { 0, 3000 }, new double[] { 0, 1500 }, 1, 0, usMode);
        }

        private void btn_Center3D_Click(object sender, EventArgs e)
        {
            ushort usAxisNum = 3; //插补轴数
            //设置起始位置
            LTDMC.dmc_set_position_unit(usCardNum, usAxisX, 0);
            LTDMC.dmc_set_position_unit(usCardNum, usAxisY, 0);
            LTDMC.dmc_set_position_unit(usCardNum, usAxisZ, 0);

            LTDMC.dmc_arc_move_center_unit(usCardNum, usCoord, usAxisNum, new ushort[] { usAxisX, usAxisY, usAxisZ }, new double[] { 0, 3000, 2000 }, new double[] { 0, 1500, 0 }, 1, 3, usMode);
        }

        private void btn_Rect_Click(object sender, EventArgs e)
        {
            ushort usAxisNum = 2; //插补轴数
            ushort usCount = 6; //行数为6
            ushort usRectMode = 0; //设置矩形插补模式为逐行模式

            //设置起始位置
            LTDMC.dmc_set_position_unit(usCardNum, usAxisX, 0);
            LTDMC.dmc_set_position_unit(usCardNum, usAxisY, 0);
            LTDMC.dmc_set_position_unit(usCardNum, usAxisZ, 0);

            LTDMC.dmc_rectangle_move_unit(usCardNum, usCoord, usAxisNum, new ushort[] { usAxisX, usAxisY }, new double[] { 3000, 2000 }, new double[] { 700, 0 }, usCount, usRectMode, usMode);
        }

        private void btn_RectEx_Click(object sender, EventArgs e)
        {
            ushort usAxisNum = 2; //插补轴数
            ushort usCount = 4; //行数为4
            ushort usRectMode = 1; //设置矩形插补模式为渐开线模式

            //设置起始位置
            LTDMC.dmc_set_position_unit(usCardNum, usAxisX, 0);
            LTDMC.dmc_set_position_unit(usCardNum, usAxisY, 0);
            LTDMC.dmc_set_position_unit(usCardNum, usAxisZ, 0);

            LTDMC.dmc_rectangle_move_unit(usCardNum, usCoord, usAxisNum, new ushort[] { usAxisX, usAxisY }, new double[] { 3000, 2000 }, new double[] { 700, 0 }, usCount, usRectMode, usMode);
        }

        private void btn_Helix1_Click(object sender, EventArgs e)
        {
            ushort usAxisNum = 2; //插补轴数
            //设置起始位置
            LTDMC.dmc_set_position_unit(usCardNum, usAxisX, 0);
            LTDMC.dmc_set_position_unit(usCardNum, usAxisY, -1200);
            LTDMC.dmc_set_position_unit(usCardNum, usAxisZ, 0);

            LTDMC.dmc_arc_move_center_unit(usCardNum, usCoord, usAxisNum, new ushort[] { usAxisX, usAxisY }, new double[] { 500, 500 }, new double[] { 0, 800 }, 0, 2, usMode);
        }

        private void btn_Helix2_Click(object sender, EventArgs e)
        {
            ushort usAxisNum = 3; //插补轴数
            //设置起始位置
            LTDMC.dmc_set_position_unit(usCardNum, usAxisX, 0);
            LTDMC.dmc_set_position_unit(usCardNum, usAxisY, -1200);
            LTDMC.dmc_set_position_unit(usCardNum, usAxisZ, 0);

            LTDMC.dmc_arc_move_center_unit(usCardNum, usCoord, usAxisNum, new ushort[] { usAxisX, usAxisY, usAxisZ }, new double[] { 500, 500, 3000 }, new double[] { 0, 800, 0 }, 1, 3, usMode);  
        }

        private void btn_Helix3_Click(object sender, EventArgs e)
        {
            ushort usAxisNum = 2; //插补轴数
            //设置起始位置
            LTDMC.dmc_set_position_unit(usCardNum, usAxisX, 0);
            LTDMC.dmc_set_position_unit(usCardNum, usAxisY, 0);
            LTDMC.dmc_set_position_unit(usCardNum, usAxisZ, 0);

            LTDMC.dmc_arc_move_center_unit(usCardNum, usCoord, usAxisNum, new ushort[] { usAxisX, usAxisY }, new double[] { 2500, 2500 }, new double[] { 1000, 1000 }, 1, -3, usMode); 
        }

        private void btn_Helix4_Click(object sender, EventArgs e)
        {
            ushort usAxisNum = 2; //插补轴数
            //设置起始位置
            LTDMC.dmc_set_position_unit(usCardNum, usAxisX, 0);
            LTDMC.dmc_set_position_unit(usCardNum, usAxisY, 0);
            LTDMC.dmc_set_position_unit(usCardNum, usAxisZ, 0);

            LTDMC.dmc_arc_move_center_unit(usCardNum, usCoord, usAxisNum, new ushort[] { usAxisX, usAxisY }, new double[] { 0, 3000 }, new double[] { 0, 800 }, 1, 3, usMode);
        }

        private void btn_Helix5_Click(object sender, EventArgs e)
        {
            ushort usAxisNum = 3; //插补轴数
            //设置起始位置
            LTDMC.dmc_set_position_unit(usCardNum, usAxisX, 0);
            LTDMC.dmc_set_position_unit(usCardNum, usAxisY, 0);
            LTDMC.dmc_set_position_unit(usCardNum, usAxisZ, 0);

            LTDMC.dmc_arc_move_center_unit(usCardNum, usCoord, usAxisNum, new ushort[] { usAxisX, usAxisY, usAxisZ }, new double[] { 0, 3000, 3000 }, new double[] { 0, 800, 0 }, 1, 3, usMode);  
        }

        private void timer1_Tick(object sender, EventArgs e)
        {
            double XSpeed = 0;
            LTDMC.dmc_read_current_speed_unit(usCardNum, usAxisX, ref XSpeed);
            texBox_CurSpeedX.Text = XSpeed.ToString();
            double YSpeed = 0;
            LTDMC.dmc_read_current_speed_unit(usCardNum, usAxisY, ref YSpeed);
            texBox_CurSpeedY.Text = YSpeed.ToString();
            double ZSpeed = 0;
            LTDMC.dmc_read_current_speed_unit(usCardNum, usAxisZ, ref ZSpeed);
            texBox_CurSpeedZ.Text = ZSpeed.ToString();

            double XPos = 0;
            LTDMC.dmc_get_position_unit(usCardNum, usAxisX, ref XPos);
            texBox_CurPosX.Text = XPos.ToString();
            double YPos = 0;
            LTDMC.dmc_get_position_unit(usCardNum, usAxisY, ref YPos);
            texBox_CurPosY.Text = YPos.ToString();
            double ZPos = 0;
            LTDMC.dmc_get_position_unit(usCardNum, usAxisZ, ref ZPos);
            texBox_CurPosZ.Text = ZPos.ToString();

            switch (LTDMC.dmc_conti_get_run_state(usCardNum, 0))
            {
                case 0:
                    texBox_CoordStatus.Text = "运动中";
                    break;
                case 1:
                    texBox_CoordStatus.Text = "暂停中";
                    break;
                case 2:
                    texBox_CoordStatus.Text = "正常停止";
                    break;
                case 3:
                    texBox_CoordStatus.Text = "未启动";
                    break;
                case 4:
                    texBox_CoordStatus.Text = "空闲";
                    break;
            }
            // 绘制轨迹
            if (arrPointListX.Count > 0)
            {
                if (arrPointListX[arrPointListX.Count - 1] != XPos || arrPointListY[arrPointListY.Count - 1] != YPos || arrPointListZ[arrPointListZ.Count - 1] != ZPos)
                {
                    arrPointListX.Add(XPos);
                    arrPointListY.Add(YPos);
                    arrPointListZ.Add(ZPos);
                    DrawPosImage();
                }
            }
            else
            {
                arrPointListX.Add(XPos);
                arrPointListY.Add(YPos);
                arrPointListZ.Add(ZPos);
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
