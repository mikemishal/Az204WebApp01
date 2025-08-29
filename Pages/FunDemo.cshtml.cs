using Microsoft.ApplicationInsights;
using Microsoft.ApplicationInsights.DataContracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.Net.Http;
using System.Threading.Tasks;
using System.Text.Json;
using System.Text;
using System;

namespace Az204WebApp01.Pages
{
    public class FunDemoModel : PageModel
    {
        private readonly ILogger<FunDemoModel> _logger;
        private readonly IHttpClientFactory _httpClientFactory;

        public string WelcomeMessage { get; private set; }
        [BindProperty]
        public string UserInput { get; set; }
        public string FunctionResponse { get; set; }

        public FunDemoModel(ILogger<FunDemoModel> logger, IHttpClientFactory httpClientFactory)
        {
            _logger = logger;
            _httpClientFactory = httpClientFactory;
        }

        public void OnGet()
        {
            WelcomeMessage = Environment.GetEnvironmentVariable("WELCOME_MESSAGE")
                ?? "Welcome This is the first release";
        }

        public async Task<IActionResult> OnPostAsync()
        {
            var telemetryClient = HttpContext.RequestServices.GetService(typeof(TelemetryClient)) as TelemetryClient;
            var operation = telemetryClient?.StartOperation<RequestTelemetry>("FunDemoFunctionCall");
            WelcomeMessage = Environment.GetEnvironmentVariable("WELCOME_MESSAGE")
                ?? "Welcome This is the first release";

            if (!string.IsNullOrEmpty(UserInput))
            {
                var client = _httpClientFactory.CreateClient();
                var functionUrl = Environment.GetEnvironmentVariable("AZURE_FUNCTION_URL");
                if (!string.IsNullOrEmpty(functionUrl))
                {
                    var random = new Random();
                    var recordId = random.Next(1000, 9999).ToString();
                    var payload = new
                    {
                        values = new[]
                        {
                            new
                            {
                                recordId = recordId,
                                data = new
                                {
                                    text = UserInput,
                                    language = "en"
                                }
                            }
                        }
                    };
                    var json = JsonSerializer.Serialize(payload);
                    var startTime = DateTime.UtcNow;
                    var response = await client.PostAsync(functionUrl, new StringContent(json, Encoding.UTF8, "application/json"));
                    var duration = DateTime.UtcNow - startTime;
                    telemetryClient?.TrackDependency("AzureFunction", "FunDemoCall", functionUrl, startTime, duration, response.IsSuccessStatusCode);
                    FunctionResponse = await response.Content.ReadAsStringAsync();
                    telemetryClient?.TrackEvent("FunDemoFunctionCalled", new System.Collections.Generic.Dictionary<string, string>
                    {
                        { "UserInput", UserInput },
                        { "FunctionResponse", FunctionResponse }
                    });
                }
                else
                {
                    FunctionResponse = "Azure Function URL is not configured.";
                    telemetryClient?.TrackTrace(FunctionResponse, SeverityLevel.Warning);
                }
            }
            operation?.Dispose();
            return Page();
        }
    }
}
