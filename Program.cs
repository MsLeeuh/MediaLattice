// ============================================================================
// File: Program.cs
// Project: MediaLattice (Personal Media Library Management Web Application)
// Description: Configures application services, dependency injection (including
//              HttpClient for external metadata APIs), startup directory checks
//              for local JSON persistence, and the HTTP request middleware pipeline.
// ============================================================================

using MediaLattice.Services;

var builder = WebApplication.CreateBuilder(args);

// ----------------------------------------------------------------------------
// 1. Register Services in the Dependency Injection (DI) Container
// ----------------------------------------------------------------------------

// Enable Model-View-Controller (MVC) support for controllers and Razor views.
builder.Services.AddControllersWithViews();

// Register IHttpClientFactory so MediaMetadataService can safely make outbound HTTP
// requests to OMDb, Open Library, MusicBrainz, RAWG, and BoardGameGeek without
// socket exhaustion.
builder.Services.AddHttpClient("MetadataApiClient", client =>
{
    // Public APIs such as MusicBrainz and Open Library require a descriptive
    // User-Agent header identifying the application.
    client.DefaultRequestHeaders.UserAgent.ParseAdd("MediaLattice/1.0 (PersonalLibraryPOC)");
    client.Timeout = TimeSpan.FromSeconds(15);
});

// Register the external metadata lookup service (Open Library, OMDb,
// MusicBrainz, RAWG, and BoardGameGeek).
builder.Services.AddScoped<MediaMetadataService>();

// ----------------------------------------------------------------------------
// 2. Build the WebApplication Instance
// ----------------------------------------------------------------------------
var app = builder.Build();

// ----------------------------------------------------------------------------
// 3. Ensure Local Persistence Directory (App_Data) Exists at Startup
// ----------------------------------------------------------------------------
// Verify that the App_Data folder exists in the application root so reading
// and writing App_Data/medialattice.json succeeds on first launch.
var appDataPath = Path.Combine(app.Environment.ContentRootPath, "App_Data");
if (!Directory.Exists(appDataPath))
{
    Directory.CreateDirectory(appDataPath);
}

// ----------------------------------------------------------------------------
// 4. Configure the HTTP Request Processing Pipeline
// ----------------------------------------------------------------------------
if (!app.Environment.IsDevelopment())
{
    // In production, route unhandled exceptions to a user-friendly error view
    // and enforce HTTP Strict Transport Security (HSTS).
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// Redirect HTTP requests to HTTPS for secure transport.
app.UseHttpsRedirection();

// Enable routing so incoming URLs match configured controller/action endpoints.
app.UseRouting();

// Enable authorization middleware (kept in standard pipeline order for future
// user profile or cloud-sync expansion).
app.UseAuthorization();

// Serve static assets (CSS, JavaScript, Bootstrap libraries, and fallback
// thumbnail images inside wwwroot/) using .NET's optimized static asset mapping.
app.MapStaticAssets();

// Configure the default MVC route to launch directly into the MediaLattice
// Home Hub (MediaController -> Index action).
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Media}/{action=Index}/{id?}")
    .WithStaticAssets();

// Start listening for incoming HTTP requests.
app.Run();