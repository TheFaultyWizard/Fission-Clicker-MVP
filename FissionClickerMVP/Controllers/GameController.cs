using FissionClickerMVP.Models;
using FissionClickerMVP.Services;
using Microsoft.AspNetCore.Mvc;

namespace FissionClickerMVP.Controllers
{
    // small json endpoints the page talks to, every one answers with a fresh snapshot
    public class GameController : Controller
    {
        private readonly GameService gameService;

        public GameController(GameService gameService)
        {
            this.gameService = gameService;
        }

        [HttpGet]
        public IActionResult State()
        {
            return Json(gameService.GetSnapshot());
        }

        [HttpPost]
        public IActionResult Click([FromBody] ClickRequest request)
        {
            return Json(gameService.ClickCell(request.Column, request.Row));
        }

        [HttpPost]
        public IActionResult Buy([FromBody] BuyRequest request)
        {
            return Json(gameService.BuyUpgrade(request.UpgradeId ?? ""));
        }
    }
}
