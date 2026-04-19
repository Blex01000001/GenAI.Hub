using Microsoft.Extensions.DependencyInjection;
using GenAI.Hub.Abstractions.Interfaces;
using GenAI.Hub.Abstractions.Models.Requests;
using GenAI.Hub.Abstractions.Constants;
using GenAI.Hub.Providers.Google;
using GenAI.Hub.AppServices.Parsers;
using GenAI.Hub.AppServices.Configuration;
using GenerativeAI.Types;
using GenAI.Hub.AppServices.TableRecognizer;
using GenAI.Hub.AppServices.Models.Response;
using GenAI.Hub.Abstractions.Enums;
using GenAI.Hub.Abstractions.Models.Common;
using GenAI.Hub.Orchestrator;
using GenAI.Hub.Abstractions.Models.Responses;
using GenAI.Hub.Providers.OpenAI;
using GenAI.Hub.Providers.Anthropic;
using AnthropicModels = Anthropic.SDK.Constants.AnthropicModels;
using GenAI.Hub.Providers.xAI;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Configuration;
using System.IO;
using System.Drawing;
using Anthropic.SDK.Messaging;
using Microsoft.Extensions.Logging;
using Serilog;
using System.Collections.Generic;
using Serilog.Context;
using GenAI.Hub.AppServices.ConsensusService;
using GenAI.Hub.AppServices.ConsensusService.Models;
using GenAI.Hub.AppServices.Attributes;
using PdfSharp.Pdf.IO;
using PdfSharp.Pdf;


