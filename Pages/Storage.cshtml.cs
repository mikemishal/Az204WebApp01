using Microsoft.ApplicationInsights;
using Microsoft.ApplicationInsights.DataContracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Azure.Identity;
using Azure.Storage.Blobs;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Threading;

namespace Az204WebApp01.Pages
{
    public class StorageModel : PageModel
    {
        public List<string> BlobNames { get; set; } = new();
        public string? ErrorMessage { get; set; }
        [BindProperty]
        public string? BlobName { get; set; }
        [BindProperty]
        public string? MetaKey { get; set; }
        [BindProperty]
        public string? MetaValue { get; set; }
        public string? MetadataResult { get; set; }

        public async Task OnGetAsync()
        {
            var telemetryClient = HttpContext.RequestServices.GetService(typeof(TelemetryClient)) as TelemetryClient;
            var operation = telemetryClient?.StartOperation<RequestTelemetry>("ListBlobs");
            BlobNames = new List<string>();
            try
            {
                var accountName = Environment.GetEnvironmentVariable("STORAGE_ACCOUNT_NAME");
                if (string.IsNullOrEmpty(accountName))
                {
                    ErrorMessage = "Storage account name is not configured.";
                    telemetryClient?.TrackTrace(ErrorMessage, SeverityLevel.Warning);
                    return;
                }
                var containerName = "harrypotter";
                var blobUri = $"https://{accountName}.blob.core.windows.net/{containerName}";
                var client = new BlobContainerClient(new Uri(blobUri), new DefaultAzureCredential());
                var startTime = DateTime.UtcNow;
                await foreach (var blobItem in client.GetBlobsAsync())
                {
                    BlobNames.Add(blobItem.Name);
                }
                var duration = DateTime.UtcNow - startTime;
                telemetryClient?.TrackDependency("AzureBlob", "ListBlobs", blobUri, startTime, duration, true);
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Error accessing storage: {ex.Message}";
                telemetryClient?.TrackException(ex);
            }
            finally
            {
                operation?.Dispose();
            }
        }

        public async Task<IActionResult> OnGetDownloadAsync(string name)
        {
            var telemetryClient = HttpContext.RequestServices.GetService(typeof(TelemetryClient)) as TelemetryClient;
            var operation = telemetryClient?.StartOperation<RequestTelemetry>("DownloadBlob");
            try
            {
                var accountName = Environment.GetEnvironmentVariable("STORAGE_ACCOUNT_NAME");
                var containerName = "harrypotter";
                var blobUri = $"https://{accountName}.blob.core.windows.net/{containerName}";
                var client = new BlobContainerClient(new Uri(blobUri), new DefaultAzureCredential());
                var blobClient = client.GetBlobClient(name);
                var startTime = DateTime.UtcNow;
                var response = await blobClient.DownloadAsync();
                var duration = DateTime.UtcNow - startTime;
                telemetryClient?.TrackDependency("AzureBlob", "DownloadBlob", blobClient.Uri.ToString(), startTime, duration, true);
                var contentType = response.Value.ContentType ?? "application/octet-stream";
                return File(response.Value.Content, contentType, name);
            }
            catch (Exception ex)
            {
                telemetryClient?.TrackException(ex);
                return Content($"Error downloading blob: {ex.Message}");
            }
            finally
            {
                operation?.Dispose();
            }
        }

        public async Task<IActionResult> OnPostAddMetadataAsync()
        {
            var telemetryClient = HttpContext.RequestServices.GetService(typeof(TelemetryClient)) as TelemetryClient;
            var operation = telemetryClient?.StartOperation<RequestTelemetry>("AddBlobMetadata");
            await OnGetAsync(); // Refresh blob list
            if (string.IsNullOrEmpty(BlobName) || string.IsNullOrEmpty(MetaKey) || string.IsNullOrEmpty(MetaValue))
            {
                MetadataResult = "Please provide all metadata fields.";
                telemetryClient?.TrackTrace(MetadataResult, SeverityLevel.Warning);
                operation?.Dispose();
                return Page();
            }
            try
            {
                var accountName = Environment.GetEnvironmentVariable("STORAGE_ACCOUNT_NAME");
                var containerName = "harrypotter";
                var blobUri = $"https://{accountName}.blob.core.windows.net/{containerName}";
                var client = new BlobContainerClient(new Uri(blobUri), new DefaultAzureCredential());
                var blobClient = client.GetBlobClient(BlobName);
                var props = await blobClient.GetPropertiesAsync();
                var metadata = new Dictionary<string, string>(props.Value.Metadata);
                metadata[MetaKey] = MetaValue;
                var startTime = DateTime.UtcNow;
                await blobClient.SetMetadataAsync(metadata);
                var duration = DateTime.UtcNow - startTime;
                telemetryClient?.TrackDependency("AzureBlob", "SetMetadata", blobClient.Uri.ToString(), startTime, duration, true);
                MetadataResult = $"Metadata '{MetaKey}: {MetaValue}' added to blob '{BlobName}'.";
                telemetryClient?.TrackEvent("BlobMetadataAdded", new Dictionary<string, string>
                {
                    { "BlobName", BlobName },
                    { "MetaKey", MetaKey },
                    { "MetaValue", MetaValue }
                });
            }
            catch (Exception ex)
            {
                MetadataResult = $"Error adding metadata: {ex.Message}";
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
