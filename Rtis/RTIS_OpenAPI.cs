using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Linq;
using Newtonsoft.Json;

namespace Rtis
{
    public class RTIS_OpenAPI
    {
        /// <summary>
        /// AES 암호화
        /// </summary>
        /// <param name="data">암호화 하려는 문자 Json 데이터</param>
        /// <param name="inKey">키/param>
        /// <param name="inIV">vector (IV).</param>
        /// <returns>암호화된 문자열</returns>
        public static string AES_Encrypt(string data, string inKey, string inIV)
        {
            byte[] Key = Convert.FromBase64String(inKey);
            byte[] IV = Convert.FromBase64String(inIV);

            // 인자 검사
            if (string.IsNullOrEmpty(data)) throw new ArgumentNullException(nameof(data));
            if (Key == null || Key.Length <= 0) throw new ArgumentNullException(nameof(Key));
            if (IV == null || IV.Length <= 0) throw new ArgumentNullException(nameof(IV));

            byte[] encrypted;

            // AesCryptoServiceProvider 객체 생성
            using (AesCryptoServiceProvider aesAlg = new AesCryptoServiceProvider())
            {
                aesAlg.Key = Key;
                aesAlg.IV = IV;
                //aesAlg.Mode = CipherMode.CBC;
                //aesAlg.Padding = PaddingMode.PKCS7;
                //aesAlg.BlockSize = 128;

                // 암호화 변환기 생성
                ICryptoTransform encryptor = aesAlg.CreateEncryptor(aesAlg.Key, aesAlg.IV);

                // 암호화를 위한 메모리 스트림 생성
                using (MemoryStream msEncrypt = new MemoryStream())
                {
                    using (CryptoStream csEncrypt = new CryptoStream(msEncrypt, encryptor, CryptoStreamMode.Write))
                    {
                        using (StreamWriter swEncrypt = new StreamWriter(csEncrypt))
                        {
                            // 데이터를 스트림에 쓰기
                            swEncrypt.Write(data);
                        }
                        encrypted = msEncrypt.ToArray();
                    }
                }
            }

            return Convert.ToBase64String(encrypted);   // 암호화된 데이터를 base64 문자열로 변환하여 반환
        }

        /// <summary>
        /// AES 암호화
        /// </summary>
        /// <param name="data">암호화 하려는 문자 Json 데이터</param>
        /// <param name="inKey">키/param>
        /// <param name="inIV">vector (IV).</param>
        /// <returns>복호화된 문자열</returns>
        public static string AES_Decrypt(string encryptedData, string inKey, string inIV)
        {
            byte[] Key = Convert.FromBase64String(inKey);
            byte[] IV = Convert.FromBase64String(inIV);

            // 인자 검사
            if (string.IsNullOrEmpty(encryptedData)) throw new ArgumentNullException(nameof(encryptedData));
            if (Key == null || Key.Length <= 0) throw new ArgumentNullException(nameof(Key));
            if (IV == null || IV.Length <= 0) throw new ArgumentNullException(nameof(IV));

            // base64 문자열을 바이트 배열로 변환
            byte[] cipherText = Convert.FromBase64String(encryptedData);
            string plaintext = null;

            // AesCryptoServiceProvider 객체 생성
            using (AesCryptoServiceProvider aesAlg = new AesCryptoServiceProvider())
            {
                aesAlg.Key = Key;
                aesAlg.IV = IV;
                //aesAlg.Mode = CipherMode.CBC;
                //aesAlg.Padding = PaddingMode.PKCS7;
                //aesAlg.BlockSize = 128;

                // 복호화 변환기 생성
                ICryptoTransform decryptor = aesAlg.CreateDecryptor(aesAlg.Key, aesAlg.IV);

                // 복호화를 위한 메모리 스트림 생성
                using (MemoryStream msDecrypt = new MemoryStream(cipherText))
                {
                    using (CryptoStream csDecrypt = new CryptoStream(msDecrypt, decryptor, CryptoStreamMode.Read))
                    {
                        using (StreamReader srDecrypt = new StreamReader(csDecrypt))
                        {
                            // 복호화된 데이터를 문자열로 읽어옴
                            plaintext = srDecrypt.ReadToEnd();
                        }
                    }
                }
            }

            return plaintext;
        }

        public async Task<Dictionary<string, string>> Post(string jsonData, string sUrl, string id)
        {
            Dictionary<string, string> dict = new Dictionary<string, string>();

            try
            {
                using (HttpClient client = new HttpClient())
                {
                    client.Timeout = TimeSpan.FromMinutes(5);
                    HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, sUrl);

                    // JSON 데이터 AES 암호화
                    string encryptedData = AES_Encrypt(jsonData, Common.requestBody.aesKey, Common.requestBody.aesIV);
                    string urlEncodedData = Uri.EscapeDataString(encryptedData);

                    var contentData = new Dictionary<string, string>
                    {
                        { "vendor", Common.requestBody.vendorCode },
                        { "info", urlEncodedData }
                    };

                    request.Content = new FormUrlEncodedContent(contentData);
                    request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/x-www-form-urlencoded");

                    HttpResponseMessage response = await client.SendAsync(request);
                    string responseBody = await response.Content.ReadAsStringAsync();
                    // 로그로 응답 내용 확인
                    GlobalLog.LogEvent(System.Diagnostics.EventLogEntryType.Information, $"{id} Received response: {responseBody}");

                    if (response.IsSuccessStatusCode)
                    {
                        if (responseBody.StartsWith("[{") && responseBody.EndsWith("}]")) // Check if the response is likely JSON
                        {
                            try
                            {
                                var responseList = JsonConvert.DeserializeObject<List<Dictionary<string, string>>>(responseBody);
                                dict = responseList.FirstOrDefault();
                            }
                            catch (JsonException jsonEx)
                            {
                                // JSON 파싱 에러 로그
                                GlobalLog.LogEvent(System.Diagnostics.EventLogEntryType.Error, $"{id} JSON parsing error: {jsonEx.Message} with response {responseBody}");
                            }
                        }
                        else
                        {
                            GlobalLog.LogEvent(System.Diagnostics.EventLogEntryType.Error, $"{id} Received unexpected HTML or malformed JSON response.");
                            throw new InvalidOperationException($"{id} Unexpected response format.");
                        }
                    }
                    else
                    {
                        GlobalLog.LogEvent(System.Diagnostics.EventLogEntryType.Error, $"{id} HTTP Error: {response.StatusCode} - {responseBody}");
                        throw new HttpRequestException($"{id} Request failed: {response.StatusCode} - {await response.Content.ReadAsStringAsync()}");
                    }
                }
            }
            catch (JsonException jsonEx)
            {
                GlobalLog.LogEvent(System.Diagnostics.EventLogEntryType.Error, $"{id} JSON parsing error: {jsonEx.Message}");
            }
            catch (KeyNotFoundException knfEx)
            {
                GlobalLog.LogEvent(System.Diagnostics.EventLogEntryType.Error, $"{id} {sUrl} Key not found in dictionary: {knfEx.Message}");
            }
            catch (Exception ex)
            {
                string methodName = System.Reflection.MethodBase.GetCurrentMethod().Name;
                GlobalLog.LogEvent(System.Diagnostics.EventLogEntryType.Error, $"{id} {sUrl} {methodName} : {ex.Message}");
            }

            return dict;
        }

    }
}
