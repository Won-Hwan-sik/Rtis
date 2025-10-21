using System;
using System.Data;
using System.Data.SqlClient;
using System.Threading.Tasks;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Xml;

namespace Rtis
{
    public class Common
    {
        public static ConnectionMSSQLDB AllbaroDB_conn { get; set; }
        public static RequestBody requestBody { get; set; }
        public static SqlConnectionStringBuilder connStringBuilder { get; set; }
        public static string connectionString { get; set; }

        public static void RTISConfig()
        {
            try
            {
                // config.xml 파일 경로 설정
                string currentDirectory = Path.GetDirectoryName(Assembly.GetEntryAssembly().Location);
                string xmlFilePath = Path.Combine(currentDirectory, "config.xml");

                // XmlDocument 객체 생성 및 config.xml 파일 로드
                XmlDocument xmlDoc = new XmlDocument();
                xmlDoc.Load(xmlFilePath);

                // AllbaroConfig 노드 선택하여 각 변수에 저장
                XmlNode rtisConfigNode = xmlDoc.SelectSingleNode("RTISConfig");
                if (rtisConfigNode == null)
                    throw new InvalidOperationException("RTISConfig 노드가 존재하지 않습니다.");

                // requestBody 객체에 필요한 값을 XML 파일에서 추출한 값으로 설정
                requestBody = new RequestBody()
                {
                    vendorCode = rtisConfigNode.SelectSingleNode("VENDORCODE").InnerText,
                    aesKey = rtisConfigNode.SelectSingleNode("AESKEY").InnerText,
                    aesIV = rtisConfigNode.SelectSingleNode("AESIV").InnerText,
                    sInterfaceID = rtisConfigNode.SelectSingleNode("SINTERFACEID").InnerText,
                };

                // AllbaroDB_conn 노드 선택하여 자식 노드들의 값을 추출하여 ConnectionMSSQLDB 객체에 저장
                // 건설사 정보 테이블 올바로 계정에 같이 있음
                XmlNode allbaroDB_connNode = rtisConfigNode.SelectSingleNode("AllbaroDB_conn");
                if (allbaroDB_connNode == null)
                    throw new InvalidOperationException("AllbaroDB_conn 노드가 존재하지 않습니다.");

                connStringBuilder = new SqlConnectionStringBuilder()
                {
                    DataSource = allbaroDB_connNode.SelectSingleNode("DataSource").InnerText,
                    InitialCatalog = allbaroDB_connNode.SelectSingleNode("InitialCatalog").InnerText,
                    UserID = allbaroDB_connNode.SelectSingleNode("UserID").InnerText,
                    Password = allbaroDB_connNode.SelectSingleNode("Password").InnerText,
                    IntegratedSecurity = false,
                };

                connectionString = connStringBuilder.ConnectionString;
                AllbaroDB_conn = new ConnectionMSSQLDB();

            }
            catch (Exception ex)
            {
                // 적절한 예외 처리 또는 로깅
                GlobalLog.LogEvent(EventLogEntryType.Error, $"Config 파일 로드 중 오류 발생: { ex.Message}");
            }
        }

        /// <summary>
        /// DB Server 연결
        /// </summary>
        public static async Task DbExecute(string sqlScript)
        {
            try
            {
                // 데이터베이스 연결
                await AllbaroDB_conn.ConnectSQLDBAsync();
                if (AllbaroDB_conn.IsConnected())
                {
                    await AllbaroDB_conn.CommonLookUpRsAsync(sqlScript);        // SQL 쿼리 실행
                }

                AllbaroDB_conn.Dispose();
            }
            catch (Exception ex)
            {
                string methodName = System.Reflection.MethodBase.GetCurrentMethod().Name;
                GlobalLog.LogEvent(EventLogEntryType.Error, $"{methodName} : {ex.Message}");
            }

        }
        public static async Task<DataSet> DbExecute(string sqlScript, string flag)
        {
            DataSet _ds = new DataSet();

            try
            {
                await AllbaroDB_conn.ConnectSQLDBAsync();
                if (AllbaroDB_conn.IsConnected())
                {
                    _ds = await AllbaroDB_conn.CommonLookUpRsAsync(sqlScript, flag);
                }

                AllbaroDB_conn.Dispose();
            }
            catch (Exception ex)
            {
                // 에러 발생 시 로그 기록하고 null 반환
                string methodName = System.Reflection.MethodBase.GetCurrentMethod().Name;
                GlobalLog.LogEvent(EventLogEntryType.Error, $"{methodName} : {ex.Message}");
                _ds = null;
            }
            return _ds;

        }

