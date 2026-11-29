using FissionClickerMVP.Models;
using FissionClickerMVP.Services;
using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;
using System.Text.Json;

namespace FissionClickerMVP.Controllers
{
    public class HomeController : Controller
    {
        private readonly GameService gameService;

        public HomeController(GameService gameService)
        {
            this.gameService = gameService;
        }

        public IActionResult Index()
        {
            // the first snapshot rides along in the page so there is no loading flash
            var snapshotJson = JsonSerializer.Serialize(
                gameService.GetSnapshot(),
                new JsonSerializerOptions(JsonSerializerDefaults.Web));

            return View(new GameViewModel { InitialSnapshotJson = snapshotJson });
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
}