namespace GenAI.Hub
{
    internal class Program
    {
        static async Task Main(string[] args)
        {
            Log.Logger = new LoggerConfiguration()
                .Enrich.FromLogContext()
                .WriteTo.Map("OperationId", "filename", (opId, wt) =>
                {
                    // 第一個檔案：一般的 Log 紀錄
                    wt.Conditional(
                        ev => !ev.Properties.ContainsKey("FileName") && !ev.Properties.ContainsKey("IsResult"),
                        sink => sink.File(
                            path: $"logs/{opId}/Log.log",
                            shared: true,
                            outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss} [{Level:u3}] {Message:lj}{NewLine}{Exception}"
                        )
                    );
                    // 第二個檔案：專門寫入 content 的檔案
                    wt.Conditional(
                        ev => ev.Properties.ContainsKey("FileName"),
                        sink => sink.Map("FileName", "fileName", (fileName, innerWt) =>
                        {
                            if (fileName == null) return;
                            innerWt.File(
                                path: $"logs/{opId}/{fileName}.txt",
                                shared: true,
                                outputTemplate: "{Message:lj}{NewLine}"
                            );
                        })
                    );
                    // 第三個檔案：寫入結果
                    wt.Conditional(
                        ev => ev.Properties.ContainsKey("IsResult"),
                        sink => sink.File(
                            path: $"logs/{opId}/Result.txt",
                            shared: true,
                            outputTemplate: "{Message:lj}{NewLine}"
                        )
                    );
                    wt.Conditional(
                        ev => ev.Properties.ContainsKey("IsConflict"),
                        sink => sink.File(
                            path: $"logs/{opId}/Conflict.txt",
                            shared: true,
                            outputTemplate: "{Message:lj}{NewLine}"
                        )
                    );
                })
                .CreateLogger();
            try
            {
                var config = new ConfigurationBuilder()
                    .AddJsonFile("appsettings.json")
                    .Build();

                // 2. 建立 DI 容器 (ServiceCollection)
                var services = new ServiceCollection();
                services.Configure<AiOptions>(config.GetSection(AiOptions.SectionName));

                // 3. 配置 Logging 服務
                services.AddLogging(loggingBuilder =>
                {
                    loggingBuilder.ClearProviders(); // 移除預設的 Console Log
                    loggingBuilder.AddSerilog();    // 灌入 Serilog 靈魂
                });

                // 4. 註冊你的服務 (Orchestrator 與 Provider)
                services.AddSingleton<IAiTaskOrchestrator, AiTaskOrchestrator>();
                services.AddSingleton<ITableRecognizerService, TableRecognizerService>();
                services.AddSingleton<IConsensusService<ValveDimension>, FormConsensusService<ValveDimension>>();
                services.AddTransient<IGenAiService, GoogleAIService>();
                services.AddTransient<IGenAiService, OpenAIService>();
                services.AddTransient<IGenAiService, AnthropicAIService>();
                services.AddTransient<IGenAiService, xAIGrokService>();

                // 5. 建立 ServiceProvider (建立容器實體)
                var serviceProvider = services.BuildServiceProvider();

                // 6. 測試：從容器取得 Orchestrator
                var orchestrator = serviceProvider.GetRequiredService<IAiTaskOrchestrator>();
                var recognizerService = serviceProvider.GetRequiredService<ITableRecognizerService>();
                var formConsensusService = serviceProvider.GetRequiredService<IConsensusService<ValveDimension>>();

                string filePath = @"H:\PDFs\4.pdf";
                string operationId = $"{Path.GetFileNameWithoutExtension(filePath)}_{DateTime.Now:yyyyMMdd_HHmmss}";
                LogContext.PushProperty("OperationId", operationId);
                string prompt = @"
## 你現在是一位專業的管線設計工程師，你的任務是分析附檔中的閥門尺寸表（Dimension Table）:
1.定位表格：請忽略工程圖面與一般說明文字，僅提取標題包含 SIZE, Tag no., ITEM, A, F, H, K 等維度參數的表格內容。
2.欄位辨識：請精確辨識標題列（Header Row），並注意包含分母的英吋單位（如 1/2"", 1-1/2""）。
3.資料提取：請逐列（Row by Row）提取所有數值，確保 Tag no. 與 ITEM 的對應關係正確。
4.確保數字與單位與原文完全一致，不要進行四捨五入或格式轉換

## Output Format
請務必僅以 JSON 格式回傳，不要包含任何前言、思考過程、結尾文字(如 ```json 或 ```)。格式必須符合以下結構：
* status: 僅限回傳 ""success"" 或 ""error""。
* message: 自然語言說明欄位。
    -若成功：請簡述提取了幾筆資料、是否有數值模糊或缺項（例如：""成功提取 4 筆尺寸，其中 1-1/2"" 的 K 值較模糊已標註""）。
    -若失敗：請具體說明失敗原因（例如：""找不到包含 SIZE, A, F 等標題的表格，僅發現材料清單""）。
* dimensions: 提取到的資料陣列，失敗時必須為 []。
<Success_Example>
{
    ""status"": ""success"",
    ""message"": ""[說明欄位]"",
    ""dimensions"":[{
        ""size_inch"": ""1/2\"""",
        ""size_mm"": ""15"",
        ""A"": ""15"",
        ""F"": ""35"",
        ""L"": ""108"",...,
        ""tag_no"": ""V25619"",
        ""item"": ""15-1"",...
    }...]
}
</Success_Example>

<Error_Example>
{
    ""status"": ""error"",
    ""message"": ""未發現維度參數表，請檢查文件內容。"",
    ""dimensions"": []
}
</Error_Example>

";
                string prompt2 = "用100字介紹你自己";

                
                var pdfDic = SplitPdfToDictionary(TransFile(filePath));

                foreach (var pdf in pdfDic)
                {
                    OrchestrationRequest orchestrationRequest = new OrchestrationRequest
                    {
                        BaseRequest = new PromptRequest()
                        {
                            Prompt = prompt,
                            FileName = Path.GetFileNameWithoutExtension(filePath),
                            FileData = pdf.Value,
                            PageIndex = pdf.Key,
                            MimeType = TransMimeType(filePath),
                            Temperature = 1.0,
                            MaxTokens = 10000
                        },
                        Targets = new List<ServiceTarget>
                        {
                            new ServiceTarget(AiProviderType.GoogleCloud, GoogleAIModels.Gemmma3_27B), // 目前四個唯一可以真的完全免費(不用先儲值也能用)，光是免費的GEMMA3 27B準確率就很高，額度又多
                            //new ServiceTarget(AiProviderType.OpenAiCloud, OpenAIModels.Gpt5_1), // 一定要儲值才能用(免費階級也一樣)，設定超多又複雜，有些設定還只能從網頁設定，KEY只會顯示一次，辨識出來的值全是幻覺
                            new ServiceTarget(AiProviderType.Anthropic, AnthropicModels.Claude4Opus), // 一定要儲值才能用(免費階級也一樣)，付完錢很~久~才能用，準確率高
                            new ServiceTarget(AiProviderType.xAIGrok, xAIModels.Grok420_Reasoning) // 一定要儲值才能用(免費階級也一樣)，刷卡完馬上可用，發API的格式搞超久!!問AI產出的格式全部都是幻覺+鬼打牆...但辨識準確率高
                        }
                    };
                    // Execute AI Service Parallel
                    List<GenAiResponse> AiResponses = await orchestrator.ExecuteParallelAsync(orchestrationRequest);

                    // Table Recognize
                    List<FormResponse> formResponses = recognizerService.ParseAsync(AiResponses);

                    // Get Consensus
                    ConsensusResult<ValveDimension> consensusResult = formConsensusService.Execute(formResponses);
                }







                ////測試資料
                //List<FormResponse> formResponses = new List<FormResponse>()
                //{
                //    new FormResponse()
                //    {
                //        Status = "success",
                //        Message = "Processed by Gemini",
                //        Dimensions = new List<Dictionary<string, string>>
                //        {
                //            new Dictionary<string, string>
                //            {
                //                { "size_inch", "1/2\"" },
                //                { "size_mm", "50" },
                //                { "tag_no", "|V1001" },
                //                { "item", "87-1|" },
                //                { "L", "125" }
                //            },
                //            new Dictionary<string, string>
                //            {
                //                { "size_inch", "3/4\"" },
                //                { "size_mm", "80" },
                //                { "tag_no", "V1002" },
                //                { "item", "87-2" },
                //                { "L", "152" }
                //            },
                //            new Dictionary<string, string>
                //            {
                //                { "size_inch", "4\"" },
                //                { "size_mm", "100" },
                //                { "tag_no", "V1004" },
                //                { "item", "87-3" },
                //                { "L", "187" }
                //            },
                //            new Dictionary<string, string>
                //            {
                //                { "size_inch", "6\"" },
                //                { "size_mm", "120" },
                //                { "tag_no", "V1005" },
                //                { "item", "87-4" },
                //                { "L", "258" }
                //            }
                //        }
                //    },

                //    new FormResponse()
                //    {
                //        Status = "success",
                //        Message = "Processed by Grok",
                //        Dimensions = new List<Dictionary<string, string>>
                //        {
                //            new Dictionary<string, string>
                //            {
                //                { "size_inch", "1/2\"" },
                //                { "size_mm", "50" },
                //                { "tag_no", "V1001" },
                //                { "item", "87-1" },
                //                { "L", "125" }
                //            },
                //            new Dictionary<string, string>
                //            {
                //                { "size_inch", "3/4\"" },
                //                { "size_mm", "80" },
                //                { "tag_no", "V1002" },
                //                { "item", "87-2" },
                //                { "L", "|152" }
                //            },
                //            new Dictionary<string, string>
                //            {
                //                { "size_inch", "4\"" },
                //                { "size_mm", "100" },
                //                { "tag_no", "/1004" },
                //                { "item", "87-3" },
                //                { "L", "187" }
                //            },
                //            new Dictionary<string, string>
                //            {
                //                { "size_inch", "6\"" },
                //                { "size_mm", "120" },
                //                { "tag_no", "V1005" },
                //                { "item", "87-4" },
                //                { "L", "258" }
                //            }
                //        }
                //    },

                //    new FormResponse()
                //    {
                //        Status = "success",
                //        Message = "Processed by GPT-4o",
                //        Dimensions = new List<Dictionary<string, string>>
                //        { 
                //            new Dictionary<string, string>
                //            {
                //                { "size_inch", "1/2\"" },
                //                { "size_mm", "50" },
                //                { "tag_no", "V1001" },
                //                { "item", "87-1" },
                //                { "L", "125" }
                //            },
                //            new Dictionary<string, string>
                //            {
                //                { "size_inch", "3/4\"" },
                //                { "size_mm", "80" },
                //                { "tag_no", "V1002" },
                //                { "item", "87-2" },
                //                { "L", "152" }
                //            },
                //            new Dictionary<string, string>
                //            {
                //                { "size_inch", "4\"" },
                //                { "size_mm", "100" },
                //                { "tag_no", "V1004" },
                //                { "item", "87-3" },
                //                { "L", "4" }
                //            },
                //            new Dictionary<string, string>
                //            {
                //                { "size_inch", "6\"" },
                //                { "size_mm", "120" },
                //                { "tag_no", "V1005" },
                //                { "item", "87-5" },
                //                { "L", "258" }
                //            }
                //        }
                //    }
                //};

                //Console.WriteLine($"\nSize\tItem\tTag no.\tL");
                //foreach (var formResponse in formResponses)
                //{
                //    foreach (var row in formResponse.Dimensions)
                //    {
                //        var size = row["size_mm"];
                //        var item = GetValueByRegex(row, ".*[Ii][Tt][Ee][Mm].*");
                //        var tag = GetValueByRegex(row, ".*[Tt][Aa][Gg].*");
                //        if (row.TryGetValue("L", out string LL)) ;
                //        Console.WriteLine($"{size}\t{tag}\t{item}\t{LL}");
                //    }
                //    Console.WriteLine($"\n");
                //}



                //// Parse to ValveDimension
                //List<ValveDimension> valveDimensions = DimensionParser<ValveDimension>(report);
                Console.Write($"\n");

                //Console.WriteLine($"\nSize\t\tItem\tTag no.\tL");
                //foreach (var item in consensusResult.Data)
                //{
                //    Console.WriteLine($"{item.Size_inch}\t{item.Size_Mm}\t{item.Item}\t{item.TagNo}\t{item.L}");
                //}

            }
            catch (Exception ex)
            {
                Log.Fatal(ex, "應用程式啟動失敗");
            }
            finally
            {
                Log.CloseAndFlush(); // 確保 Log 寫入檔案才關閉
            }


            Console.WriteLine("\n測試完成，按任意鍵退出...");
            Console.ReadKey();
        }
        static List<T> DimensionParser<T>(List<RowComparisonResult> rowComparisonResults) where T : new()
        {
            List<T> results = new List<T>();
            var properties = typeof(T).GetProperties();

            foreach (var row in rowComparisonResults)
            {
                if (row.HasConflict) continue;

                T entity = new T();
                var fieldMap = row.FieldDetails.ToDictionary(f => f.FieldName, f => f.FinalValue);

                foreach (var prop in properties)
                {
                    // 抓取屬性上的 SourceFieldAttribute
                    var attr = prop.GetCustomAttributes(typeof(SourceFieldAttribute), true)
                                   .FirstOrDefault() as SourceFieldAttribute;

                    // 如果有設定標籤，則使用標籤名稱；否則預設使用屬性名稱
                    string sourceKey = attr?.FieldName ?? prop.Name;

                    if (fieldMap.TryGetValue(sourceKey, out var rawValue) && !string.IsNullOrEmpty(rawValue))
                    {
                        try
                        {
                            var targetType = Nullable.GetUnderlyingType(prop.PropertyType) ?? prop.PropertyType;
                            var convertedValue = Convert.ChangeType(rawValue, targetType);
                            prop.SetValue(entity, convertedValue);
                        }
                        catch
                        {
                            // 這裡處理轉型失敗邏輯
                        }
                    }
                }
                results.Add(entity);
            }
            return results;
        }
        static List<T> DimensionParser_v2<T>(
            List<RowComparisonResult> rowComparisonResults,
            Dictionary<string, string> columnMapping) where T : new()
        {
            List<T> results = new List<T>();
            var type = typeof(T);

            foreach (var row in rowComparisonResults)
            {
                if (row.HasConflict) continue;
                T entity = new T();
                var fieldMap = row.FieldDetails.ToDictionary(f => f.FieldName, f => f.FinalValue);

                foreach (var map in columnMapping)
                {
                    string sourceField = map.Key;   // 例如 "size_mm"
                    string targetProp = map.Value;  // 例如 "Size_Mm"
                    if (!fieldMap.TryGetValue(sourceField, out var rawValue) || string.IsNullOrEmpty(rawValue)) continue;

                    var prop = type.GetProperty(targetProp);
                    Console.WriteLine($"prop: {prop} targetProp: {targetProp}");
                    if (prop != null)
                    {
                        try
                        {
                            // 這裡自動處理 string 到 int/decimal/double 的轉換
                            var targetType = Nullable.GetUnderlyingType(prop.PropertyType) ?? prop.PropertyType;
                            var convertedValue = Convert.ChangeType(rawValue, targetType);
                            prop.SetValue(entity, convertedValue);
                        }
                        catch
                        {
                            // 轉換失敗處理 (Log 或跳過)
                        }
                    }
                }
                results.Add(entity);
            }
            return results;
        }
        static List<T> DimensionParser_v1<T>(List<RowComparisonResult> rowComparisonResults) where T : new()
        {
            List<T> results = new List<T>();
            var type = typeof(T);
            var properties = type.GetProperties();

            foreach (var row in rowComparisonResults)
            {
                if (!row.HasConflict)
                {
                    T entity = new T();
                    var fieldMap = row.FieldDetails.ToDictionary(f => f.FieldName, f => f.FinalValue);

                    foreach (var prop in properties)
                    {
                        // 這裡假設 FieldName 與 屬性名稱一致 (忽略大小寫)
                        var match = fieldMap.Keys.FirstOrDefault(k => k.Equals(prop.Name, StringComparison.OrdinalIgnoreCase));

                        if (match != null && !string.IsNullOrEmpty(fieldMap[match]))
                        {
                            try
                            {
                                // 自動處理基本類型的轉換 (int, decimal, string 等)
                                var val = Convert.ChangeType(fieldMap[match], prop.PropertyType);
                                prop.SetValue(entity, val);
                            }
                            catch
                            {
                                // 轉換失敗時的處理邏輯，可記錄 log 或跳過
                            }
                        }
                    }
                    results.Add(entity);
                }
            }
            return results;
        }
        static List<ValveDimension> ValveDimensionParser_OLD(List<RowComparisonResult> rowComparisonResults)
        {
            List<ValveDimension> results = new List<ValveDimension>();
            foreach (var row in rowComparisonResults)
            {
                if (row.HasConflict)
                {
                    //Console.WriteLine($"第 {row.RowIndex} 列發現衝突，需要仲裁！");
                    // 這裡可以只把 row.FieldDetails 中 Status == Conflict 的部分抽出來發 API
                }
                else
                {
                    ValveDimension valveDimension = new ValveDimension();
                    //Console.WriteLine($"第 {row.RowIndex} 列比對完成，信心度高。");
                    var fieldMap = row.FieldDetails.ToDictionary(f => f.FieldName, f => f.FinalValue);
                    if (fieldMap.TryGetValue("size_mm", out var s) && int.TryParse(s, out int size))
                        valveDimension.Size_Mm = size;

                    if (fieldMap.TryGetValue("tag_no", out var tag))
                        valveDimension.TagNo = tag;

                    if (fieldMap.TryGetValue("item", out var item))
                        valveDimension.Item = item;

                    if (fieldMap.TryGetValue("L", out var l) && int.TryParse(l, out int lVal))
                        valveDimension.L = lVal;

                    results.Add(valveDimension);
                }
            }
            return results;
        }
        static byte[] TransFile(string filePath)
        {
            if (!File.Exists(filePath)) throw new FileNotFoundException("找不到指定的檔案，請檢查路徑是否正確。");
            return File.ReadAllBytes(filePath);
        }
        static string TransMimeType(string filePath)
        {
            return Path.GetExtension(filePath).ToLower() switch
            {
                ".pdf" => "application/pdf",
                ".png" => "image/png",
                ".jpg" => "image/jpeg",
                ".csv" => "text/csv",
                _ => "application/octet-stream"
            };

        }
        static string GetValueByRegex(Dictionary<string, string> dict, string pattern)
        {
            // 1. 先嘗試精確匹配 (忽略大小寫)
            var key = dict.Keys.FirstOrDefault(k =>
                string.Equals(k, pattern, StringComparison.OrdinalIgnoreCase));

            if (key != null) return dict[key];

            // 2. 支援正則表達式比對 (例如 "[Ii]tem")
            var regexKey = dict.Keys.FirstOrDefault(k =>
                System.Text.RegularExpressions.Regex.IsMatch(k, $"{pattern}$"));

            return regexKey != null ? dict[regexKey] : "N/A"; // 找不到回傳預設值
        }
        static public Dictionary<int, byte[]> SplitPdfToDictionary(byte[] sourcePdf)
        {
            if (sourcePdf?.Length == 0) return new Dictionary<int, byte[]>();

            using var inputStream = new MemoryStream(sourcePdf);
            using var inputDocument = PdfReader.Open(inputStream, PdfDocumentOpenMode.Import);

            // 使用 LINQ 直接轉成 Dictionary，完全消滅迴圈內的 Add 邏輯
            return Enumerable.Range(0, inputDocument.PageCount)
                             .ToDictionary(
                                 pageNum => pageNum + 1,
                                 pageNum => ExportSinglePage(inputDocument, pageNum)
                             );
        }

        static private byte[] ExportSinglePage(PdfDocument inputDocument, int pageIndex)
        {
            using var outputDocument = new PdfDocument();
            outputDocument.AddPage(inputDocument.Pages[pageIndex]);
            using var outputStream = new MemoryStream();
            outputDocument.Save(outputStream, false);
            return outputStream.ToArray();
        }
    }

}







#region Logger




//try
//{
    //var config = new ConfigurationBuilder()
    //.AddJsonFile("appsettings.json")
    //.Build();

    ////// 2. 建立 DI 容器 (ServiceCollection)
    ////var services = new ServiceCollection();
    //var services = new ServiceCollection();
    //services.Configure<AiOptions>(config.GetSection(AiOptions.SectionName));


    //// 3. 配置 Logging 服務
    //services.AddLogging(loggingBuilder =>
    //{
    //    loggingBuilder.ClearProviders(); // 移除預設的 Console Log
    //    loggingBuilder.AddSerilog();    // 灌入 Serilog 靈魂
    //});

    ////// 4. 註冊你的服務 (Orchestrator 與 Provider)
    //services.AddSingleton<IAiTaskOrchestrator, AiTaskOrchestrator>();

    //services.AddTransient<IGenAiService, GoogleAIService>();
    //services.AddTransient<IGenAiService, OpenAIService>();
    //services.AddTransient<IGenAiService, AnthropicAIService>();
    //services.AddTransient<IGenAiService, xAIGrokService>();


    //// 5. 建立 ServiceProvider (建立容器實體)
    //var serviceProvider = services.BuildServiceProvider();

    //// 6. 測試：從容器取得 Orchestrator
    //var AiOrchestrator = serviceProvider.GetRequiredService<IAiTaskOrchestrator>();
    ////var google = serviceProvider.GetRequiredService<GoogleAIService>();
    ////var openAI = serviceProvider.GetRequiredService<OpenAIService>();
    ////var anthropic = serviceProvider.GetRequiredService<AnthropicAIService>();
    ////var xAI = serviceProvider.GetRequiredService<xAIGrokService>();


//    string filePath = @"H:\PDFs\25.pdf";
//    string prompt = @"
//## 你現在是一位專業的管線設計工程師，你的任務是分析附檔中的閥門尺寸表（Dimension Table）:
//1.定位表格：請忽略工程圖面與一般說明文字，僅提取標題包含 SIZE, Tag no., ITEM, A, F, H, K 等維度參數的表格內容。
//2.欄位辨識：請精確辨識標題列（Header Row），並注意包含分母的英吋單位（如 1/2"", 1-1/2""）。
//3.資料提取：請逐列（Row by Row）提取所有數值，確保 Tag no. 與 ITEM 的對應關係正確。
//4.確保數字與單位與原文完全一致，不要進行四捨五入或格式轉換

//## Output Format
//請務必僅以 JSON 格式回傳，不要包含任何前言、思考過程、結尾文字(如 ```json 或 ```)。格式必須符合以下結構：
//* status: 僅限回傳 ""success"" 或 ""error""。
//* message: 自然語言說明欄位。
//    -若成功：請簡述提取了幾筆資料、是否有數值模糊或缺項（例如：""成功提取 4 筆尺寸，其中 1-1/2"" 的 K 值較模糊已標註""）。
//    -若失敗：請具體說明失敗原因（例如：""找不到包含 SIZE, A, F 等標題的表格，僅發現材料清單""）。
//* dimensions: 提取到的資料陣列，失敗時必須為 []。
//<Success_Example>
//{
//    ""status"": ""success"",
//    ""message"": ""[說明欄位]"",
//    ""dimensions"":[{
//        ""size_inch"": ""1/2\"""",
//        ""size_mm"": ""15"",
//        ""A"": ""15"",
//        ""F"": ""35"",
//        ""L"": ""108"",...,
//        ""tag_no"": ""V25619"",
//        ""item"": ""15-1"",...
//    }...]
//}
//</Success_Example>

//<Error_Example>
//{
//    ""status"": ""error"",
//    ""message"": ""未發現維度參數表，請檢查文件內容。"",
//    ""dimensions"": []
//}
//</Error_Example>

//";
//    string prompt2 = "用100字介紹你自己";
//    OrchestrationRequest OorchestrationRequest = new OrchestrationRequest
//    {
//        BaseRequest = new PromptRequest()
//        {
//            Prompt = prompt,
//            FileData = TransFile(filePath),
//            MimeType = TransMimeType(filePath),
//            Temperature = 1.0,
//            MaxTokens = 10000
//        },
//        Targets = new List<ServiceTarget>
//    {
//        new ServiceTarget(AiProviderType.GoogleCloud, GoogleAIModels.Gemmma3_27B), // 目前四個唯一可以真的完全免費(不用先儲值也能用)，光是免費的GEMMA3 27B準確率就很高，額度又多
//        //new ServiceTarget(AiProviderType.OpenAiCloud, OpenAIModels.Gpt5_1), // 一定要儲值才能用(免費階級也一樣)，設定超多又複雜，有些設定還只能從網頁設定，KEY只會顯示一次，辨識出來的值全是幻覺
//        //new ServiceTarget(AiProviderType.Anthropic, AnthropicModels.Claude4Opus) // 一定要儲值才能用(免費階級也一樣)，付完錢很~久~才能用，準確率高
//        //new ServiceTarget(AiProviderType.xAIGrok, xAIModels.Grok420_Reasoning) // 一定要儲值才能用(免費階級也一樣)，刷卡完馬上可用，發API的格式搞超久!!問AI產出的格式全部都是幻覺+鬼打牆...但辨識準確率高
//    }
//    };



    //// Execute AI Service Parallel
    ////IAiTaskOrchestrator AiOrchestrator = new AiTaskOrchestrator();
    //List<GenAiResponse> responses = await AiOrchestrator.ExecuteParallelAsync(OorchestrationRequest);








    // 呼叫方法，內部就會自動寫 Log 到你指定的檔案了
    //await orchestrator.ExecuteAllAsync();
//}
//catch (Exception ex)
//{
//    Log.Fatal(ex, "應用程式啟動失敗");
//}
//finally
//{
//    Log.CloseAndFlush(); // 確保 Log 寫入檔案才關閉
//}



#endregion




//var serviceProvider = services.BuildServiceProvider();




//var aiServices = new List<IGenAiService>{ google, openAI, anthropic, xAI };








//Console.WriteLine($"\nSize\tItem\tTag no.\tL");

//foreach (var item in re)
//{
//    Console.WriteLine($"{item.FieldName}\t{item.Status}\t{item.FinalValue}");
//}


//foreach (var item in response)
//{
//    var result = await recognizerService.ParseAsync(item);
//    if (result == null) continue;

//    Console.WriteLine($"\nSize\t\tItem\tTag no.\tL");
//    foreach (var row in result.DataRows)
//    {
//        Console.WriteLine(
//            $"{row.SizeInch}\t({row.SizeMm}mm)\t" +
//            $"{GetValueByRegex(row.Details, ".*[Ii][Tt][Ee][Mm].*")}\t" +
//            $"{GetValueByRegex(row.Details, ".*[Tt][Aa][Gg].*")}\t" +
//            $"{GetValueByRegex(row.Details, "L")}");
//    }
//}


















