using FissionClickerMVP.Data;
using FissionClickerMVP.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// add services to the container
builder.Services.AddControllersWithViews();

// game services, register an irewardmodifier here to inject into scoring
builder.Services.AddSingleton<UpgradeLibrary>();
builder.Services.AddSingleton<ScoringService>();
builder.Services.AddSingleton<GameService>();

// sqlite storage and autosaving, settings are in appsettings.json
builder.Services.AddDbContextFactory<GameDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("GameDatabase")));
builder.Services.AddSingleton<GameSaveRepository>();
builder.Services.Configure<AutosaveOptions>(builder.Configuration.GetSection("Autosave"));
builder.Services.AddHostedService<AutosaveService>();

var app = builder.Build();

// build the game now so a broken upgrade file fails on startup, not on the first click
var gameService = app.Services.GetRequiredService<GameService>();

// make the database if needed and load the last save before the first request comes in
var saveRepository = app.Services.GetRequiredService<GameSaveRepository>();
saveRepository.EnsureDatabase();

var savedGame = saveRepository.Load();
if (savedGame != null)
{
    gameService.LoadSave(savedGame);
}

// configure the http request pipeline
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();
