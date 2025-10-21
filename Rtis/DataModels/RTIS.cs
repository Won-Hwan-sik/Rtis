using Quartz;
using Rtis.DataTables;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;

namespace Rtis
{
    public class HDEC
    {
        private static DataSet _ds = new DataSet();
        private static TdsRTIS _tdsHDEC = new TdsRTIS();
        private static RTIS_OpenAPI hPMS_OpenAPI = new RTIS_OpenAPI();
        private static SqlDependency _dependency { get; set; }
        private static Func<dynamic, object[]> GetParameters { get; set; }
        private string sUrl = (Common.requestBody.sInterfaceID.ToUpper() == "DEV" ? "https://gs-rtis-dev.gsenc.com" : "https://gs-rtis.gsenc.com");
        private string sVendor = Common.requestBody.vendorCode;

        /// <summary>
        /// 차량 위치정보외 실시간 처리 되지 않았을 경우 처리하기 위한 로직
        /// </summary>
        public class ReProcess : HDEC, IJob
        {
            IJobExecutionContext context = null;

            public async Task Execute(IJobExecutionContext context)
            {
                try
                {
                    await new SaveDailyConInfo().Execute(context);
                    await Task.Delay(5000);
                    await new SaveConMixerDetailInfo().Execute(context);
                    await Task.Delay(5000);
                    await new SaveConMixerDetailInfoSuperPrint().Execute(context);
                }
                catch (Exception ex)
                {
                    GlobalLog.LogEvent(EventLogEntryType.Error, $"{this.GetType().Name} : {ex.Message}");
                }

            }
        }

        /// <summary>
        /// 당일 타설량 
        /// </summary>
        public class SaveDailyConInfo : HDEC, IJob
        {
            public int Id { get; set; }
            public string LTime { get; set; }
            public string PjtCode { get; set; }
            public string SplrCode { get; set; }
            public string PourDate { get; set; }
            public string PourNo { get; set; }
            public int SchdPourQty { get; set; }
            public string Result { get; set; }

            public async Task<List<SaveDailyConInfo>> GetRequestBody()
            {
                //await Task.Delay(TimeSpan.FromSeconds(60));

                string sqlScript = string.Empty;
                string methodName = System.Reflection.MethodBase.GetCurrentMethod().Name;
                List<SaveDailyConInfo> retValue;

                try
                {
                    sqlScript = string.Format($@"
                        SELECT  [Id]
                                , [PjtCode]
                                , [SplrCode]
                                , [PourDate]
                                , [PourNo]
                                , [SchdPourQty]
                        FROM    [DBO].[SaveDailyConInfo]
                        WHERE   ([Result] IS NULL) OR (UPPER([Result]) <> 'YES')
                        AND     VENDOR = '{sVendor}'
                        and PourDate >= '2025-10-15'
                        ;
                        "
                    );

                    _ds = await Common.DbExecute(sqlScript, "select");

                    _tdsHDEC.SaveDailyConInfo.Clear();
                    _tdsHDEC.SaveDailyConInfo.Merge(_ds.Tables[0], false, MissingSchemaAction.Ignore);

                    retValue = _tdsHDEC.SaveDailyConInfo.AsEnumerable().Select(x => new SaveDailyConInfo()
                    {
                        Id = x.Field<int>("Id"),
                        PjtCode = x.Field<string>("PjtCode"),
                        SplrCode = x.Field<string>("SplrCode"),
                        PourDate = x.Field<string>("PourDate"),
                        PourNo = x.Field<string>("PourNo"),
                        SchdPourQty = x.Field<int>("SchdPourQty"),
                    }).ToList();

                }
                catch (Exception ex)
                {
                    GlobalLog.LogEvent(EventLogEntryType.Error, $"{this.GetType().Name} {methodName} : {ex.Message}");
                    return retValue = null;

                }

                return retValue;
            }

            public async Task Execute(IJobExecutionContext context)
            {
                try
                {
                    var dtResult = new List<SaveDailyConInfo>();
                    dtResult = await this.GetRequestBody();

                    if (dtResult.Count > 0)
                    {
                        foreach (var rvResult in dtResult)
                        {
                            await ProcSet(rvResult);
                        }
                    }
                }
                catch (Exception ex)
                {
                    GlobalLog.LogEvent(EventLogEntryType.Error, $"{this.GetType().Name} : {ex.Message}");
                }

            }

            private async Task ProcSet(SaveDailyConInfo saveDailyConInfo)
            {
                string currentTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                string currentDate = DateTime.Now.ToString("yyyy-MM-dd");

                string destUrl = sUrl + "/SaveDailyConInfo";

                string json = $@"{{
                    ""LTime"": ""{currentTime}"",
                    ""PjtCode"": ""{saveDailyConInfo.PjtCode}"",
                    ""SplrCode"": ""{saveDailyConInfo.SplrCode}"",
                    ""PourDate"": ""{DateTime.Parse(saveDailyConInfo.PourDate).ToString("yyyy-MM-dd")}"",
                    ""PourNo"": ""{saveDailyConInfo.PourNo}"",
                    ""SchdPourQty"": {saveDailyConInfo.SchdPourQty}
                }}";

                string methodName = System.Reflection.MethodBase.GetCurrentMethod().Name;

                try
                {
                    Dictionary<string, string> dict = await hPMS_OpenAPI.Post(json, destUrl, $"{this.GetType().Name} - {saveDailyConInfo.Id.ToString()}");

                    if ("YES".Equals((string)dict["Result"].ToUpper()))          // 정상처리
                    {
                        await this.SetResult(currentTime, (string)dict["Result"], saveDailyConInfo);
                    }
                    else                                                    // 오류 처리
                    {
                        string resultMsg = (string)dict["Result"];
                        throw new OpenApiException("Error", $"{currentTime} {this.GetType().Name} {resultMsg}");
                    }
                }
                catch (OpenApiException ex)
                {
                    GlobalLog.LogEvent(EventLogEntryType.Error, $"{this.GetType().Name} [{ex.ResultCode}] : {ex.ResultMessage}");
                }
                //                GlobalLog.LogEvent(EventLogEntryType.Information, $"{this.GetType().Name} {methodName}");

            }

            public async Task<bool> SetResult(string LTime, string Result, SaveDailyConInfo saveDailyConInfo)
            {
                string sqlScript = string.Empty;
                string methodName = System.Reflection.MethodBase.GetCurrentMethod().Name;

                try
                {
                    sqlScript += string.Format($@"
                        UPDATE  A
                        SET     A.[LTime] = '{LTime}'
                                , A.[Result] = '{Result}'
                        FROM    [dbo].[SaveDailyConInfo] A
                        WHERE   1 = 1
                        AND     A.[Id] = '{saveDailyConInfo.Id}'
                        "
                    );

                    await Common.DbExecute(sqlScript);      // DB 실행

                }
                catch (Exception ex)
                {
                    GlobalLog.LogEvent(EventLogEntryType.Error, $"{this.GetType().Name} {methodName} : {ex.Message}");
                    return false;

                }

                return true;
            }

