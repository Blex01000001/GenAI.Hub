using Microsoft.Extensions.DependencyInjection;
using GenAI.Hub.Abstractions.Interfaces;
using GenAI.Hub.Abstractions.Models.Requests;
using GenAI.Hub.Abstractions.Constants;
using GenAI.Hub.Providers.Google;
using GenAI.Hub.Providers.OpenAI;
using GenerativeAI.Types;
using GenAI.Hub.Client;

// 1. 建立 DI 容器
var services = new ServiceCollection();

// 2. 註冊 Provider (模擬從設定檔讀取 API Key)
string googleApiKey = "";
string openAiApiKey = "";

// 註冊為具體類別，方便稍後 Orchestrator 使用
services.AddSingleton(new GoogleAIService(googleApiKey, GoogleAIModels.Gemma3_12B));
services.AddSingleton(new OpenAIService(openAiApiKey, OpenAIModels.Gpt4o_Mini));

// 3. 建立 ServiceProvider
var serviceProvider = services.BuildServiceProvider();

// 4. 執行測試 - 驗證 Google
Console.WriteLine("=== 正在測試 Google Gemini ===");
var googleService = serviceProvider.GetRequiredService<GoogleAIService>();
await RunTest(googleService, @"
## 你現在是一位專業的管線設計工程師，你的任務是分析附檔中的閥門尺寸表（Dimension Table）:
1.定位表格：請忽略工程圖面與一般說明文字，僅提取標題包含 SIZE, Tag no., ITEM, A, F, H, K 等維度參數的表格內容。
2.欄位辨識：請精確辨識標題列（Header Row），並注意包含分母的英吋單位（如 1/2"", 1-1/2""）。
3.資料提取：請逐列（Row by Row）提取所有數值，確保 Tag no. 與 ITEM 的對應關係正確。
4.確保數字與單位與原文完全一致，不要進行四捨五入或格式轉換

## Output Format
請務必僅以 JSON 格式回傳，不要包含任何前言或結尾文字(如 ```json 或 ```)。格式必須符合以下結構：
* status: 僅限回傳 ""success"" 或 ""error""。
* message: 自然語言說明欄位。
    -若成功：請簡述提取了幾筆資料、是否有數值模糊或缺項（例如：""成功提取 4 筆尺寸，其中 1-1/2"" 的 K 值較模糊已標註""）。
    -若失敗：請具體說明失敗原因（例如：""找不到包含 SIZE, A, F 等標題的表格，僅發現材料清單""）。
* dimensions: 提取到的資料陣列，失敗時必須為 []。
<Success_Example>
{
    ""status"": ""success"",
    ""message"": ""成功提取 N 筆尺寸資料。"",
    ""dimensions"":[
    {
        ""size_inch"": ""1/2\"""",
        ""size_mm"": ""15"",
        ""dimensions"": {
        ""A"": ""15"",
        ""F"": ""35"",
        ""L"": ""108"",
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

");

// 5. 執行測試 - 驗證 OpenAI
Console.WriteLine("\n=== 正在測試 OpenAI ===");
//var openAiService = serviceProvider.GetRequiredService<OpenAIService>();
//await RunTest(openAiService, "請用 200 字以內介紹你自己。");

Console.WriteLine("\n測試完成，按任意鍵退出...");
Console.ReadKey();

// 測試輔助方法
static async Task RunTest(IGenAiService service, string prompt)
{
    string filePath = @"H:\PDFs\4.pdf";
    if (!File.Exists(filePath)) throw new FileNotFoundException("找不到指定的檔案，請檢查路徑是否正確。");
    byte[] fileBytes = File.ReadAllBytes(filePath);
    try
    {
        var request = new PromptRequest()
        {
            Prompt = prompt,
            FileData = fileBytes,
            MimeType = TransMimeType(filePath),
            Temperature = 1.0,
            MaxTokens = 10000
        };
        var response = await service.GetCompletionAsync(request);

        if (response.IsSuccess)
        {
            Console.WriteLine($"[成功] 回應內容: {response.Content}");
            Console.WriteLine($"[數據] 耗時: {response.ElapsedTime.TotalMilliseconds} ms");
            Console.WriteLine($"[數據] Token 用量: {response.Metadata.TotalTokens}");
        }

        // 解析表格
        var result = FormParser.Parse(SanitizeJson(response.Content));
        if (result.Status != "success")
        {
            Console.WriteLine($"錯誤: {result.Message}");
            return;
        }

        Console.WriteLine($"\nSIZE\t\tITEM\tIdent\tL");
        foreach (var row in result.DataRows)
        {
            Console.WriteLine(
                $"{row.SizeInch}\t({row.SizeMm}mm)\t" +
                $"{row.Details["item"]}\t" +
                $"{row.Details["tag_no"]}\t" +
                $"{row.Details["L"]}");
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[出錯] 類型: {ex.GetType().Name}");
        Console.WriteLine($"[出錯] 訊息: {ex.Message}");
        if (ex.InnerException != null)
            Console.WriteLine($"[內部訊息] {ex.InnerException.Message}");
    }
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
static string SanitizeJson(string input)
{
    if (string.IsNullOrWhiteSpace(input)) return input;

    string cleaned = input.Trim();

    // 移除開頭的 ```json 或 ```
    if (cleaned.StartsWith("```json"))
        cleaned = cleaned.Substring(7);
    else if (cleaned.StartsWith("```"))
        cleaned = cleaned.Substring(3);

    // 移除結尾的 ```
    if (cleaned.EndsWith("```"))
        cleaned = cleaned.Substring(0, cleaned.Length - 3);

    return cleaned.Trim();
}