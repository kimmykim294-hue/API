using System.Text.Json;

public class RequestHelper
{
    public static string? CallPI(
        string FunctionID,
        string ApiUrl,
        string InputData,
        string PostBy)
    {
        try
        {
            var values = new Dictionary<string, string>
            {
                { "FunctionID", FunctionID },
                { "InputData", InputData },
                { "PostBy", PostBy }
            };

            using var httpClient = new HttpClient
            {
                Timeout = TimeSpan.FromMinutes(10)
            };

            using var content = new StringContent(
                JsonSerializer.Serialize(values),
                System.Text.Encoding.UTF8,
                "application/json");

            using var response = httpClient
                .PostAsync(ApiUrl, content)
                .GetAwaiter()
                .GetResult();

            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            return response.Content
                .ReadAsStringAsync()
                .GetAwaiter()
                .GetResult();
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex.Message);
            return null;
        }
    }
}
