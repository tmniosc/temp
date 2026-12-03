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

namespace IO
{
    public partial class Form1 : Form
    {
        private ushort usCardNum = 0;

        public Form1()
        {
            InitializeComponent();
        }
        Label[] arrLabel = new Label[24];
        Button[] arrButton = new Button[24];//定义输出IO的按钮控件
        private void Ctr_Build()       //创建界面控件子程序
        {           
            for (int i = 0; i < 8; i++)
            {
                arrLabel[i] = new Label();
                groupBox1.Controls.Add(arrLabel[i]);
                arrLabel[i].Size = new Size(40,25);
                arrLabel[i].Location = new Point(19 + ((i) % 8 * 50), 27 + (i) / 8 * 40);
                arrLabel[i].BackColor = Color.Red;
                arrLabel[i].Text = string.Format("In{0}", i);
                arrLabel[i].TextAlign = ContentAlignment.MiddleCenter;
            }

            for (int i = 8; i <24; i++)
            {
                arrLabel[i] = new Label();
                groupBox5.Controls.Add(arrLabel[i]);
                arrLabel[i].Size = new Size(40, 25);
                arrLabel[i].Location = new Point(70 + (((i) % 8-1) * 50), 20 + ((i) / 8-1) * 40);
                arrLabel[i].BackColor = Color.Red;
                arrLabel[i].Text = string.Format("In{0}", i-8);
                arrLabel[i].TextAlign = ContentAlignment.MiddleCenter;
            }


            for (int i = 0; i < 8; i++)
            {
                arrButton[i] = new Button();
                groupBox2.Controls.Add(arrButton[i]);
                arrButton[i].Size = new Size(50, 30);
                arrButton[i].Location = new Point(19 + (i) % 8 * 50, 20 + (i) / 8 * 40);
                arrButton[i].Text = string.Format("Out{0}", i);
            }
            for (int i = 8; i < 24; i++)
            {
                arrButton[i] = new Button();
                groupBox6.Controls.Add(arrButton[i]);
                arrButton[i].Size = new Size(50, 30);
                arrButton[i].Location = new Point(19 + (i-8) % 8 * 50, 20 + (i-8) / 8 * 40);
                arrButton[i].Text = string.Format("Out{0}", i-8);
            }
            arrButton[0].Click += new System.EventHandler(MyOutBtn0_Click);      //注册Out0按钮事件
            arrButton[1].Click += new System.EventHandler(MyOutBtn1_Click);      //注册Out1按钮事件
            arrButton[2].Click += new System.EventHandler(MyOutBtn2_Click);      //注册Out2按钮事件
            arrButton[3].Click += new System.EventHandler(MyOutBtn3_Click);      //注册Out3按钮事件
            arrButton[4].Click += new System.EventHandler(MyOutBtn4_Click);      //注册Out4按钮事件
            arrButton[5].Click += new System.EventHandler(MyOutBtn5_Click);      //注册Out5按钮事件
            arrButton[6].Click += new System.EventHandler(MyOutBtn6_Click);      //注册Out6按钮事件
            arrButton[7].Click += new System.EventHandler(MyOutBtn7_Click);      //注册Out7按钮事件
            arrButton[8].Click += new System.EventHandler(MyOutBtn8_Click);      //注册Out8按钮事件
            arrButton[9].Click += new System.EventHandler(MyOutBtn9_Click);      //注册Out9按钮事件
            arrButton[10].Click += new System.EventHandler(MyOutBtn10_Click);      //注册Out10按钮事件
            arrButton[11].Click += new System.EventHandler(MyOutBtn11_Click);      //注册Out11按钮事件           
            arrButton[12].Click += new System.EventHandler(MyOutBtn12_Click);      //注册Out12按钮事件
            arrButton[13].Click += new System.EventHandler(MyOutBtn13_Click);      //注册Out13按钮事件
            arrButton[14].Click += new System.EventHandler(MyOutBtn14_Click);      //注册Out14按钮事件
            arrButton[15].Click += new System.EventHandler(MyOutBtn15_Click);      //注册Out15按钮事件
            arrButton[16].Click += new System.EventHandler(MyOutBtn16_Click);      //注册Out16按钮事件
            arrButton[17].Click += new System.EventHandler(MyOutBtn17_Click);      //注册Out17按钮事件
            arrButton[18].Click += new System.EventHandler(MyOutBtn18_Click);      //注册Out18按钮事件
            arrButton[19].Click += new System.EventHandler(MyOutBtn19_Click);      //注册Out19按钮事件
            arrButton[20].Click += new System.EventHandler(MyOutBtn20_Click);      //注册Out20按钮事件
            arrButton[21].Click += new System.EventHandler(MyOutBtn21_Click);      //注册Out21按钮事件
            arrButton[22].Click += new System.EventHandler(MyOutBtn22_Click);      //注册Out22按钮事件
            arrButton[23].Click += new System.EventHandler(MyOutBtn23_Click);      //注册Out23按钮事件

        }
        private void MyOutBtn0_Click(object sender, EventArgs e)     //Out0按钮事件
        {
            if (LTDMC.dmc_read_outbit(usCardNum, 0) == 0)   //如果当前为输出低电平
            { LTDMC.dmc_write_outbit(usCardNum, 0, 1); }    //输出高电平
            else
            { LTDMC.dmc_write_outbit(usCardNum, 0, 0); }    //输出低电平
        }