            public async Task SqlDependencyStart()
            {
                try
                {
                    SqlDependency.Start(Common.connectionString);

                    using (var connection = new SqlConnection(Common.connectionString))
                    {
                        await connection.OpenAsync();

                        using (var command = new SqlCommand($"SELECT [Id], [PjtCode], [SplrCode], [PourDate], [PourNo], [SchdPourQty] FROM [dbo].[SaveDailyConInfo]", connection))
                        {
                            //command.CommandTimeout = 30;
                            command.Notification = null;

                            _dependency = new SqlDependency(command);
                            _dependency.OnChange += OnDependencyChange;

                            using (var reader = await command.ExecuteReaderAsync())
                            {
                                GlobalLog.LogEvent(EventLogEntryType.Information, $"{this.GetType().Name} SQL Dependency Ready");

                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    // 예외를 로깅합니다.
                    GlobalLog.LogEvent(EventLogEntryType.Error, $"SqlDependencyStart() 호출 중 오류 발생: {ex.Message}");
                }
            }

            private async void OnDependencyChange(object sender, SqlNotificationEventArgs e)
            {
                // 예외 처리를 위해 별도의 비동기 메서드를 호출
                await HandleDependencyChangeAsync(e).ConfigureAwait(false);
            }

            private async Task HandleDependencyChangeAsync(SqlNotificationEventArgs e)
            {
                try
                {
                    if (e.Info == SqlNotificationInfo.Insert || e.Info == SqlNotificationInfo.Update)
                    {
                        GlobalLog.LogEvent(EventLogEntryType.Information, $"{this.GetType().Name} SQL Notification received: {e.Info}");
                        await Execute(null);
                    }

                    await CleanUpDependency();
                }
                catch (Exception ex)
                {
                    GlobalLog.LogEvent(EventLogEntryType.Error, $"HandleDependencyChangeAsync() 호출 중 오류 발생: {ex.Message}");
                }
            }

            private async Task CleanUpDependency()
            {
                try
                {
                    if (_dependency != null)
                    {
                        _dependency.OnChange -= OnDependencyChange;
                        _dependency = null;
                        SqlDependency.Stop(Common.connectionString);
                        await SqlDependencyStart();
                    }
                }
                catch (Exception ex)
                {
                    GlobalLog.LogEvent(EventLogEntryType.Error, $"CleanUpDependency() 호출 중 오류 발생: {ex.Message}");
                }
            }

            public void SqlDependencyStop()
            {
                // Stop 호출 전에 _dependency의 상태 확인
                if (_dependency != null)
                {
                    SqlDependency.Stop(Common.connectionString);
                    _dependency = null;
                }
            }

        }

        /// <summary>
        /// 차량 위치정보 
        /// </summary>
        public class SaveConMixerLocationInfo : HDEC, IJob
        {
            public int Id { get; set; }
            public string LTime { get; set; }
            public string PjtCode { get; set; }
            public string SplrCode { get; set; }
            public string VehicNo { get; set; }
            public string VehicMgtNo { get; set; }
            public string InvoNo { get; set; }
            public string PourNo { get; set; }
            public string VehicLat { get; set; }
            public string VehicLng { get; set; }
            public string Result { get; set; }

            public async Task<List<SaveConMixerLocationInfo>> GetRequestBody()
            {
                //await Task.Delay(TimeSpan.FromSeconds(60));

                string sqlScript = string.Empty;
                string methodName = System.Reflection.MethodBase.GetCurrentMethod().Name;
                List<SaveConMixerLocationInfo> retValue;

                try
                {
                    sqlScript = string.Format($@"
                        WITH CTE_FILTER_DATA
                        AS	(
	                        SELECT  [Id]
			                        , [LTime]
			                        , [PjtCode]
			                        , [SplrCode]
			                        , [VehicNo]
			                        , [VehicMgtNo]
			                        , [InvoNo]
			                        , [PourNo]
			                        , [VehicLat]
			                        , [VehicLng]
			                        , ROW_NUMBER() OVER (PARTITION BY [PjtCode], [SplrCode], [VehicMgtNo], [InvoNo], [PourNo] ORDER BY [Id] DESC) AS ROWNUM
	                        FROM    [DBO].[SaveConMixerLocationInfo]
	                        WHERE   ([Result] IS NULL) OR (UPPER([Result]) <> 'YES')
                            AND     VENDOR = '{sVendor}'
                        )

                        SELECT	A.*
                        FROM	CTE_FILTER_DATA A
                        WHERE	1 = 1
                        AND		A.ROWNUM = 1;
                        "
                    );

                    _ds = await Common.DbExecute(sqlScript, "select");

                    _tdsHDEC.SaveConMixerLocationInfo.Clear();
                    _tdsHDEC.SaveConMixerLocationInfo.Merge(_ds.Tables[0], false, MissingSchemaAction.Ignore);

                    retValue = _tdsHDEC.SaveConMixerLocationInfo.AsEnumerable().Select(x => new SaveConMixerLocationInfo()
                    {
                        Id = x.Field<int>("Id"),
                        PjtCode = x.Field<string>("PjtCode"),
                        SplrCode = x.Field<string>("SplrCode"),
                        VehicNo = x.Field<string>("VehicMgtNo"),
                        VehicMgtNo = x.Field<string>("VehicMgtNo"),
                        InvoNo = x.Field<string>("InvoNo"),
                        PourNo = x.Field<string>("PourNo"),
                        VehicLat = x.Field<string>("VehicLat"),
                        VehicLng = x.Field<string>("VehicLng"),
                    }).ToList();

                }
                catch (Exception ex)
                {
                    GlobalLog.LogEvent(EventLogEntryType.Error, $"{this.GetType().Name} {methodName} : {ex.Message}");
                    return retValue = null;

                }

                return retValue;
            }

            public async Task Execute(IJobExecutionContext context)
            {
                //                GlobalLog.LogEvent(EventLogEntryType.Information, $"{DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")}");
                try
                {
                    var dtResult = new List<SaveConMixerLocationInfo>();
                    dtResult = await this.GetRequestBody();

                    if (dtResult.Count > 0)
                    {
                        foreach (var rvResult in dtResult)
                        {
                            await ProcSet(rvResult);
                        }
                    }
                }
                catch (Exception ex)
                {
                    GlobalLog.LogEvent(EventLogEntryType.Error, $"{this.GetType().Name} : {ex.Message}");
                }

            }

            private async Task ProcSet(SaveConMixerLocationInfo saveConMixerLocationInfo)
            {
                string currentTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                string currentDate = DateTime.Now.ToString("yyyy-MM-dd");

                string destUrl = sUrl + "/SaveConMixerLocationInfo";

                string json = $@"{{
                    ""LTime"": ""{currentTime}"",
                    ""PjtCode"": ""{saveConMixerLocationInfo.PjtCode}"",
                    ""SplrCode"": ""{saveConMixerLocationInfo.SplrCode}"",
                    ""VehicNo"": ""{saveConMixerLocationInfo.VehicNo}"",
                    ""VehicMgtNo"": ""{saveConMixerLocationInfo.VehicMgtNo}"",
                    ""InvoNo"": ""{saveConMixerLocationInfo.InvoNo}"",
                    ""PourNo"": ""{saveConMixerLocationInfo.PourNo}"",
                    ""VehicLat"": {saveConMixerLocationInfo.VehicLat},
                    ""VehicLng"": {saveConMixerLocationInfo.VehicLng},
                }}";

                string methodName = System.Reflection.MethodBase.GetCurrentMethod().Name;

                try
                {
                    Dictionary<string, string> dict = await hPMS_OpenAPI.Post(json, destUrl, $"{this.GetType().Name} - {saveConMixerLocationInfo.Id.ToString()}");

                    if ("YES".Equals((string)dict["Result"].ToUpper()))          // 정상처리
                    {
                        await this.SetResult(currentTime, (string)dict["Result"], saveConMixerLocationInfo);
                    }
                    else                                                    // 오류 처리
                    {
                        string resultMsg = (string)dict["Result"];
                        throw new OpenApiException("Error", $"{currentTime} {this.GetType().Name} {resultMsg}");
                    }
                }
                catch (OpenApiException ex)
                {
                    GlobalLog.LogEvent(EventLogEntryType.Error, $"{this.GetType().Name} [{ex.ResultCode}] : {ex.ResultMessage}");
                }
                //                GlobalLog.LogEvent(EventLogEntryType.Information, $"{this.GetType().Name} {methodName}");

            }

            public async Task<bool> SetResult(string LTime, string Result, SaveConMixerLocationInfo saveConMixerLocationInfo)
            {
                string sqlScript = string.Empty;
                string methodName = System.Reflection.MethodBase.GetCurrentMethod().Name;

                try
                {
                    sqlScript += string.Format($@"
                        UPDATE  A
                        SET     A.[SendTime] = '{LTime}'
                                , A.[Result] = '{Result}'
                        FROM    [dbo].[SaveConMixerLocationInfo] A
                        WHERE   1 = 1
                        AND     A.[Id] = '{saveConMixerLocationInfo.Id}'
                        "
                    );

                    await Common.DbExecute(sqlScript);      // DB 실행

                }
                catch (Exception ex)
                {
                    GlobalLog.LogEvent(EventLogEntryType.Error, $"{this.GetType().Name} {methodName} : {ex.Message}");
                    return false;

                }

                return true;
            }

        }

        /// <summary>
        /// 차량별 출하정보
        /// </summary>
        public class SaveConMixerDetailInfo : HDEC, IJob
        {
            public int Id { get; set; }
            public string LTime { get; set; }
            public string PjtCode { get; set; }
            public string SplrCode { get; set; }
            public string VehicNo { get; set; }
            public string VehicMgtNo { get; set; }
            public string InvoNo { get; set; }
            public string PourNo { get; set; }
            public string DlvrQty { get; set; }
            public string StartDate { get; set; }
            public string ConcClass { get; set; }
            public string CoasAggrMaxSize { get; set; }
            public string NminalStrg { get; set; }
            public string Slump { get; set; }
            public string CemClassType { get; set; }
            public string AdmixtAddtClass { get; set; }
            public string AdmixtAgentClass { get; set; }
            public string SMCem1 { get; set; }
            public string SMCem2 { get; set; }
            public string SMCem3 { get; set; }
            public string SMCem4 { get; set; }
            public string SMCem5 { get; set; }
            public string SMCem6 { get; set; }
            public string SMWater { get; set; }
            public string SMWater2 { get; set; }
            public string SMWater3 { get; set; }
            public string SMRcycWashWater { get; set; }
            public string SMSand1 { get; set; }
            public string SMSand2 { get; set; }
            public string SMSand3 { get; set; }
            public string SMSand4 { get; set; }
            public string SMCoasAggr1 { get; set; }
            public string SMCoasAggr2 { get; set; }
            public string SMCoasAggr3 { get; set; }
            public string SMAdmixtAddt1 { get; set; }
            public string SMAdmixtAddt2 { get; set; }
            public string SMAdmixtAddt3 { get; set; }
            public string SMAdmixtAddt4 { get; set; }
            public string SMAdmixtAgent1 { get; set; }
            public string SMAdmixtAgent2 { get; set; }
            public string SMAdmixtAgent3 { get; set; }
            public string SMAdmixtAgent4 { get; set; }
            public string SMAdmixtAgent5 { get; set; }
            public string SMAdmixtAgent6 { get; set; }
            public string SMAdmixtAgent7 { get; set; }
            public string SMAdmixtAgent8 { get; set; }
            public string SMAdmixtAgent9 { get; set; }
            public string SMAdmixtAgent10 { get; set; }
            public string SMWaterBindRatio { get; set; }
            public string SMSandRate { get; set; }
            public string Result { get; set; }

