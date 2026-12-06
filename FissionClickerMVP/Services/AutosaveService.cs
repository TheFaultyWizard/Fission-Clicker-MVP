using Microsoft.Extensions.Options;

namespace FissionClickerMVP.Services
{
    public class AutosaveOptions
    {
        // how often to check for changes and save them, set in appsettings.json under "Autosave"
        public int IntervalSeconds { get; set; } = 10;
    }

    // runs in the background, saves the game every few seconds if anything changed, and once more on shutdown
    public class AutosaveService : BackgroundService
    {
        private readonly GameService gameService;
        private readonly GameSaveRepository saveRepository;
        private readonly ILogger<AutosaveService> logger;
        private readonly TimeSpan saveInterval;

        public AutosaveService(
            GameService gameService,
            GameSaveRepository saveRepository,
            ILogger<AutosaveService> logger,
            IOptions<AutosaveOptions> options)
        {
            this.gameService = gameService;
            this.saveRepository = saveRepository;
            this.logger = logger;
            saveInterval = TimeSpan.FromSeconds(Math.Max(1, options.Value.IntervalSeconds));
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(saveInterval);

            try
            {
                while (await timer.WaitForNextTickAsync(stoppingToken))
                {
                    await SaveIfChangedAsync(stoppingToken);
                }
            }
            catch (OperationCanceledException)
            {
                // app is shutting down, the final save happens in stopasync
            }
        }

        public override async Task StopAsync(CancellationToken cancellationToken)
        {
            await base.StopAsync(cancellationToken);
            await SaveIfChangedAsync(CancellationToken.None);
        }

        private async Task SaveIfChangedAsync(CancellationToken cancellationToken)
        {
            var saveData = gameService.TakeSaveDataIfChanged();
            if (saveData == null)
            {
                return;
            }

            try
            {
                await saveRepository.SaveAsync(saveData, cancellationToken: cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // try again next tick instead of losing the changes
                gameService.MarkUnsaved();
                logger.LogError(exception, "autosave failed");
            }
        }
    }
}
