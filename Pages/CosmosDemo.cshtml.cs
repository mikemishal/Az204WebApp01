using Microsoft.ApplicationInsights;
using Microsoft.ApplicationInsights.DataContracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Azure.Cosmos;
using Azure.Identity;
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;

namespace Az204WebApp01.Pages
{
    public class Product
    {
        public string id { get; set; }
        public string name { get; set; }
        public double price { get; set; }
        public bool archived { get; set; }
        public int quantity { get; set; }
        public string categoryId { get; set; }
        public string type { get; set; }
    }

    public class CosmosDemoModel : PageModel
    {
        [BindProperty]
        public string ItemId { get; set; }
        [BindProperty]
        public string ItemData { get; set; }
        [BindProperty]
        public string QueryText { get; set; }
        public string ResultMessage { get; set; }
        public List<Product> QueryResults { get; set; } = new();
        public double QueryRUs { get; set; }

        private Container GetContainer()
        {
            var endpoint = Environment.GetEnvironmentVariable("COSMOS_ENDPOINT");
            var dbName = Environment.GetEnvironmentVariable("COSMOS_DBNAME");
            var containerName = Environment.GetEnvironmentVariable("COSMOS_CONTAINER");
            if (string.IsNullOrEmpty(endpoint) || string.IsNullOrEmpty(dbName) || string.IsNullOrEmpty(containerName))
                throw new Exception("Cosmos DB configuration missing.");
            var credential = new DefaultAzureCredential();
            var client = new CosmosClient(endpoint, credential);
            return client.GetContainer(dbName, containerName);
        }

        public void OnGet()
        {
            // No-op
        }

        public async Task<IActionResult> OnPostCreateAsync()
        {
            var telemetryClient = HttpContext.RequestServices.GetService(typeof(TelemetryClient)) as TelemetryClient;
            var operation = telemetryClient?.StartOperation<RequestTelemetry>("CosmosCreateItem");
            try
            {
                var container = GetContainer();
                var product = JsonSerializer.Deserialize<Product>(ItemData);
                if (product != null)
                {
                    product.id = ItemId;
                    var startTime = DateTime.UtcNow;
                    var response = await container.CreateItemAsync(product, new PartitionKey(ItemId));
                    var duration = DateTime.UtcNow - startTime;
                    telemetryClient?.TrackDependency("CosmosDB", "CreateItem", container.Id, startTime, duration, true);
                    ResultMessage = $"Item created. RU: {response.RequestCharge}";
                    telemetryClient?.TrackEvent("CosmosItemCreated", new Dictionary<string, string>
                    {
                        { "ItemId", ItemId },
                        { "ItemData", ItemData }
                    });
                }
                else
                {
                    ResultMessage = "Invalid product data.";
                    telemetryClient?.TrackTrace(ResultMessage, SeverityLevel.Warning);
                }
            }
            catch (Exception ex)
            {
                ResultMessage = $"Error creating item: {ex.Message}";
                telemetryClient?.TrackException(ex);
            }
            finally
            {
                operation?.Dispose();
            }
            return Page();
        }

        public async Task<IActionResult> OnPostQueryAsync()
        {
            var telemetryClient = HttpContext.RequestServices.GetService(typeof(TelemetryClient)) as TelemetryClient;
            var operation = telemetryClient?.StartOperation<RequestTelemetry>("CosmosQueryItems");
            QueryResults = new List<Product>();
            QueryRUs = 0;
            try
            {
                var container = GetContainer();
                var query = string.IsNullOrWhiteSpace(QueryText) ? "SELECT * FROM c" : QueryText;
                var startTime = DateTime.UtcNow;
                var iterator = container.GetItemQueryIterator<Product>(query);
                while (iterator.HasMoreResults)
                {
                    var response = await iterator.ReadNextAsync();
                    QueryRUs += response.RequestCharge;
                    foreach (var item in response)
                    {
                        QueryResults.Add(item);
                    }
                }
                var duration = DateTime.UtcNow - startTime;
                telemetryClient?.TrackDependency("CosmosDB", "QueryItems", container.Id, startTime, duration, true);
                ResultMessage = $"Query completed. RU: {QueryRUs}";
                telemetryClient?.TrackEvent("CosmosItemsQueried", new Dictionary<string, string>
                {
                    { "QueryText", QueryText },
                    { "QueryRUs", QueryRUs.ToString() }
                });
            }
            catch (Exception ex)
            {
                ResultMessage = $"Error querying items: {ex.Message}";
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