        private void MyOutBtn1_Click(object sender, EventArgs e)     //Out1按钮事件
        {
            if (LTDMC.dmc_read_outbit(usCardNum, 1) == 0)   //如果当前为输出低电平
            { LTDMC.dmc_write_outbit(usCardNum, 1, 1); }    //输出高电平
            else
            { LTDMC.dmc_write_outbit(usCardNum, 1, 0); }    //输出低电平
        }

        private void MyOutBtn2_Click(object sender, EventArgs e)     //Out2按钮事件
        {
            if (LTDMC.dmc_read_outbit(usCardNum, 2) == 0)   //如果当前为输出低电平
            { LTDMC.dmc_write_outbit(usCardNum, 2, 1); }    //输出高电平
            else
            { LTDMC.dmc_write_outbit(usCardNum, 2, 0); }    //输出低电平
        }

        private void MyOutBtn3_Click(object sender, EventArgs e)     //Out3按钮事件
        {
            if (LTDMC.dmc_read_outbit(usCardNum, 3) == 0)   //如果当前为输出低电平
            { LTDMC.dmc_write_outbit(usCardNum, 3, 1); }    //输出高电平
            else
            { LTDMC.dmc_write_outbit(usCardNum, 3, 0); }    //输出低电平
        }

        private void MyOutBtn4_Click(object sender, EventArgs e)     //Out4按钮事件
        {
            if (LTDMC.dmc_read_outbit(usCardNum, 4) == 0)   //如果当前为输出低电平
            { LTDMC.dmc_write_outbit(usCardNum, 4, 1); }    //输出高电平
            else
            { LTDMC.dmc_write_outbit(usCardNum, 4, 0); }    //输出低电平
        }

        private void MyOutBtn5_Click(object sender, EventArgs e)     //Out5按钮事件
        {
            if (LTDMC.dmc_read_outbit(usCardNum, 5) == 0)   //如果当前为输出低电平
            { LTDMC.dmc_write_outbit(usCardNum, 5, 1); }    //输出高电平
            else
            { LTDMC.dmc_write_outbit(usCardNum, 5, 0); }    //输出低电平
        }

        private void MyOutBtn6_Click(object sender, EventArgs e)     //Out6按钮事件
        {
            if (LTDMC.dmc_read_outbit(usCardNum, 6) == 0)   //如果当前为输出低电平
            { LTDMC.dmc_write_outbit(usCardNum, 6, 1); }    //输出高电平
            else
            { LTDMC.dmc_write_outbit(usCardNum, 6, 0); }    //输出低电平
        }

        private void MyOutBtn7_Click(object sender, EventArgs e)     //Out7按钮事件
        {
            if (LTDMC.dmc_read_outbit(usCardNum, 7) == 0)   //如果当前为输出低电平
            { LTDMC.dmc_write_outbit(usCardNum, 7, 1); }    //输出高电平
            else
            { LTDMC.dmc_write_outbit(usCardNum, 7, 0); }    //输出低电平
        }

