using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Azure.Identity;
using Azure.Security.KeyVault.Secrets;
using System;
using System.Threading.Tasks;

namespace Az204WebApp01.Pages
{
    public class KeyVaultDemoModel : PageModel
    {
        public string SecretValue { get; set; }
        public string ErrorMessage { get; set; }

        public async Task<IActionResult> OnPostAsync()
        {
            try
            {
                var keyVaultName = Environment.GetEnvironmentVariable("KEYVAULT_NAME");
                if (string.IsNullOrEmpty(keyVaultName))
                {
                    ErrorMessage = "Key Vault name is not configured.";
                    return Page();
                }
                var kvUri = $"https://{keyVaultName}.vault.azure.net/";
                var client = new SecretClient(new Uri(kvUri), new DefaultAzureCredential());
                var secret = await client.GetSecretAsync("translator");
                SecretValue = secret.Value.Value;
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Error retrieving secret: {ex.Message}";
            }
            return Page();
        }
    }
}
