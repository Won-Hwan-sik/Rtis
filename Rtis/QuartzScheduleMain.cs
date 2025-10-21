using Quartz;
using Quartz.Impl;
using System;
using System.Collections.Specialized;
using System.Diagnostics;

namespace Rtis
{
    public class QuartzScheduleMain
    {
        private static StdSchedulerFactory _schedulerFactory { get; set; }
        private static IScheduler _scheduler { get; set; }

        // await Task.WhenAll(eggTask, baconTask, toastTask); 전달된 Task 객체가 완료되었을때 Task 형식 반환
        // https://m.blog.naver.com/okcharles/221558134625 참고
        // 비동기식에서 앞 메소드가 완료되었을때를 확인하기 위함

        public async void scStart()
        {
            // Quartz Scheduler 인스턴스 생성
            _schedulerFactory = new StdSchedulerFactory();

            NameValueCollection properties = new NameValueCollection();

            try
            {
                if (_scheduler == null)
                {
                    _scheduler = await SchedulerBuilder.Create(properties)
                        .UseDefaultThreadPool(x => x.MaxConcurrency = 100)    // 작업수
                        .BuildScheduler();

                    // 실제 적용
                    HDEC_SaveConMixerLocationInfo_Scheduler();     // 현대건설 믹서트럭 정보

                    await _scheduler.Start(); // 스케쥴러 시작

                }
            }
            catch (SchedulerException ex)
            {
                string methodName = System.Reflection.MethodBase.GetCurrentMethod().Name;
                GlobalLog.LogEvent(EventLogEntryType.Error, $"{methodName} : {ex.Message}");
            }
        }

        public async void scStop()
        {
            if (_scheduler != null)
            {
                await _scheduler.Shutdown();
                _scheduler = null;
            }
        }

        public async void scStandby()
        {
            if (_scheduler != null)
            {
                await _scheduler.Standby();

            }
        }

        // JOB처리 메소드
        private void ScheduleJob<T>(string jobName, string cronExpression) where T : IJob
        {
            IJobDetail job = JobBuilder.Create<T>().WithIdentity(jobName, "DEFAULT_GROUP").Build();
            ITrigger trigger = TriggerBuilder.Create().WithIdentity($"{jobName}_CRON", "DEFAULT_GROUP").StartNow().WithCronSchedule(cronExpression).Build();
            _scheduler.ScheduleJob(job, trigger);
        }

        #region ■ 스케쥴 Set
        public void HDEC_SaveConMixerLocationInfo_Scheduler()
        {
            try
            {
                Random random = new Random();

                ScheduleJob<HDEC.SaveConMixerLocationInfo>("SaveConMixerLocationInfo", "10 * * * * ?");   // 매 10초 마다 실행
                ScheduleJob<HDEC.ReProcess>("ReProcess", "30 * * * * ?");   // 매분 30초 마다 실행
            }
            catch (Exception ex)
            {
                string methodName = System.Reflection.MethodBase.GetCurrentMethod().Name;
                GlobalLog.LogEvent(EventLogEntryType.Error, $"{methodName} : {ex.Message}");

            }
        }
        #endregion ■ 스케쥴 Set
    }
}
