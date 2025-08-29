using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System;

namespace Az204WebApp01.Pages
{
    public class IndexModel : PageModel
    {
        private readonly ILogger<IndexModel> _logger;

        public string WelcomeMessage { get; private set; }

        public IndexModel(ILogger<IndexModel> logger)
        {
            _logger = logger;
        }

        public void OnGet()
        {
            WelcomeMessage = Environment.GetEnvironmentVariable("WELCOME_MESSAGE")
                ?? "Welcome This is the first release";
        }
    }
}