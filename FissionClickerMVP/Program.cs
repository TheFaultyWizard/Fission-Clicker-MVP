using FissionClickerMVP.Services;

var builder = WebApplication.CreateBuilder(args);

// add services to the container
builder.Services.AddControllersWithViews();

// game services, register an irewardmodifier here to inject into scoring
builder.Services.AddSingleton<UpgradeLibrary>();
builder.Services.AddSingleton<ScoringService>();
builder.Services.AddSingleton<GameService>();

var app = builder.Build();

// build the game now so a broken upgrade file fails on startup, not on the first click
app.Services.GetRequiredService<GameService>();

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
