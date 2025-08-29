using Microsoft.ApplicationInsights;
using Microsoft.ApplicationInsights.DataContracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace Az204WebApp01.Pages
{
    public class VehicleEvent
    {
        public string make { get; set; } = "Contoso";
        public string model { get; set; } = "Northwind";
    }

    public class EventGridDemoModel : PageModel
    {
        [BindProperty]
        public string Id { get; set; } = "1";
        [BindProperty]
        public string EventType { get; set; } = "recordInserted";
        [BindProperty]
        public string Subject { get; set; } = "myapp/vehicles/motorcycles";
        [BindProperty]
        public string Make { get; set; } = "Contoso";
        [BindProperty]
        public string Model { get; set; } = "Northwind";
        public string ResultMessage { get; set; }

        public async Task<IActionResult> OnPostAsync()
        {
            var telemetryClient = HttpContext.RequestServices.GetService(typeof(TelemetryClient)) as TelemetryClient;
            var operation = telemetryClient?.StartOperation<RequestTelemetry>("SendEventGridEvent");
            try
            {
                var eventGridName = Environment.GetEnvironmentVariable("EVENTGRID_NAME");
                var eventGridSas = Environment.GetEnvironmentVariable("EVENTGRID_SAS");
                if (string.IsNullOrEmpty(eventGridName) || string.IsNullOrEmpty(eventGridSas))
                {
                    ResultMessage = "Event Grid name or SAS is not configured.";
                    telemetryClient?.TrackTrace(ResultMessage, SeverityLevel.Warning);
                    return Page();
                }
                var topicEndpoint = $"https://{eventGridName}.eventgrid.azure.net/api/events";
                var client = new HttpClient();
                client.DefaultRequestHeaders.Add("aeg-sas-key", eventGridSas);

                var vehicleEvent = new VehicleEvent
                {
                    make = Make,
                    model = Model
                };

                var eventObj = new[]
                {
                    new
                    {
                        id = Id,
                        eventType = EventType,
                        subject = Subject,
                        eventTime = DateTime.UtcNow,
                        data = vehicleEvent,
                        dataVersion = "1.0"
                    }
                };
                var json = JsonSerializer.Serialize(eventObj);
                var startTime = DateTime.UtcNow;
                var response = await client.PostAsync(topicEndpoint, new StringContent(json, Encoding.UTF8, "application/json"));
                var duration = DateTime.UtcNow - startTime;
                telemetryClient?.TrackDependency("EventGrid", "SendEvent", topicEndpoint, startTime, duration, response.IsSuccessStatusCode);
                if (response.IsSuccessStatusCode)
                {
                    ResultMessage = "Vehicle event sent successfully.";
                    telemetryClient?.TrackEvent("EventGridEventSent", new System.Collections.Generic.Dictionary<string, string>
                    {
                        { "Id", Id },
                        { "EventType", EventType },
                        { "Subject", Subject },
                        { "Make", Make },
                        { "Model", Model }
                    });
                }
                else
                {
                    ResultMessage = $"Error sending event: {response.StatusCode} {await response.Content.ReadAsStringAsync()}";
                    telemetryClient?.TrackTrace(ResultMessage, SeverityLevel.Error);
                }
            }
            catch (Exception ex)
            {
                ResultMessage = $"Error: {ex.Message}";
                telemetryClient?.TrackException(ex);
            }
            finally
            {
                operation?.Dispose();
            }
            return Page();
        }
    }
}
