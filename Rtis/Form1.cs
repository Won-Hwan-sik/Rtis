using Quartz;
using System;
using System.Diagnostics;
using System.Windows.Forms;

namespace Rtis
{
    public partial class Form1 : Form
    {
        private static RTIS_OpenAPI hPMS_OpenAPI = new RTIS_OpenAPI();
        private static QuartzScheduleMain startScheduleMain = new QuartzScheduleMain();
        private static IJobExecutionContext context = null;

        public Form1()
        {
            InitializeComponent();
        }

        private void btnExit_Click(object sender, EventArgs e)
        {
            DependencyStop();
            startScheduleMain.scStop();
            this.Close();

        }

        private async void DependencyStart()
        {
            GlobalLog.LogEvent(EventLogEntryType.Information, $"SQL Dependency Start");
            await new HDEC.SaveDailyConInfo().SqlDependencyStart();
            await new HDEC.SaveConMixerDetailInfo().SqlDependencyStart();
            await new HDEC.SaveConMixerDetailInfoSuperPrint().SqlDependencyStart();

        }

        private void DependencyStop()
        {
            GlobalLog.LogEvent(EventLogEntryType.Information, $"SQL Dependency Stop");
            new HDEC.SaveDailyConInfo().SqlDependencyStop();
            new HDEC.SaveConMixerDetailInfo().SqlDependencyStop();
            new HDEC.SaveConMixerDetailInfoSuperPrint().SqlDependencyStop();

        }

        private void btnSchStart_Click(object sender, EventArgs e)
        {
            GlobalLog.LogEvent(EventLogEntryType.Information, $"Scheduler Start");
            startScheduleMain.scStart();

        }

        private void btnSchStandby_Click(object sender, EventArgs e)
        {
            GlobalLog.LogEvent(EventLogEntryType.Information, $"Scheduler Standby");
            startScheduleMain.scStandby();

        }

        private void btnSchStop_Click(object sender, EventArgs e)
        {
            GlobalLog.LogEvent(EventLogEntryType.Information, $"Scheduler Stop");
            startScheduleMain.scStop();
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            GlobalLog.obj = this;
            Common.RTISConfig();         // 기초설정

            #if !DEBUG                      // Release에서만 실행
            DependencyStart();              // SQL Dependency 실행
            btnSchStart_Click(sender, e);   // 스케쥴러 실행
            #endif

            ChkProcess();               // 실행중인 Process Check

        }

        private void ChkProcess()
        {
            string processName = System.Diagnostics.Process.GetCurrentProcess().ProcessName;

            // 실행 중인 프로세스가 있는지 확인
            Process[] processes = Process.GetProcessesByName(processName);
            for (int i = 0; i < processes.Length - 1; i++)
            {
                // MessageBox.Show(string.Format("'{0}' 프로그램이 이미 실행 중입니다.", System.Diagnostics.Process.GetCurrentProcess().ProcessName));
                // GlobalLog.LogEvent(EventLogEntryType.Information, $"Process : {processes[0].ProcessName} Stop");
                // 첫 번째 기존 인스턴스 종료
                processes[i].Kill();
            }

        }

        private async void btnSaveConMixerDetailInfo_Click(object sender, EventArgs e)
        {
            await new HDEC.SaveConMixerDetailInfo().Execute(context);
        }

        private async void btnSaveConMixerDetailInfoSuperPrint_Click(object sender, EventArgs e)
        {
            await new HDEC.SaveConMixerDetailInfoSuperPrint().Execute(context);
        }

        private async void btnSaveDailyConInfo_Click(object sender, EventArgs e)
        {

            await new HDEC.SaveDailyConInfo().Execute(context);
        }

        private async void btnSaveConMixerLocationInfo_Click(object sender, EventArgs e)
        {
            await new HDEC.SaveConMixerLocationInfo().Execute(context);
        }
    }
}
