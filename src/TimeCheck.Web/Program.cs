using QuestPDF.Infrastructure;
using TimeCheck.Web.Capture;
using TimeCheck.Web.Check;
using TimeCheck.Web.Data;
using TimeCheck.Web.Export;
using TimeCheck.Web.Import;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorPages();

// QuestPDF (used for the draft invoice) is free under its Community licence
// for individuals and small organisations, and asks that the choice be stated.
QuestPDF.Settings.License = LicenseType.Community;

var connectionString = builder.Configuration.GetConnectionString("TimeCheck")
    ?? throw new InvalidOperationException(
        "Connection string 'TimeCheck' is missing. See 'How to run it locally' in the readme.");

// The /db folder is set relative to the web project, so the site always runs
// the same scripts you see in the repository.
var scriptsFolder = Path.GetFullPath(Path.Combine(
    builder.Environment.ContentRootPath,
    builder.Configuration["DbScriptsFolder"] ?? "db"));

// One shared instance of each is enough: none of them holds an open connection.
var db = new DbConnectionFactory(connectionString);
builder.Services.AddSingleton(db);
builder.Services.AddSingleton(new DbScriptRunner(db, scriptsFolder));
builder.Services.AddSingleton<CaptureQueries>();
builder.Services.AddSingleton<CheckQueries>();
builder.Services.AddSingleton<ExportQueries>();
builder.Services.AddSingleton<TimesheetImporter>();
builder.Services.AddSingleton<SampleCsvFile>();

var app = builder.Build();

// "dotnet run -- setup-db" builds the database from the /db scripts and then
// exits without starting the web site. It does the same as the "Load sample
// week" button.
if (args.Contains("setup-db"))
{
    var scriptRunner = app.Services.GetRequiredService<DbScriptRunner>();
    var scriptsRun = await scriptRunner.RunAllAsync();

    foreach (var fileName in scriptsRun)
    {
        Console.WriteLine($"Ran {fileName}");
    }

    Console.WriteLine($"Database is ready ({scriptsRun.Count} scripts).");
    return;
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

// Serves the files in wwwroot under their real names. It is here for the
// overview video on the Home page: a video player asks for a file a piece at a
// time (a "range request"). When tested, MapStaticAssets below answered such a
// request with the whole file, and Chrome stopped the video part way through.
// This handler answers it properly. The Home page asks for the video by its
// real name so that the request lands here.
app.UseStaticFiles();

app.UseRouting();

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();

app.Run();