            public async Task<List<SaveConMixerDetailInfo>> GetRequestBody()
            {
                //await Task.Delay(TimeSpan.FromSeconds(60));

                string sqlScript = string.Empty;
                string methodName = System.Reflection.MethodBase.GetCurrentMethod().Name;
                List<SaveConMixerDetailInfo> retValue;

                try
                {
                    sqlScript = string.Format($@"
                        SELECT  [Id]
                                , [PjtCode]
                                , [SplrCode]
                                , [VehicNo]
                                , [VehicMgtNo]
                                , [InvoNo]
                                , [PourNo]
                                , [DlvrQty]
                                , [StartDate]
                                , [ConcClass]
                                , [CoasAggrMaxSize]
                                , [NminalStrg]
                                , [Slump]
                                , [CemClassType]
                                , [AdmixtAddtClass]
                                , [AdmixtAgentClass]
                                , [SMCem1]
                                , [SMCem2]
                                , [SMCem3]
                                , [SMCem4]
                                , [SMCem5]
                                , [SMCem6]
                                , [SMWater]
                                , [SMWater2]
                                , [SMWater3]
                                , [SMRcycWashWater]
                                , [SMSand1]
                                , [SMSand2]
                                , [SMSand3]
                                , [SMSand4]
                                , [SMCoasAggr1]
                                , [SMCoasAggr2]
                                , [SMCoasAggr3]
                                , [SMAdmixtAddt1]
                                , [SMAdmixtAddt2]
                                , [SMAdmixtAddt3]
                                , [SMAdmixtAddt4]
                                , [SMAdmixtAgent1]
                                , [SMAdmixtAgent2]
                                , [SMAdmixtAgent3]
                                , [SMAdmixtAgent4]
                                , [SMAdmixtAgent5]
                                , [SMAdmixtAgent6]
                                , [SMAdmixtAgent7]
                                , [SMAdmixtAgent8]
                                , [SMAdmixtAgent9]
                                , [SMAdmixtAgent10]
                                , [SMWaterBindRatio]
                                , [SMSandRate]
                        FROM    [DBO].[SaveConMixerDetailInfo]
                        WHERE   ([Result] IS NULL) OR (UPPER([Result]) <> 'YES')
                        AND     VENDOR = '{sVendor}';
                        "
                    );

                    _ds = await Common.DbExecute(sqlScript, "select");

                    _tdsHDEC.SaveConMixerDetailInfo.Clear();
                    _tdsHDEC.SaveConMixerDetailInfo.Merge(_ds.Tables[0], false, MissingSchemaAction.Ignore);

                    retValue = _tdsHDEC.SaveConMixerDetailInfo.AsEnumerable().Select(x => new SaveConMixerDetailInfo()
                    {
                        Id = x.Field<int>("Id"),
                        PjtCode = x.Field<string>("PjtCode"),
                        SplrCode = x.Field<string>("SplrCode"),
                        VehicNo = x.Field<string>("VehicNo"),
                        VehicMgtNo = x.Field<string>("VehicMgtNo"),
                        InvoNo = x.Field<string>("InvoNo"),
                        PourNo = x.Field<string>("PourNo"),
                        DlvrQty = x.Field<string>("DlvrQty"),
                        StartDate = x.Field<string>("StartDate"),
                        ConcClass = x.Field<string>("ConcClass"),
                        CoasAggrMaxSize = x.Field<string>("CoasAggrMaxSize"),
                        NminalStrg = x.Field<string>("NminalStrg"),
                        Slump = x.Field<string>("Slump"),
                        CemClassType = x.Field<string>("CemClassType"),
                        AdmixtAddtClass = x.Field<string>("AdmixtAddtClass"),
                        AdmixtAgentClass = x.Field<string>("AdmixtAgentClass"),
                        SMCem1 = x.Field<string>("SMCem1"),
                        SMCem2 = x.Field<string>("SMCem2"),
                        SMCem3 = x.Field<string>("SMCem3"),
                        SMCem4 = x.Field<string>("SMCem4"),
                        SMCem5 = x.Field<string>("SMCem5"),
                        SMCem6 = x.Field<string>("SMCem6"),
                        SMWater = x.Field<string>("SMWater"),
                        SMWater2 = x.Field<string>("SMWater2"),
                        SMWater3 = x.Field<string>("SMWater3"),
                        SMRcycWashWater = x.Field<string>("SMRcycWashWater"),
                        SMSand1 = x.Field<string>("SMSand1"),
                        SMSand2 = x.Field<string>("SMSand2"),
                        SMSand3 = x.Field<string>("SMSand3"),
                        SMSand4 = x.Field<string>("SMSand4"),
                        SMCoasAggr1 = x.Field<string>("SMCoasAggr1"),
                        SMCoasAggr2 = x.Field<string>("SMCoasAggr2"),
                        SMCoasAggr3 = x.Field<string>("SMCoasAggr3"),
                        SMAdmixtAddt1 = x.Field<string>("SMAdmixtAddt1"),
                        SMAdmixtAddt2 = x.Field<string>("SMAdmixtAddt2"),
                        SMAdmixtAddt3 = x.Field<string>("SMAdmixtAddt3"),
                        SMAdmixtAddt4 = x.Field<string>("SMAdmixtAddt4"),
                        SMAdmixtAgent1 = x.Field<string>("SMAdmixtAgent1"),
                        SMAdmixtAgent2 = x.Field<string>("SMAdmixtAgent2"),
                        SMAdmixtAgent3 = x.Field<string>("SMAdmixtAgent3"),
                        SMAdmixtAgent4 = x.Field<string>("SMAdmixtAgent4"),
                        SMAdmixtAgent5 = x.Field<string>("SMAdmixtAgent5"),
                        SMAdmixtAgent6 = x.Field<string>("SMAdmixtAgent6"),
                        SMAdmixtAgent7 = x.Field<string>("SMAdmixtAgent7"),
                        SMAdmixtAgent8 = x.Field<string>("SMAdmixtAgent8"),
                        SMAdmixtAgent9 = x.Field<string>("SMAdmixtAgent9"),
                        SMAdmixtAgent10 = x.Field<string>("SMAdmixtAgent10"),
                        SMWaterBindRatio = x.Field<string>("SMWaterBindRatio"),
                        SMSandRate = x.Field<string>("SMSandRate"),
                    }).ToList();

                }
                catch (Exception ex)
                {
                    GlobalLog.LogEvent(EventLogEntryType.Error, $"{this.GetType().Name} {methodName} : {ex.Message}");
                    return retValue = null;

                }

                return retValue;
            }

            public async Task Execute(IJobExecutionContext context)
            {
                try
                {
                    var dtResult = new List<SaveConMixerDetailInfo>();
                    dtResult = await this.GetRequestBody();

                    if (dtResult.Count > 0)
                    {
                        foreach (var rvResult in dtResult)
                        {
                            await ProcSet(rvResult);
                        }
                    }
                }
                catch (Exception ex)
                {
                    GlobalLog.LogEvent(EventLogEntryType.Error, $"{this.GetType().Name} : {ex.Message}");
                }
            }

            private async Task ProcSet(SaveConMixerDetailInfo saveConMixerDetailInfo)
            {
                string currentTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                string currentDate = DateTime.Now.ToString("yyyy-MM-dd");

                string destUrl = sUrl + "/SaveConMixerDetailInfo";

                string json = $@"{{
                    ""LTime"": ""{currentTime}"",
                    ""PjtCode"": ""{saveConMixerDetailInfo.PjtCode}"",
                    ""SplrCode"": ""{saveConMixerDetailInfo.SplrCode}"",
                    ""VehicNo"": ""{saveConMixerDetailInfo.VehicNo}"",
                    ""VehicMgtNo"": ""{saveConMixerDetailInfo.VehicMgtNo}"",
                    ""InvoNo"": ""{saveConMixerDetailInfo.InvoNo}"",
                    ""PourNo"": ""{saveConMixerDetailInfo.PourNo}"",
                    ""DlvrQty"": {saveConMixerDetailInfo.DlvrQty},
                    ""StartDate"": ""{DateTime.Parse(saveConMixerDetailInfo.StartDate).ToString("yyyy-MM-dd HH:mm:ss")}"",
                    ""ConcClass"": ""{saveConMixerDetailInfo.ConcClass}"",
                    ""CoasAggrMaxSize"": ""{saveConMixerDetailInfo.CoasAggrMaxSize}"",
                    ""NminalStrg"": ""{saveConMixerDetailInfo.NminalStrg}"",
                    ""Slump"": ""{saveConMixerDetailInfo.Slump}"",
                    ""CemClassType"": ""{saveConMixerDetailInfo.CemClassType}"",
                    ""AdmixtAddtClass"": ""{saveConMixerDetailInfo.AdmixtAddtClass}"",
                    ""AdmixtAgentClass"": ""{saveConMixerDetailInfo.AdmixtAgentClass}"",
                    ""SMCem1"": ""{saveConMixerDetailInfo.SMCem1}"",
                    ""SMCem2"": ""{saveConMixerDetailInfo.SMCem2}"",
                    ""SMCem3"": ""{saveConMixerDetailInfo.SMCem3}"",
                    ""SMCem4"": ""{saveConMixerDetailInfo.SMCem4}"",
                    ""SMCem5"": ""{saveConMixerDetailInfo.SMCem5}"",
                    ""SMCem6"": ""{saveConMixerDetailInfo.SMCem6}"",
                    ""SMWater"": ""{saveConMixerDetailInfo.SMWater}"",
                    ""SMWater2"": ""{saveConMixerDetailInfo.SMWater2}"",
                    ""SMWater3"": ""{saveConMixerDetailInfo.SMWater3}"",
                    ""SMRcycWashWater"": ""{saveConMixerDetailInfo.SMRcycWashWater}"",
                    ""SMSand1"": ""{saveConMixerDetailInfo.SMSand1}"",
                    ""SMSand2"": ""{saveConMixerDetailInfo.SMSand2}"",
                    ""SMSand3"": ""{saveConMixerDetailInfo.SMSand3}"",
                    ""SMSand4"": ""{saveConMixerDetailInfo.SMSand4}"",
                    ""SMCoasAggr1"": ""{saveConMixerDetailInfo.SMCoasAggr1}"",
                    ""SMCoasAggr2"": ""{saveConMixerDetailInfo.SMCoasAggr2}"",
                    ""SMCoasAggr3"": ""{saveConMixerDetailInfo.SMCoasAggr3}"",
                    ""SMAdmixtAddt1"": ""{saveConMixerDetailInfo.SMAdmixtAddt1}"",
                    ""SMAdmixtAddt2"": ""{saveConMixerDetailInfo.SMAdmixtAddt2}"",
                    ""SMAdmixtAddt3"": ""{saveConMixerDetailInfo.SMAdmixtAddt3}"",
                    ""SMAdmixtAddt4"": ""{saveConMixerDetailInfo.SMAdmixtAddt4}"",
                    ""SMAdmixtAgent1"": ""{saveConMixerDetailInfo.SMAdmixtAgent1}"",
                    ""SMAdmixtAgent2"": ""{saveConMixerDetailInfo.SMAdmixtAgent2}"",
                    ""SMAdmixtAgent3"": ""{saveConMixerDetailInfo.SMAdmixtAgent3}"",
                    ""SMAdmixtAgent4"": ""{saveConMixerDetailInfo.SMAdmixtAgent4}"",
                    ""SMAdmixtAgent5"": ""{saveConMixerDetailInfo.SMAdmixtAgent5}"",
                    ""SMAdmixtAgent6"": ""{saveConMixerDetailInfo.SMAdmixtAgent6}"",
                    ""SMAdmixtAgent7"": ""{saveConMixerDetailInfo.SMAdmixtAgent7}"",
                    ""SMAdmixtAgent8"": ""{saveConMixerDetailInfo.SMAdmixtAgent8}"",
                    ""SMAdmixtAgent9"": ""{saveConMixerDetailInfo.SMAdmixtAgent9}"",
                    ""SMAdmixtAgent10"": ""{saveConMixerDetailInfo.SMAdmixtAgent10}"",
                    ""SMWaterBindRatio"": ""{saveConMixerDetailInfo.SMWaterBindRatio}"",
                    ""SMSandRate"": ""{saveConMixerDetailInfo.SMSandRate}"",
                }}";

