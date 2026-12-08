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
            GridPoint point = new GridPoint(request.Column, request.Row);
            return Json(gameService.ClickCell(point));
        }
        

        [HttpPost]
        public IActionResult Buy([FromBody] BuyRequest request)
        {
            return Json(gameService.BuyUpgrade(request.UpgradeId ?? ""));
        }
    }
}