        private void MyOutBtn8_Click(object sender, EventArgs e)     //Out8按钮事件
        {
            if (LTDMC.dmc_read_outbit(usCardNum, 8) == 0)   //如果当前为输出低电平
            { LTDMC.dmc_write_outbit(usCardNum, 8, 1); }    //输出高电平
            else
            { LTDMC.dmc_write_outbit(usCardNum, 8, 0); }    //输出低电平
        }
        private void MyOutBtn9_Click(object sender, EventArgs e)     //Out9按钮事件
        {
            if (LTDMC.dmc_read_outbit(usCardNum, 9) == 0)   //如果当前为输出低电平
            { LTDMC.dmc_write_outbit(usCardNum, 9, 1); }    //输出高电平
            else
            { LTDMC.dmc_write_outbit(usCardNum, 9, 0); }    //输出低电平
        }

        private void MyOutBtn10_Click(object sender, EventArgs e)     //Out10按钮事件
        {
            if (LTDMC.dmc_read_outbit(usCardNum, 10) == 0)   //如果当前为输出低电平
            { LTDMC.dmc_write_outbit(usCardNum, 10, 1); }    //输出高电平
            else
            { LTDMC.dmc_write_outbit(usCardNum, 10, 0); }    //输出低电平
        }

        private void MyOutBtn11_Click(object sender, EventArgs e)     //Out11按钮事件
        {
            if (LTDMC.dmc_read_outbit(usCardNum, 11) == 0)   //如果当前为输出低电平
            { LTDMC.dmc_write_outbit(usCardNum, 11, 1); }    //输出高电平
            else
            { LTDMC.dmc_write_outbit(usCardNum, 11, 0); }    //输出低电平
        }

        private void MyOutBtn12_Click(object sender, EventArgs e)     //Out12按钮事件
        {
            if (LTDMC.dmc_read_outbit(usCardNum, 12) == 0)   //如果当前为输出低电平
            { LTDMC.dmc_write_outbit(usCardNum, 12, 1); }    //输出高电平
            else
            { LTDMC.dmc_write_outbit(usCardNum, 12, 0); }    //输出低电平
        }

        private void MyOutBtn13_Click(object sender, EventArgs e)     //Out13按钮事件
        {
            if (LTDMC.dmc_read_outbit(usCardNum, 13) == 0)   //如果当前为输出低电平
            { LTDMC.dmc_write_outbit(usCardNum, 13, 1); }    //输出高电平
            else
            { LTDMC.dmc_write_outbit(usCardNum, 13, 0); }    //输出低电平
        }

        private void MyOutBtn14_Click(object sender, EventArgs e)     //Out14按钮事件
        {
            if (LTDMC.dmc_read_outbit(usCardNum, 14) == 0)   //如果当前为输出低电平
            { LTDMC.dmc_write_outbit(usCardNum, 14, 1); }    //输出高电平
            else
            { LTDMC.dmc_write_outbit(usCardNum, 14, 0); }    //输出低电平
        }

        private void MyOutBtn15_Click(object sender, EventArgs e)     //Out15按钮事件
        {
            if (LTDMC.dmc_read_outbit(usCardNum, 15) == 0)   //如果当前为输出低电平
            { LTDMC.dmc_write_outbit(usCardNum, 15, 1); }    //输出高电平
            else
            { LTDMC.dmc_write_outbit(usCardNum, 15, 0); }    //输出低电平
        }

        private void MyOutBtn16_Click(object sender, EventArgs e)     //Out16按钮事件
        {
            if (LTDMC.dmc_read_outbit(usCardNum, 16) == 0)   //如果当前为输出低电平
            { LTDMC.dmc_write_outbit(usCardNum, 16, 1); }    //输出高电平
            else
            { LTDMC.dmc_write_outbit(usCardNum, 16, 0); }    //输出低电平
        }

