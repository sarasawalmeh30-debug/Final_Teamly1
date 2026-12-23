using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Controllers;

public class HomeController(IWebHostEnvironment environment) : Controller
{
    public IActionResult Index()
    {
        var homeFile = Path.Combine(environment.WebRootPath, "home_page", "home.html");
        var markup = System.IO.File.ReadAllText(homeFile)
            .Replace("<head>", "<head>\n    <base href=\"/home_page/\">", StringComparison.OrdinalIgnoreCase);
        return View("Index", markup);
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