                string methodName = System.Reflection.MethodBase.GetCurrentMethod().Name;

                try
                {
                    Dictionary<string, string> dict = await hPMS_OpenAPI.Post(json, destUrl, $"{this.GetType().Name} - {saveConMixerDetailInfo.Id.ToString()}");

                    if ("YES".Equals((string)dict["Result"].ToUpper()))          // 정상처리
                    {
                        await this.SetResult(currentTime, (string)dict["Result"], saveConMixerDetailInfo);
                    }
                    else                                                    // 오류 처리
                    {
                        string resultMsg = (string)dict["Result"];
                        throw new OpenApiException("Error", $"{currentTime} {this.GetType().Name} {resultMsg}");
                    }
                }
                catch (OpenApiException ex)
                {
                    GlobalLog.LogEvent(EventLogEntryType.Error, $"{this.GetType().Name} [{ex.ResultCode}] : {ex.ResultMessage}");
                }
                //                GlobalLog.LogEvent(EventLogEntryType.Information, $"{this.GetType().Name} {methodName}");

            }

            public async Task<bool> SetResult(string LTime, string Result, SaveConMixerDetailInfo saveConMixerLocationInfo)
            {
                string sqlScript = string.Empty;
                string methodName = System.Reflection.MethodBase.GetCurrentMethod().Name;

                try
                {
                    sqlScript += string.Format($@"
                        UPDATE  A
                        SET     A.[LTime] = '{LTime}'
                                , A.[Result] = '{Result}'
                        FROM    [dbo].[SaveConMixerDetailInfo] A
                        WHERE   1 = 1
                        AND     A.[Id] = '{saveConMixerLocationInfo.Id}'
                        "
                    );

                    await Common.DbExecute(sqlScript);      // DB 실행

                }
                catch (Exception ex)
                {
                    GlobalLog.LogEvent(EventLogEntryType.Error, $"{this.GetType().Name} {methodName} : {ex.Message}");
                    return false;

                }

                return true;
            }

            public async Task SqlDependencyStart()
            {
                SqlDependency.Start(Common.connectionString);

                try
                {

                    using (var connection = new SqlConnection(Common.connectionString))
                    {
                        await connection.OpenAsync();

                        using (var command = new SqlCommand($"SELECT [Id], [PjtCode], [SplrCode], [VehicMgtNo], [InvoNo], [PourNo] FROM [dbo].[SaveConMixerDetailInfo]", connection))
                        {
                            //command.CommandTimeout = 30;
                            command.Notification = null;

                            _dependency = new SqlDependency(command);
                            _dependency.OnChange += OnDependencyChange;

                            using (var reader = await command.ExecuteReaderAsync())
                            {
                                GlobalLog.LogEvent(EventLogEntryType.Information, $"{this.GetType().Name} SQL Dependency Ready");

                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    // 예외를 로깅합니다.
                    GlobalLog.LogEvent(EventLogEntryType.Error, $"SqlDependencyStart() 호출 중 오류 발생: {ex.Message}");
                }
            }

            private async void OnDependencyChange(object sender, SqlNotificationEventArgs e)
            {
                // 예외 처리를 위해 별도의 비동기 메서드를 호출
                await HandleDependencyChangeAsync(e).ConfigureAwait(false);
            }

            private async Task HandleDependencyChangeAsync(SqlNotificationEventArgs e)
            {
                try
                {
                    if (e.Info == SqlNotificationInfo.Insert || e.Info == SqlNotificationInfo.Update)
                    {
                        GlobalLog.LogEvent(EventLogEntryType.Information, $"{this.GetType().Name} SQL Notification received: {e.Info}");
                        await Execute(null);
                    }

                    await CleanUpDependency();
                }
                catch (Exception ex)
                {
                    GlobalLog.LogEvent(EventLogEntryType.Error, $"HandleDependencyChangeAsync() 호출 중 오류 발생: {ex.Message}");
                }
            }

            private async Task CleanUpDependency()
            {
                try
                {
                    if (_dependency != null)
                    {
                        _dependency.OnChange -= OnDependencyChange;
                        _dependency = null;
                        SqlDependency.Stop(Common.connectionString);
                        await SqlDependencyStart();
                    }
                }
                catch (Exception ex)
                {
                    GlobalLog.LogEvent(EventLogEntryType.Error, $"CleanUpDependency() 호출 중 오류 발생: {ex.Message}");
                }

            }

            public void SqlDependencyStop()
            {
                // Stop 호출 전에 _dependency의 상태 확인
                if (_dependency != null)
                {
                    SqlDependency.Stop(Common.connectionString);
                    _dependency = null;

                }
            }

        }

        /// <summary>
        /// 차량별 SuperPrint 출하정보
        /// </summary>
        public class SaveConMixerDetailInfoSuperPrint : HDEC, IJob
        {
            public int Id { get; set; }
            public string LTime { get; set; }
            public string PjtCode { get; set; }
            public string SplrCode { get; set; }
            public string VehicNo { get; set; }
            public string VehicMgtNo { get; set; }
            public string InvoNo { get; set; }
            public string PourNo { get; set; }
            public string DlvrQty { get; set; }
            public string StartDate { get; set; }
            public string BatchPalntNo { get; set; }
            public string BatchPalntTotal { get; set; }
            public string BatchDate { get; set; }
            public string ConcClass { get; set; }
            public string CoasAggrMaxSize { get; set; }
            public string NminalStrg { get; set; }
            public string Slump { get; set; }
            public string CemClassType { get; set; }
            // Add
            public string AdmixtAddtClass { get; set; }
            // Add
            public string AdmixtAgentClass { get; set; }

            public string SMCem1 { get; set; }
            public string SMCem2 { get; set; }
            public string SMCem3 { get; set; }
            public string SMCem4 { get; set; }
            public string SMCem5 { get; set; }
            // Add
            public string SMCem6 { get; set; }
            public string SMWater1 { get; set; }
            public string SMWater2 { get; set; }
            public string SMWater3 { get; set; }
            public string SMRcycWashWater { get; set; }
            public string SMSand1 { get; set; }
            public string SMSand2 { get; set; }
            public string SMSand3 { get; set; }
            public string SMSand4 { get; set; }
            public string SMCoasAggr1 { get; set; }
            public string SMCoasAggr2 { get; set; }
            public string SMCoasAggr3 { get; set; }
            public string SMAdmixtAddt1 { get; set; }
            public string SMAdmixtAddt2 { get; set; }
            public string SMAdmixtAddt3 { get; set; }
            public string SMAdmixtAddt4 { get; set; }
            public string SMAdmixtAgent1 { get; set; }
            public string SMAdmixtAgent2 { get; set; }
            public string SMAdmixtAgent3 { get; set; }
            public string SMAdmixtAgent4 { get; set; }
            public string SMAdmixtAgent5 { get; set; }
            public string SMAdmixtAgent6 { get; set; }
            public string SMAdmixtAgent7 { get; set; }
            public string SMAdmixtAgent8 { get; set; }
            public string SMAdmixtAgent9 { get; set; }
            public string SMAdmixtAgent10 { get; set; }
            public string SMWaterBindRatio { get; set; }
            public string SMSandRate { get; set; }
            public string FldSMCem1 { get; set; }
            public string FldSMCem2 { get; set; }
            public string FldSMCem3 { get; set; }
            public string FldSMCem4 { get; set; }
            public string FldSMCem5 { get; set; }
            // Add
            public string FldSMCem6 { get; set; }
            public string FldSMWater1 { get; set; }
            public string FldSMWater2 { get; set; }
            public string FldSMWater3 { get; set; }
            public string FldSMRcycWashWater { get; set; }
            public string FldSMSand1 { get; set; }
            public string FldSMSand2 { get; set; }
            public string FldSMSand3 { get; set; }
            public string FldSMSand4 { get; set; }
            public string FldSMCoasAggr1 { get; set; }
            public string FldSMCoasAggr2 { get; set; }
            public string FldSMCoasAggr3 { get; set; }
            public string FldSMAdmixtAddt1 { get; set; }
            public string FldSMAdmixtAddt2 { get; set; }
            public string FldSMAdmixtAddt3 { get; set; }
            public string FldSMAdmixtAddt4 { get; set; }
            public string FldSMAdmixtAgent1 { get; set; }
            public string FldSMAdmixtAgent2 { get; set; }
            public string FldSMAdmixtAgent3 { get; set; }
            public string FldSMAdmixtAgent4 { get; set; }
            public string FldSMAdmixtAgent5 { get; set; }
            public string FldSMAdmixtAgent6 { get; set; }
            public string FldSMAdmixtAgent7 { get; set; }
            public string FldSMAdmixtAgent8 { get; set; }
            public string FldSMAdmixtAgent9 { get; set; }
            public string FldSMAdmixtAgent10 { get; set; }
            public string FldSMWaterBindRatio { get; set; }
            public string FldSMSandRate { get; set; }

            public string FldSMSandResidual1_1 { get; set; }
            public string FldSMSandResidual1_2 { get; set; }
            public string FldSMSandResidual1_3 { get; set; }
            public string FldSMSandResidual2_1 { get; set; }
            public string FldSMSandResidual2_2 { get; set; }
            public string FldSMSandResidual2_3 { get; set; }
            public string FldSMSandResidual3_1 { get; set; }
            public string FldSMSandResidual3_2 { get; set; }
            public string FldSMSandResidual3_3 { get; set; }
            public string FldSMSandResidual4_1 { get; set; }
            public string FldSMSandResidual4_2 { get; set; }
            public string FldSMSandResidual4_3 { get; set; }
            public string FldSMSurfaceW1 { get; set; }
            public string FldSMSurfaceW2 { get; set; }
            public string FldSMSurfaceW3 { get; set; }
            public string FldSMSurfaceW4 { get; set; }
            public string FldSMCoasAggrPass1_1 { get; set; }
            public string FldSMCoasAggrPass1_2 { get; set; }
            public string FldSMCoasAggrPass1_3 { get; set; }
            public string FldSMCoasAggrPass1_4 { get; set; }
            public string FldSMCoasAggrPass2_1 { get; set; }
            public string FldSMCoasAggrPass2_2 { get; set; }
            public string FldSMCoasAggrPass2_3 { get; set; }
            public string FldSMCoasAggrPass2_4 { get; set; }
            public string FldSMCoasAggrPass3_1 { get; set; }
            public string FldSMCoasAggrPass3_2 { get; set; }
            public string FldSMCoasAggrPass3_3 { get; set; }
            public string FldSMCoasAggrPass3_4 { get; set; }
            public string FldSMCoasAggrSurfaceW1 { get; set; }
            public string FldSMCoasAggrSurfaceW2 { get; set; }
            public string FldSMCoasAggrSurfaceW3 { get; set; }
            public string FldSMRcycWContent { get; set; }
            public string Result { get; set; }

            public async Task<List<SaveConMixerDetailInfoSuperPrint>> GetRequestBody()
            {
                //await Task.Delay(TimeSpan.FromSeconds(60));

                string sqlScript = string.Empty;
                string methodName = System.Reflection.MethodBase.GetCurrentMethod().Name;
                List<SaveConMixerDetailInfoSuperPrint> retValue;

                try
                {
                    sqlScript = string.Format($@"
                        SELECT  [Id]
                                , [PjtCode]
                                , [SplrCode]
                                , [VehicNo]
                                , [VehicMgtNo]
                                , [InvoNo]
                                , [PourNo]
                                , [DlvrQty]
                                , [StartDate]
                                , [BatchPalntNo]
                                , [BatchPalntTotal]
                                , [BatchDate]
                                , [ConcClass]
                                , [CoasAggrMaxSize]
                                , [NminalStrg]
                                , [Slump]
                                , [CemClassType]
                                , [AdmixtAddtClass]
                                , [AdmixtAgentClass]

                                , [SMCem1]
                                , [SMCem2]
                                , [SMCem3]
                                , [SMCem4]
                                , [SMCem5]
                                , [SMCem6]
                                , [SMWater1]
                                , [SMWater2]
                                , [SMWater3]
                                , [SMRcycWashWater]
                                , [SMSand1]
                                , [SMSand2]
                                , [SMSand3]
                                , [SMSand4]
                                , [SMCoasAggr1]
                                , [SMCoasAggr2]
                                , [SMCoasAggr3]
                                , [SMAdmixtAddt1]
                                , [SMAdmixtAddt2]
                                , [SMAdmixtAddt3]
                                , [SMAdmixtAddt4]
                                , [SMAdmixtAgent1]
                                , [SMAdmixtAgent2]
                                , [SMAdmixtAgent3]
                                , [SMAdmixtAgent4]
                                , [SMAdmixtAgent5]
                                , [SMAdmixtAgent6]
                                , [SMAdmixtAgent7]
                                , [SMAdmixtAgent8]
                                , [SMAdmixtAgent9]
                                , [SMAdmixtAgent10]
                                , [SMWaterBindRatio]
                                , [SMSandRate]

                                , [FldSMCem1]
                                , [FldSMCem2]
                                , [FldSMCem3]
                                , [FldSMCem4]
                                , [FldSMCem5]
                                , [FldSMCem6]
                                , [FldSMWater1]
                                , [FldSMWater2]
                                , [FldSMWater3]
                                , [FldSMRcycWashWater]
                                , [FldSMSand1]
                                , [FldSMSand2]
                                , [FldSMSand3]
                                , [FldSMSand4]
                                , [FldSMCoasAggr1]
                                , [FldSMCoasAggr2]
                                , [FldSMCoasAggr3]
                                , [FldSMAdmixtAddt1]
                                , [FldSMAdmixtAddt2]
                                , [FldSMAdmixtAddt3]
                                , [FldSMAdmixtAddt4]
                                , [FldSMAdmixtAgent1]
                                , [FldSMAdmixtAgent2]
                                , [FldSMAdmixtAgent3]
                                , [FldSMAdmixtAgent4]
                                , [FldSMAdmixtAgent5]
                                , [FldSMAdmixtAgent6]
                                , [FldSMAdmixtAgent7]
                                , [FldSMAdmixtAgent8]
                                , [FldSMAdmixtAgent9]
                                , [FldSMAdmixtAgent10]
                                , [FldSMWaterBindRatio]
                                , [FldSMSandRate]

                                , [FldSMSandResidual1_1]
                                , [FldSMSandResidual1_2]
                                , [FldSMSandResidual1_3]
                                , [FldSMSandResidual2_1]
                                , [FldSMSandResidual2_2]
                                , [FldSMSandResidual2_3]
                                , [FldSMSandResidual3_1]
                                , [FldSMSandResidual3_2]
                                , [FldSMSandResidual3_3]
                                , [FldSMSandResidual4_1]
                                , [FldSMSandResidual4_2]
                                , [FldSMSandResidual4_3]
                                , [FldSMSurfaceW1]
                                , [FldSMSurfaceW2]
                                , [FldSMSurfaceW3]
                                , [FldSMSurfaceW4]
                                , [FldSMCoasAggrPass1_1]
                                , [FldSMCoasAggrPass1_2]
                                , [FldSMCoasAggrPass1_3]
                                , [FldSMCoasAggrPass1_4]
                                , [FldSMCoasAggrPass2_1]
                                , [FldSMCoasAggrPass2_2]
                                , [FldSMCoasAggrPass2_3]
                                , [FldSMCoasAggrPass2_4]
                                , [FldSMCoasAggrPass3_1]
                                , [FldSMCoasAggrPass3_2]
                                , [FldSMCoasAggrPass3_3]
                                , [FldSMCoasAggrPass3_4]
                                , [FldSMCoasAggrSurfaceW1]
                                , [FldSMCoasAggrSurfaceW2]
                                , [FldSMCoasAggrSurfaceW3]
                                , [FldSMRcycWContent]
                        FROM    [DBO].[SaveConMixerDetailInfoSuperPrint]
                        WHERE   ([Result] IS NULL) OR (UPPER([Result]) <> 'YES')
                        AND     VENDOR = '{sVendor}';
                        "
                    );

                    _ds = await Common.DbExecute(sqlScript, "select");

                    _tdsHDEC.SaveConMixerDetailInfoSuperPrint.Clear();
                    _tdsHDEC.SaveConMixerDetailInfoSuperPrint.Merge(_ds.Tables[0], false, MissingSchemaAction.Ignore);

                    retValue = _tdsHDEC.SaveConMixerDetailInfoSuperPrint.AsEnumerable().Select(x => new SaveConMixerDetailInfoSuperPrint()
                    {
                        Id = x.Field<int>("Id"),
                        PjtCode = x.Field<string>("PjtCode"),
                        SplrCode = x.Field<string>("SplrCode"),
                        VehicNo = x.Field<string>("VehicNo"),
                        VehicMgtNo = x.Field<string>("VehicMgtNo"),
                        InvoNo = x.Field<string>("InvoNo"),
                        PourNo = x.Field<string>("PourNo"),
                        DlvrQty = x.Field<string>("DlvrQty"),
                        StartDate = x.Field<string>("StartDate"),
                        BatchPalntNo = x.Field<string>("BatchPalntNo"),
                        BatchPalntTotal = x.Field<string>("BatchPalntTotal"),
                        BatchDate = x.Field<string>("BatchDate"),
                        ConcClass = x.Field<string>("ConcClass"),
                        CoasAggrMaxSize = x.Field<string>("CoasAggrMaxSize"),
                        NminalStrg = x.Field<string>("NminalStrg"),
                        Slump = x.Field<string>("Slump"),
                        CemClassType = x.Field<string>("CemClassType"),
                        AdmixtAddtClass = x.Field<string>("AdmixtAddtClass"),
                        AdmixtAgentClass = x.Field<string>("AdmixtAgentClass"),

                        SMCem1 = x.Field<string>("SMCem1"),
                        SMCem2 = x.Field<string>("SMCem2"),
                        SMCem3 = x.Field<string>("SMCem3"),
                        SMCem4 = x.Field<string>("SMCem4"),
                        SMCem5 = x.Field<string>("SMCem5"),
                        SMCem6 = x.Field<string>("SMCem6"),
                        SMWater1 = x.Field<string>("SMWater1"),
                        SMWater2 = x.Field<string>("SMWater2"),
                        SMWater3 = x.Field<string>("SMWater3"),
                        SMRcycWashWater = x.Field<string>("SMRcycWashWater"),
                        SMSand1 = x.Field<string>("SMSand1"),
                        SMSand2 = x.Field<string>("SMSand2"),
                        SMSand3 = x.Field<string>("SMSand3"),
                        SMSand4 = x.Field<string>("SMSand4"),
                        SMCoasAggr1 = x.Field<string>("SMCoasAggr1"),
                        SMCoasAggr2 = x.Field<string>("SMCoasAggr2"),
                        SMCoasAggr3 = x.Field<string>("SMCoasAggr3"),
                        SMAdmixtAddt1 = x.Field<string>("SMAdmixtAddt1"),
                        SMAdmixtAddt2 = x.Field<string>("SMAdmixtAddt2"),
                        SMAdmixtAddt3 = x.Field<string>("SMAdmixtAddt3"),
                        SMAdmixtAddt4 = x.Field<string>("SMAdmixtAddt4"),
                        SMAdmixtAgent1 = x.Field<string>("SMAdmixtAgent1"),
                        SMAdmixtAgent2 = x.Field<string>("SMAdmixtAgent2"),
                        SMAdmixtAgent3 = x.Field<string>("SMAdmixtAgent3"),
                        SMAdmixtAgent4 = x.Field<string>("SMAdmixtAgent4"),
                        SMAdmixtAgent5 = x.Field<string>("SMAdmixtAgent5"),
                        SMAdmixtAgent6 = x.Field<string>("SMAdmixtAgent6"),
                        SMAdmixtAgent7 = x.Field<string>("SMAdmixtAgent7"),
                        SMAdmixtAgent8 = x.Field<string>("SMAdmixtAgent8"),
                        SMAdmixtAgent9 = x.Field<string>("SMAdmixtAgent9"),
                        SMAdmixtAgent10 = x.Field<string>("SMAdmixtAgent10"),
                        SMWaterBindRatio = x.Field<string>("SMWaterBindRatio"),
                        SMSandRate = x.Field<string>("SMSandRate"),

                        FldSMCem1 = x.Field<string>("FldSMCem1"),
                        FldSMCem2 = x.Field<string>("FldSMCem2"),
                        FldSMCem3 = x.Field<string>("FldSMCem3"),
                        FldSMCem4 = x.Field<string>("FldSMCem4"),
                        FldSMCem5 = x.Field<string>("FldSMCem5"),
                        FldSMCem6 = x.Field<string>("FldSMCem6"),
                        FldSMWater1 = x.Field<string>("FldSMWater1"),
                        FldSMWater2 = x.Field<string>("FldSMWater2"),
                        FldSMWater3 = x.Field<string>("FldSMWater3"),
                        FldSMRcycWashWater = x.Field<string>("FldSMRcycWashWater"),
                        FldSMSand1 = x.Field<string>("FldSMSand1"),
                        FldSMSand2 = x.Field<string>("FldSMSand2"),
                        FldSMSand3 = x.Field<string>("FldSMSand3"),
                        FldSMSand4 = x.Field<string>("FldSMSand4"),
                        FldSMCoasAggr1 = x.Field<string>("FldSMCoasAggr1"),
                        FldSMCoasAggr2 = x.Field<string>("FldSMCoasAggr2"),
                        FldSMCoasAggr3 = x.Field<string>("FldSMCoasAggr3"),
                        FldSMAdmixtAddt1 = x.Field<string>("FldSMAdmixtAddt1"),
                        FldSMAdmixtAddt2 = x.Field<string>("FldSMAdmixtAddt2"),
                        FldSMAdmixtAddt3 = x.Field<string>("FldSMAdmixtAddt3"),
                        FldSMAdmixtAddt4 = x.Field<string>("FldSMAdmixtAddt4"),
                        FldSMAdmixtAgent1 = x.Field<string>("FldSMAdmixtAgent1"),
                        FldSMAdmixtAgent2 = x.Field<string>("FldSMAdmixtAgent2"),
                        FldSMAdmixtAgent3 = x.Field<string>("FldSMAdmixtAgent3"),
                        FldSMAdmixtAgent4 = x.Field<string>("FldSMAdmixtAgent4"),
                        FldSMAdmixtAgent5 = x.Field<string>("FldSMAdmixtAgent5"),
                        FldSMAdmixtAgent6 = x.Field<string>("FldSMAdmixtAgent6"),
                        FldSMAdmixtAgent7 = x.Field<string>("FldSMAdmixtAgent7"),
                        FldSMAdmixtAgent8 = x.Field<string>("FldSMAdmixtAgent8"),
                        FldSMAdmixtAgent9 = x.Field<string>("FldSMAdmixtAgent9"),
                        FldSMAdmixtAgent10 = x.Field<string>("FldSMAdmixtAgent10"),
                        FldSMWaterBindRatio = x.Field<string>("FldSMWaterBindRatio"),
                        FldSMSandRate = x.Field<string>("FldSMSandRate"),

                        FldSMSandResidual1_1 = x.Field<string>("FldSMSandResidual1_1"),
                        FldSMSandResidual1_2 = x.Field<string>("FldSMSandResidual1_2"),
                        FldSMSandResidual1_3 = x.Field<string>("FldSMSandResidual1_3"),
                        FldSMSandResidual2_1 = x.Field<string>("FldSMSandResidual2_1"),
                        FldSMSandResidual2_2 = x.Field<string>("FldSMSandResidual2_2"),
                        FldSMSandResidual2_3 = x.Field<string>("FldSMSandResidual2_3"),
                        FldSMSandResidual3_1 = x.Field<string>("FldSMSandResidual3_1"),
                        FldSMSandResidual3_2 = x.Field<string>("FldSMSandResidual3_2"),
                        FldSMSandResidual3_3 = x.Field<string>("FldSMSandResidual3_3"),
                        FldSMSandResidual4_1 = x.Field<string>("FldSMSandResidual4_1"),
                        FldSMSandResidual4_2 = x.Field<string>("FldSMSandResidual4_2"),
                        FldSMSandResidual4_3 = x.Field<string>("FldSMSandResidual4_3"),
                        FldSMSurfaceW1 = x.Field<string>("FldSMSurfaceW1"),
                        FldSMSurfaceW2 = x.Field<string>("FldSMSurfaceW2"),
                        FldSMSurfaceW3 = x.Field<string>("FldSMSurfaceW3"),
                        FldSMSurfaceW4 = x.Field<string>("FldSMSurfaceW4"),
                        FldSMCoasAggrPass1_1 = x.Field<string>("FldSMCoasAggrPass1_1"),
                        FldSMCoasAggrPass1_2 = x.Field<string>("FldSMCoasAggrPass1_2"),
                        FldSMCoasAggrPass1_3 = x.Field<string>("FldSMCoasAggrPass1_3"),
                        FldSMCoasAggrPass1_4 = x.Field<string>("FldSMCoasAggrPass1_4"),
                        FldSMCoasAggrPass2_1 = x.Field<string>("FldSMCoasAggrPass2_1"),
                        FldSMCoasAggrPass2_2 = x.Field<string>("FldSMCoasAggrPass2_2"),
                        FldSMCoasAggrPass2_3 = x.Field<string>("FldSMCoasAggrPass2_3"),
                        FldSMCoasAggrPass2_4 = x.Field<string>("FldSMCoasAggrPass2_4"),
                        FldSMCoasAggrPass3_1 = x.Field<string>("FldSMCoasAggrPass3_1"),
                        FldSMCoasAggrPass3_2 = x.Field<string>("FldSMCoasAggrPass3_2"),
                        FldSMCoasAggrPass3_3 = x.Field<string>("FldSMCoasAggrPass3_3"),
                        FldSMCoasAggrPass3_4 = x.Field<string>("FldSMCoasAggrPass3_4"),
                        FldSMCoasAggrSurfaceW1 = x.Field<string>("FldSMCoasAggrSurfaceW1"),
                        FldSMCoasAggrSurfaceW2 = x.Field<string>("FldSMCoasAggrSurfaceW2"),
                        FldSMCoasAggrSurfaceW3 = x.Field<string>("FldSMCoasAggrSurfaceW3"),
                        FldSMRcycWContent = x.Field<string>("FldSMRcycWContent"),
                    }).ToList();

                }
                catch (Exception ex)
                {
                    GlobalLog.LogEvent(EventLogEntryType.Error, $"{this.GetType().Name} {methodName} : {ex.Message}");
                    return retValue = null;

                }

                return retValue;
            }

            public async Task Execute(IJobExecutionContext context)
            {
                try
                {
                    var dtResult = new List<SaveConMixerDetailInfoSuperPrint>();
                    dtResult = await this.GetRequestBody();

                    if (dtResult.Count > 0)
                    {
                        foreach (var rvResult in dtResult)
                        {
                            await ProcSet(rvResult);
                        }
                    }
                }
                catch (Exception ex)
                {
                    GlobalLog.LogEvent(EventLogEntryType.Error, $"{this.GetType().Name} : {ex.Message}");
                }

            }

            private async Task ProcSet(SaveConMixerDetailInfoSuperPrint saveConMixerDetailInfoSuperPrint)
            {
                string currentTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                string currentDate = DateTime.Now.ToString("yyyy-MM-dd");

                string destUrl = sUrl + "/SaveConMixerDetailInfoSuperPrint";

                string json = $@"{{
                    ""LTime"": ""{currentTime}"",
                    ""PjtCode"": ""{saveConMixerDetailInfoSuperPrint.PjtCode}"",
                    ""SplrCode"": ""{saveConMixerDetailInfoSuperPrint.SplrCode}"",
                    ""VehicNo"": ""{saveConMixerDetailInfoSuperPrint.VehicNo}"",
                    ""VehicMgtNo"": ""{saveConMixerDetailInfoSuperPrint.VehicMgtNo}"",
                    ""InvoNo"": ""{saveConMixerDetailInfoSuperPrint.InvoNo}"",
                    ""PourNo"": ""{saveConMixerDetailInfoSuperPrint.PourNo}"",
                    ""DlvrQty"": {saveConMixerDetailInfoSuperPrint.DlvrQty},
                    ""StartDate"": ""{DateTime.Parse(saveConMixerDetailInfoSuperPrint.StartDate).ToString("yyyy-MM-dd HH:mm:ss")}"",
                    ""BatchPalntNo"": ""{saveConMixerDetailInfoSuperPrint.BatchPalntNo}"",
                    ""BatchPalntTotal"": ""{saveConMixerDetailInfoSuperPrint.BatchPalntTotal}"",
                    ""BatchDate"": ""{DateTime.Parse(saveConMixerDetailInfoSuperPrint.BatchDate).ToString("yyyy-MM-dd HH:mm:ss")}"",
                    ""ConcClass"": ""{saveConMixerDetailInfoSuperPrint.ConcClass}"",
                    ""CoasAggrMaxSize"": ""{saveConMixerDetailInfoSuperPrint.CoasAggrMaxSize}"",
                    ""NminalStrg"": ""{saveConMixerDetailInfoSuperPrint.NminalStrg}"",
                    ""Slump"": ""{saveConMixerDetailInfoSuperPrint.Slump}"",
                    ""CemClassType"": ""{saveConMixerDetailInfoSuperPrint.CemClassType}"",
                    ""AdmixtAddtClass"": ""{saveConMixerDetailInfoSuperPrint.AdmixtAddtClass}"",
                    ""AdmixtAgentClass"": ""{saveConMixerDetailInfoSuperPrint.AdmixtAgentClass}"",

                    ""SMCem1"": ""{saveConMixerDetailInfoSuperPrint.SMCem1}"",
                    ""SMCem2"": ""{saveConMixerDetailInfoSuperPrint.SMCem2}"",
                    ""SMCem3"": ""{saveConMixerDetailInfoSuperPrint.SMCem3}"",
                    ""SMCem4"": ""{saveConMixerDetailInfoSuperPrint.SMCem4}"",
                    ""SMCem5"": ""{saveConMixerDetailInfoSuperPrint.SMCem5}"",
                    ""SMCem6"": ""{saveConMixerDetailInfoSuperPrint.SMCem6}"",
                    ""SMWater1"": ""{saveConMixerDetailInfoSuperPrint.SMWater1}"",
                    ""SMWater2"": ""{saveConMixerDetailInfoSuperPrint.SMWater2}"",
                    ""SMWater3"": ""{saveConMixerDetailInfoSuperPrint.SMWater3}"",
                    ""SMRcycWashWater"": ""{saveConMixerDetailInfoSuperPrint.SMRcycWashWater}"",
                    ""SMSand1"": ""{saveConMixerDetailInfoSuperPrint.SMSand1}"",
                    ""SMSand2"": ""{saveConMixerDetailInfoSuperPrint.SMSand2}"",
                    ""SMSand3"": ""{saveConMixerDetailInfoSuperPrint.SMSand3}"",
                    ""SMSand4"": ""{saveConMixerDetailInfoSuperPrint.SMSand4}"",
                    ""SMCoasAggr1"": ""{saveConMixerDetailInfoSuperPrint.SMCoasAggr1}"",
                    ""SMCoasAggr2"": ""{saveConMixerDetailInfoSuperPrint.SMCoasAggr2}"",
                    ""SMCoasAggr3"": ""{saveConMixerDetailInfoSuperPrint.SMCoasAggr3}"",
                    ""SMAdmixtAddt1"": ""{saveConMixerDetailInfoSuperPrint.SMAdmixtAddt1}"",
                    ""SMAdmixtAddt2"": ""{saveConMixerDetailInfoSuperPrint.SMAdmixtAddt2}"",
                    ""SMAdmixtAddt3"": ""{saveConMixerDetailInfoSuperPrint.SMAdmixtAddt3}"",
                    ""SMAdmixtAddt4"": ""{saveConMixerDetailInfoSuperPrint.SMAdmixtAddt4}"",
                    ""SMAdmixtAgent1"": ""{saveConMixerDetailInfoSuperPrint.SMAdmixtAgent1}"",
                    ""SMAdmixtAgent2"": ""{saveConMixerDetailInfoSuperPrint.SMAdmixtAgent2 }"",
                    ""SMAdmixtAgent3"": ""{saveConMixerDetailInfoSuperPrint.SMAdmixtAgent3}"",
                    ""SMAdmixtAgent4"": ""{saveConMixerDetailInfoSuperPrint.SMAdmixtAgent4}"",
                    ""SMAdmixtAgent5"": ""{saveConMixerDetailInfoSuperPrint.SMAdmixtAgent5}"",
                    ""SMAdmixtAgent6"": ""{saveConMixerDetailInfoSuperPrint.SMAdmixtAgent6}"",
                    ""SMAdmixtAgent7"": ""{saveConMixerDetailInfoSuperPrint.SMAdmixtAgent7}"",
                    ""SMAdmixtAgent8"": ""{saveConMixerDetailInfoSuperPrint.SMAdmixtAgent8}"",
                    ""SMAdmixtAgent9"": ""{saveConMixerDetailInfoSuperPrint.SMAdmixtAgent9}"",
                    ""SMAdmixtAgent10"": ""{saveConMixerDetailInfoSuperPrint.SMAdmixtAgent10}"",
                    ""SMWaterBindRatio"": ""{saveConMixerDetailInfoSuperPrint.SMWaterBindRatio}"",
                    ""SMSandRate"": ""{saveConMixerDetailInfoSuperPrint.SMSandRate}"",

                    ""FldSMCem1"": ""{saveConMixerDetailInfoSuperPrint.FldSMCem1}"",
                    ""FldSMCem2"": ""{saveConMixerDetailInfoSuperPrint.FldSMCem2}"",
                    ""FldSMCem3"": ""{saveConMixerDetailInfoSuperPrint.FldSMCem3}"",
                    ""FldSMCem4"": ""{saveConMixerDetailInfoSuperPrint.FldSMCem4}"",
                    ""FldSMCem5"": ""{saveConMixerDetailInfoSuperPrint.FldSMCem5}"",
                    ""FldSMCem6"": ""{saveConMixerDetailInfoSuperPrint.FldSMCem6}"",
                    ""FldSMWater1"": ""{saveConMixerDetailInfoSuperPrint.FldSMWater1}"",
                    ""FldSMWater2"": ""{saveConMixerDetailInfoSuperPrint.FldSMWater2}"",
                    ""FldSMWater3"": ""{saveConMixerDetailInfoSuperPrint.FldSMWater3}"",
                    ""FldSMRcycWashWater"": ""{saveConMixerDetailInfoSuperPrint.FldSMRcycWashWater}"",
                    ""FldSMSand1"": ""{saveConMixerDetailInfoSuperPrint.FldSMSand1}"",
                    ""FldSMSand2"": ""{saveConMixerDetailInfoSuperPrint.FldSMSand2}"",
                    ""FldSMSand3"": ""{saveConMixerDetailInfoSuperPrint.FldSMSand3}"",
                    ""FldSMSand4"": ""{saveConMixerDetailInfoSuperPrint.FldSMSand4}"",
                    ""FldSMCoasAggr1"": ""{saveConMixerDetailInfoSuperPrint.FldSMCoasAggr1}"",
                    ""FldSMCoasAggr2"": ""{saveConMixerDetailInfoSuperPrint.FldSMCoasAggr2}"",
                    ""FldSMCoasAggr3"": ""{saveConMixerDetailInfoSuperPrint.FldSMCoasAggr3}"",
                    ""FldSMAdmixtAddt1"": ""{saveConMixerDetailInfoSuperPrint.FldSMAdmixtAddt1}"",
                    ""FldSMAdmixtAddt2"": ""{saveConMixerDetailInfoSuperPrint.FldSMAdmixtAddt2}"",
                    ""FldSMAdmixtAddt3"": ""{saveConMixerDetailInfoSuperPrint.FldSMAdmixtAddt3}"",
                    ""FldSMAdmixtAddt4"": ""{saveConMixerDetailInfoSuperPrint.FldSMAdmixtAddt4}"",
                    ""FldSMAdmixtAgent1"": ""{saveConMixerDetailInfoSuperPrint.FldSMAdmixtAgent1}"",
                    ""FldSMAdmixtAgent2"": ""{saveConMixerDetailInfoSuperPrint.FldSMAdmixtAgent2 }"",
                    ""FldSMAdmixtAgent3"": ""{saveConMixerDetailInfoSuperPrint.FldSMAdmixtAgent3}"",
                    ""FldSMAdmixtAgent4"": ""{saveConMixerDetailInfoSuperPrint.FldSMAdmixtAgent4}"",
                    ""FldSMAdmixtAgent5"": ""{saveConMixerDetailInfoSuperPrint.FldSMAdmixtAgent5}"",
                    ""FldSMAdmixtAgent6"": ""{saveConMixerDetailInfoSuperPrint.FldSMAdmixtAgent6}"",
                    ""FldSMAdmixtAgent7"": ""{saveConMixerDetailInfoSuperPrint.FldSMAdmixtAgent7}"",
                    ""FldSMAdmixtAgent8"": ""{saveConMixerDetailInfoSuperPrint.FldSMAdmixtAgent8}"",
                    ""FldSMAdmixtAgent9"": ""{saveConMixerDetailInfoSuperPrint.FldSMAdmixtAgent9}"",
                    ""FldSMAdmixtAgent10"": ""{saveConMixerDetailInfoSuperPrint.FldSMAdmixtAgent10}"",
                    ""FldSMWaterBindRatio"": ""{saveConMixerDetailInfoSuperPrint.FldSMWaterBindRatio}"",
                    ""FldSMSandRate"": ""{saveConMixerDetailInfoSuperPrint.FldSMSandRate}"",

                    ""FldSMSandResidual1_1"": ""{saveConMixerDetailInfoSuperPrint.FldSMSandResidual1_1}"",
                    ""FldSMSandResidual1_2"": ""{saveConMixerDetailInfoSuperPrint.FldSMSandResidual1_2}"",
                    ""FldSMSandResidual1_3"": ""{saveConMixerDetailInfoSuperPrint.FldSMSandResidual1_3}"",
                    ""FldSMSandResidual2_1"": ""{saveConMixerDetailInfoSuperPrint.FldSMSandResidual2_1}"",
                    ""FldSMSandResidual2_2"": ""{saveConMixerDetailInfoSuperPrint.FldSMSandResidual2_2}"",
                    ""FldSMSandResidual2_3"": ""{saveConMixerDetailInfoSuperPrint.FldSMSandResidual2_3}"",
                    ""FldSMSandResidual3_1"": ""{saveConMixerDetailInfoSuperPrint.FldSMSandResidual3_1}"",
                    ""FldSMSandResidual3_2"": ""{saveConMixerDetailInfoSuperPrint.FldSMSandResidual3_2}"",
                    ""FldSMSandResidual3_3"": ""{saveConMixerDetailInfoSuperPrint.FldSMSandResidual3_3}"",
                    ""FldSMSandResidual4_1"": ""{saveConMixerDetailInfoSuperPrint.FldSMSandResidual4_1}"",
                    ""FldSMSandResidual4_2"": ""{saveConMixerDetailInfoSuperPrint.FldSMSandResidual4_2}"",
                    ""FldSMSandResidual4_3"": ""{saveConMixerDetailInfoSuperPrint.FldSMSandResidual4_3}"",
                    ""FldSMSurfaceW1"": ""{saveConMixerDetailInfoSuperPrint.FldSMSurfaceW1}"",
                    ""FldSMSurfaceW2"": ""{saveConMixerDetailInfoSuperPrint.FldSMSurfaceW2}"",
                    ""FldSMSurfaceW3"": ""{saveConMixerDetailInfoSuperPrint.FldSMSurfaceW3}"",
                    ""FldSMSurfaceW4"": ""{saveConMixerDetailInfoSuperPrint.FldSMSurfaceW4}"",
                    ""FldSMCoasAggrPass1_1"": ""{saveConMixerDetailInfoSuperPrint.FldSMCoasAggrPass1_1}"",
                    ""FldSMCoasAggrPass1_2"": ""{saveConMixerDetailInfoSuperPrint.FldSMCoasAggrPass1_2}"",
                    ""FldSMCoasAggrPass1_3"": ""{saveConMixerDetailInfoSuperPrint.FldSMCoasAggrPass1_3}"",
                    ""FldSMCoasAggrPass1_4"": ""{saveConMixerDetailInfoSuperPrint.FldSMCoasAggrPass1_4}"",
                    ""FldSMCoasAggrPass2_1"": ""{saveConMixerDetailInfoSuperPrint.FldSMCoasAggrPass2_1}"",
                    ""FldSMCoasAggrPass2_2"": ""{saveConMixerDetailInfoSuperPrint.FldSMCoasAggrPass2_2}"",
                    ""FldSMCoasAggrPass2_3"": ""{saveConMixerDetailInfoSuperPrint.FldSMCoasAggrPass2_3}"",
                    ""FldSMCoasAggrPass2_4"": ""{saveConMixerDetailInfoSuperPrint.FldSMCoasAggrPass2_4}"",
                    ""FldSMCoasAggrPass3_1"": ""{saveConMixerDetailInfoSuperPrint.FldSMCoasAggrPass3_1}"",
                    ""FldSMCoasAggrPass3_2"": ""{saveConMixerDetailInfoSuperPrint.FldSMCoasAggrPass3_2}"",
                    ""FldSMCoasAggrPass3_3"": ""{saveConMixerDetailInfoSuperPrint.FldSMCoasAggrPass3_3}"",
                    ""FldSMCoasAggrPass3_4"": ""{saveConMixerDetailInfoSuperPrint.FldSMCoasAggrPass3_4}"",
                    ""FldSMCoasAggrSurfaceW1"": ""{saveConMixerDetailInfoSuperPrint.FldSMCoasAggrSurfaceW1}"",
                    ""FldSMCoasAggrSurfaceW2"": ""{saveConMixerDetailInfoSuperPrint.FldSMCoasAggrSurfaceW2}"",
                    ""FldSMCoasAggrSurfaceW3"": ""{saveConMixerDetailInfoSuperPrint.FldSMCoasAggrSurfaceW3}"",
                    ""FldSMRcycWContent"": ""{saveConMixerDetailInfoSuperPrint.FldSMRcycWContent}"",
                }}";

                string methodName = System.Reflection.MethodBase.GetCurrentMethod().Name;

                try
                {
                    Dictionary<string, string> dict = await hPMS_OpenAPI.Post(json, destUrl, $"{this.GetType().Name} - {saveConMixerDetailInfoSuperPrint.Id.ToString()}");

                    if ("YES".Equals((string)dict["Result"].ToUpper()))          // 정상처리
                    {
                        await this.SetResult(currentTime, (string)dict["Result"], saveConMixerDetailInfoSuperPrint);
                    }
                    else                                                    // 오류 처리
                    {
                        string resultMsg = (string)dict["Result"];
                        throw new OpenApiException("Error", $"{currentTime} {this.GetType().Name} {resultMsg}");
                    }
                }
                catch (OpenApiException ex)
                {
                    GlobalLog.LogEvent(EventLogEntryType.Error, $"{this.GetType().Name} [{ex.ResultCode}] : {ex.ResultMessage}");
                }
                //                GlobalLog.LogEvent(EventLogEntryType.Information, $"{this.GetType().Name} {methodName}");

            }

            public async Task<bool> SetResult(string LTime, string Result, SaveConMixerDetailInfoSuperPrint saveConMixerDetailInfoSuperPrint)
            {
                string sqlScript = string.Empty;
                string methodName = System.Reflection.MethodBase.GetCurrentMethod().Name;

                try
                {
                    sqlScript += string.Format($@"
                        UPDATE  A
                        SET     A.[LTime] = '{LTime}'
                                , A.[Result] = '{Result}'
                        FROM    [dbo].[SaveConMixerDetailInfoSuperPrint] A
                        WHERE   1 = 1
                        AND     A.[Id] = '{saveConMixerDetailInfoSuperPrint.Id}'
                        "
                    );

                    await Common.DbExecute(sqlScript);      // DB 실행

                }
                catch (Exception ex)
                {
                    GlobalLog.LogEvent(EventLogEntryType.Error, $"{this.GetType().Name} {methodName} : {ex.Message}");
                    return false;

                }

                return true;
            }

            public async Task SqlDependencyStart()
            {
                SqlDependency.Start(Common.connectionString);

                try
                {
                    using (var connection = new SqlConnection(Common.connectionString))
                    {
                        await connection.OpenAsync();

                        using (var command = new SqlCommand($"SELECT [Id], [PjtCode], [SplrCode], [VehicMgtNo], [InvoNo], [PourNo] FROM [dbo].[SaveConMixerDetailInfoSuperPrint]", connection))
                        {
                            //command.CommandTimeout = 30;
                            command.Notification = null;

                            _dependency = new SqlDependency(command);
                            _dependency.OnChange += OnDependencyChange;

                            using (var reader = await command.ExecuteReaderAsync())
                            {
                                GlobalLog.LogEvent(EventLogEntryType.Information, $"{this.GetType().Name} SQL Dependency Ready");

                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    // 예외를 로깅합니다.
                    GlobalLog.LogEvent(EventLogEntryType.Error, $"SqlDependencyStart() 호출 중 오류 발생: {ex.Message}");
                }
            }

            private async void OnDependencyChange(object sender, SqlNotificationEventArgs e)
            {
                // 예외 처리를 위해 별도의 비동기 메서드를 호출
                await HandleDependencyChangeAsync(e).ConfigureAwait(false);
            }

            private async Task HandleDependencyChangeAsync(SqlNotificationEventArgs e)
            {
                try
                {
                    if (e.Info == SqlNotificationInfo.Insert || e.Info == SqlNotificationInfo.Update)
                    {
                        GlobalLog.LogEvent(EventLogEntryType.Information, $"{this.GetType().Name} SQL Notification received: {e.Info}");
                        await Execute(null);
                    }

                    await CleanUpDependency();
                }
                catch (Exception ex)
                {
                    GlobalLog.LogEvent(EventLogEntryType.Error, $"HandleDependencyChangeAsync() 호출 중 오류 발생: {ex.Message}");
                }
            }

            private async Task CleanUpDependency()
            {
                try
                {

                    if (_dependency != null)
                    {
                        _dependency.OnChange -= OnDependencyChange;
                        _dependency = null;
                        SqlDependency.Stop(Common.connectionString);
                        await SqlDependencyStart();
                    }
                }
                catch (Exception ex)
                {
                    GlobalLog.LogEvent(EventLogEntryType.Error, $"CleanUpDependency() 호출 중 오류 발생: {ex.Message}");
                }
            }

            public void SqlDependencyStop()
            {
                // Stop 호출 전에 _dependency의 상태 확인
                if (_dependency != null)
                {
                    SqlDependency.Stop(Common.connectionString);
                    _dependency = null;

                }
            }

        }

    }
}