        private void MyOutBtn17_Click(object sender, EventArgs e)     //Out17按钮事件
        {
            if (LTDMC.dmc_read_outbit(usCardNum, 17) == 0)   //如果当前为输出低电平
            { LTDMC.dmc_write_outbit(usCardNum, 17, 1); }    //输出高电平
            else
            { LTDMC.dmc_write_outbit(usCardNum, 17, 0); }    //输出低电平
        }
        private void MyOutBtn18_Click(object sender, EventArgs e)     //Out18按钮事件
        {
            if (LTDMC.dmc_read_outbit(usCardNum, 18) == 0)   //如果当前为输出低电平
            { LTDMC.dmc_write_outbit(usCardNum, 18, 1); }    //输出高电平
            else
            { LTDMC.dmc_write_outbit(usCardNum, 18, 0); }    //输出低电平
        }

        private void MyOutBtn19_Click(object sender, EventArgs e)     //Out19按钮事件
        {
            if (LTDMC.dmc_read_outbit(usCardNum, 19) == 0)   //如果当前为输出低电平
            { LTDMC.dmc_write_outbit(usCardNum, 19, 1); }    //输出高电平
            else
            { LTDMC.dmc_write_outbit(usCardNum, 19, 0); }    //输出低电平
        }
        private void MyOutBtn20_Click(object sender, EventArgs e)     //Out20按钮事件
        {
            if (LTDMC.dmc_read_outbit(usCardNum, 20) == 0)   //如果当前为输出低电平
            { LTDMC.dmc_write_outbit(usCardNum, 20, 1); }    //输出高电平
            else
            { LTDMC.dmc_write_outbit(usCardNum, 20, 0); }    //输出低电平
        }
        private void MyOutBtn21_Click(object sender, EventArgs e)     //Out21按钮事件
        {
            if (LTDMC.dmc_read_outbit(usCardNum, 21) == 0)   //如果当前为输出低电平
            { LTDMC.dmc_write_outbit(usCardNum, 21, 1); }    //输出高电平
            else
            { LTDMC.dmc_write_outbit(usCardNum, 21, 0); }    //输出低电平
        }
        private void MyOutBtn22_Click(object sender, EventArgs e)     //Out22按钮事件
        {
            if (LTDMC.dmc_read_outbit(usCardNum, 22) == 0)   //如果当前为输出低电平
            { LTDMC.dmc_write_outbit(usCardNum, 22, 1); }    //输出高电平
            else
            { LTDMC.dmc_write_outbit(usCardNum, 22, 0); }    //输出低电平
        }
        private void MyOutBtn23_Click(object sender, EventArgs e)     //Out23按钮事件
        {
            if (LTDMC.dmc_read_outbit(usCardNum, 23) == 0)   //如果当前为输出低电平
            { LTDMC.dmc_write_outbit(usCardNum, 23, 1); }    //输出高电平
            else
            { LTDMC.dmc_write_outbit(usCardNum, 23, 0); }    //输出低电平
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

            Ctr_Build();            
            timer1.Start();
        }

        
        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            timer1.Stop();
            LTDMC.dmc_board_close();
        }

        private void timer1_Tick(object sender, EventArgs e)
        {
            for (ushort i = 0; i < 24; i++)
            {
                if (LTDMC.dmc_read_inbit(usCardNum, i) == 0)
                {
                    arrLabel[i].BackColor = Color.Green;
                }
                else
                {
                    arrLabel[i].BackColor = Color.Red;
                }
            }

            for (ushort i = 0; i < 24; i++)
            {
                if (LTDMC.dmc_read_outbit(usCardNum, i) == 0)
                {
                    arrButton[i].BackColor = Color.Green;
                }
                else
                {
                    arrButton[i].BackColor = Color.Red;
                }
            }

            //IO数量
            ushort usTotalIn =  0;
            ushort usTotalOut = 0;
            LTDMC.nmc_get_total_ionum(usCardNum, ref usTotalIn, ref usTotalOut);
            textBox_InNum.Text = usTotalIn.ToString();
            textBox_OutNum.Text = usTotalOut.ToString();                       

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
           

        private void buttonExit_Click(object sender, EventArgs e)
        {
            this.Close();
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