        /// <summary>
        /// 공통 RequestBody
        /// </summary>
        public class RequestBody
        {
            public string vendorCode { get; set; }      // 송신사 코드
            public string aesKey { get; set; }          // 송신사 보안키
            public string aesIV { get; set; }           // 벡터값
            public string sInterfaceID { get; set; }    // 개발 or 운영
        }

    }

    /// <summary>
    /// Open API 호출에서 예외가 발생할 때 사용하는 사용자 정의 예외 클래스입니다.
    /// </summary>
    public class OpenApiException : Exception
    {
        public string ResultCode { get; }       // Open API 결과 코드
        public string ResultMessage { get; }    // Open API 결과 메시지

        // Open API 예외 처리를 위한 예외 클래스
        public OpenApiException(string resultCode, string resultMessage)
            : base(resultMessage)
        {
            ResultCode = resultCode;
            ResultMessage = resultMessage;
        }
    }

    /// <summary>
    /// 로그를 관리하기 위한 클래스
    /// </summary>
    public static class GlobalLog
    {
        public static Form1 obj;

        // 현재 프로젝트의 이름을 가져오는 메서드
        private static string GetCurrentProjectName()
        {
            return Assembly.GetExecutingAssembly().GetName().Name;
        }

        // 로그 레벨과 메시지를 인자로 받아서 로그 이벤트 발생
        public static void LogEvent(EventLogEntryType eLevel, string msg)
        {
            LogData(eLevel, msg);
        }

        #region Log OverLoading
        // 로그 레벨과 로그 메시지를 인자로 받아서 로그 작성
        private static void Log(EventLogEntryType eLevel, string LogDesc)
        {
            string logInfo = CreateLogInfo(DateTime.Now, eLevel, LogDesc);
            UpdateListBox(logInfo);
            WriteEventLogEntry(eLevel, logInfo);
        }

        // 로그 레벨, 로그 메시지, 로그 작성 시간을 인자로 받아서 로그 작성
        private static void Log(DateTime dTime, EventLogEntryType eLevel, string LogDesc)
        {
            string logInfo = CreateLogInfo(dTime, eLevel, LogDesc);
            UpdateListBox(logInfo);
            WriteEventLogEntry(eLevel, logInfo);
        }

        // 공통 로그 정보 생성
        private static string CreateLogInfo(DateTime dTime, EventLogEntryType eLevel, string LogDesc)
        {
            return $"{dTime:yyyy-MM-dd HH:mm:ss} [{eLevel}] {LogDesc}";
        }

        // ListBox 업데이트
        private static void UpdateListBox(string logInfo)
        {
            obj.lboxLog.Items.Insert(0, logInfo);   // 새로운 로그 정보를 ListBox의 맨 위에 추가

            // ListBox의 아이템 수가 1000개를 초과하면, 가장 오래된 아이템(맨 아래의 아이템)을 삭제
            while (obj.lboxLog.Items.Count > 1000)
            {
                obj.lboxLog.Items.RemoveAt(obj.lboxLog.Items.Count - 1);
            }
        }

        // 로그 레벨과 로그 데이터를 인자로 받아 콜백 함수를 이용해 스레드 세이프하게 로그 작성
        public static void LogData(EventLogEntryType enLog, string strData)
        {
            obj.Invoke(new Action(delegate ()
            {
                Log(enLog, strData);
            }));
        }

        // 윈도우 OS의 이벤트뷰어에 로그 저장
        private static void WriteEventLogEntry(EventLogEntryType enLog, string message)
        {
            using (EventLog eventLog = new EventLog())
            {
                if (!EventLog.SourceExists(GetCurrentProjectName()))
                {
                    EventLog.CreateEventSource(GetCurrentProjectName(), GetCurrentProjectName());
                }

                eventLog.Source = GetCurrentProjectName();
                const int eventID = 1024;
                eventLog.WriteEntry(message, enLog, eventID);
            }
        }
        #endregion Log OverLoading

    }

}
