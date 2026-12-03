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

namespace AD_DA
{
    public partial class Form1 : Form
    {
        private ushort usCardNum = 0;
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
        }

        private void button_SetDA0_Click(object sender, EventArgs e)
        {
            //设置DA0输出，软件值写入值=设置电压值*10000
            LTDMC.nmc_write_rxpdo_extra(usCardNum, 2, 0, 2, Convert.ToInt32(Convert.ToDouble(textBox_DA0.Text) * 10000));
        }

        private void button_SetDA1_Click(object sender, EventArgs e)
        {
            //设置DA1输出，软件值写入值=设置电压值*10000
            LTDMC.nmc_write_rxpdo_extra(usCardNum, 2, 2, 2, Convert.ToInt32(Convert.ToDouble(textBox_DA1.Text) * 10000));
        }

        private void button_SetADControl_Click(object sender, EventArgs e)
        {
            //设置模拟量模块  DA输出使能，AD输入采样4通道
            short sRtn = LTDMC.nmc_write_rxpdo_extra(usCardNum, 2, 4, 2, 257);    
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

        private void button_Exit_Click(object sender, EventArgs e)
        {
            this.Close();
        }

        private void timer1_Tick(object sender, EventArgs e)
        {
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
            //读取EtherCAT总线 ADDA数
            ushort TotalADIn = 0;
            ushort TotalDAOut = 0;
            LTDMC.nmc_get_total_adcnum(usCardNum, ref TotalADIn, ref TotalDAOut);
            textBox_ADNum.Text = TotalADIn.ToString();
            textBox_DANum.Text = TotalDAOut.ToString();
            //读取各通道电压值
            int[] ADValue = new int[4];
            for (ushort i = 0; i < 4; i++)
            {
                LTDMC.nmc_read_txpdo_extra(usCardNum, 2, Convert.ToUInt16(i * 2), 2, ref ADValue[i]);
            }
            textBox_AD0.Text = (Convert.ToDouble(ADValue[0]) / 10000).ToString();
            textBox_AD1.Text = (Convert.ToDouble(ADValue[1]) / 10000).ToString();
            textBox_AD2.Text = (Convert.ToDouble(ADValue[2]) / 10000).ToString();
            textBox_AD3.Text = (Convert.ToDouble(ADValue[3]) / 10000).ToString();
        }


    }
}
