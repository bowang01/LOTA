using LOTA.DataAccess.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Authentication.Cookies;
using LOTA.DataAccess.Repository.IRepository;
using LOTA.Service;
using LOTA.Model;
using LOTA.Utility;
using LOTAWeb.Middleware;
using System.Text.Json;
using System.Text.Json.Serialization;
using LOTAWeb;

var builder = WebApplication.CreateBuilder(args);
var visitorEnabled = builder.Configuration.GetValue<bool>("Visitor:Enabled");
var primaryConnection = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddScoped<VisitorSession>();
builder.Services.AddSingleton<VisitorGate>();
if (visitorEnabled) builder.Services.AddHostedService<VisitorMidnightReset>();

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});
builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(primaryConnection));
if (visitorEnabled)
{
    builder.Services.AddDbContext<VisitorDbContext>(options => options.UseSqlServer(primaryConnection));
    builder.Services.AddScoped<ApplicationDbContext>(services => services.GetRequiredService<VisitorSession>().Active
        ? new VisitorDbContext(services.GetRequiredService<DbContextOptions<VisitorDbContext>>())
        : new ApplicationDbContext(services.GetRequiredService<DbContextOptions<ApplicationDbContext>>()));
}


//builder.Services.AddDefaultIdentity<IdentityUser>(options => options.SignIn.RequireConfirmedAccount = true).AddEntityFrameworkStores<ApplicationDbContext>();
//builder.Services.AddDefaultIdentity<IdentityUser>().AddEntityFrameworkStores<ApplicationDbContext>();
builder.Services.AddIdentity<ApplicationUser, IdentityRole>().AddEntityFrameworkStores<ApplicationDbContext>().AddDefaultTokenProviders();
builder.Services.AddAntiforgery(options => options.HeaderName = "X-CSRF-TOKEN");
// add authentication page
builder.Services.ConfigureApplicationCookie(options =>
{
    options.ForwardDefaultSelector = context =>
        context.RequestServices.GetRequiredService<VisitorSession>().Active ? VisitorSession.Scheme : null;
    ConfigureCookie(options);
});
builder.Services.AddAuthentication().AddCookie(VisitorSession.Scheme, options =>
{
    options.Cookie.Name = ".LOTA.Visitor.Identity";
    options.Events.OnValidatePrincipal = SecurityStampValidator.ValidatePrincipalAsync;
    ConfigureCookie(options);
});

static void ConfigureCookie(CookieAuthenticationOptions options)
{
    options.ExpireTimeSpan = TimeSpan.FromHours(24);
    options.SlidingExpiration = true;
    options.LoginPath = $"/Identity/Account/Login";
    options.LogoutPath = $"/Identity/Account/Logout";
    options.AccessDeniedPath = $"/Identity/Account/AccessDenied";
    options.Events.OnRedirectToLogin = context =>
    {
        if (context.Request.Path.StartsWithSegments("/api"))
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        else
            context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = context =>
    {
        if (context.Request.Path.StartsWithSegments("/api"))
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
        else
            context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };
}

// Add services to the container.
builder.Services.AddControllersWithViews()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
        options.JsonSerializerOptions.WriteIndented = true;
    });

//add razor page services
builder.Services.AddRazorPages();

// Add HttpContextAccessor for accessing HttpContext in services
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<CollegeAccessService>();

// Add all LOTA Services/repository
builder.Services.AddLOTAProjectServices();

// Configure SMTP options
builder.Services.Configure<SmtpOptions>(builder.Configuration.GetSection("Smtp"));

// Add Email Sender for password reset functionality
builder.Services.AddScoped<EmailSender>();
builder.Services.AddScoped<IEmailSender>(services => services.GetRequiredService<VisitorSession>().Active
    ? new VisitorEmailSender() : services.GetRequiredService<EmailSender>());
builder.Services.AddScoped<ILOTAEmailSender, EmailSender>();

var app = builder.Build();

app.UseForwardedHeaders();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await db.Database.MigrateAsync();
}

// Configure the HTTP request pipeline, catch global exception
app.UseMiddleware<GlobalExceptionMiddleware>();

//initiate identity seeder(roles and admin account)
IdentitySeeder.SetRolesAndAdmin(app.Services);

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.Use(async (context, next) =>
{
    if (!context.Request.Path.StartsWithSegments("/visitor/api", out var suffix))
    {
        await next(context);
        return;
    }

    if (!visitorEnabled || !(suffix.StartsWithSegments("/auth") || suffix.StartsWithSegments("/colleges")))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    var gate = context.RequestServices.GetRequiredService<VisitorGate>();
    if (!await gate.TryEnterAsync(context.RequestAborted))
    {
        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        return;
    }

    try
    {
        if (!gate.Ready)
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return;
        }
        context.RequestServices.GetRequiredService<VisitorSession>().Active = true;
        context.Request.Path = "/api" + suffix;
        await next(context);
    }
    finally { gate.Exit(); }
});

app.UseRouting();
app.UseAuthentication();
app.Use(async (context, next) =>
{
    var route = context.Request.RouteValues;
    var controller = route["controller"] as string;
    if (HttpMethods.IsGet(context.Request.Method)
        && string.Equals(controller, "LOResult", StringComparison.OrdinalIgnoreCase)
        && string.Equals(route["action"] as string, "Index", StringComparison.OrdinalIgnoreCase)
        && (route["area"] as string)?.ToLowerInvariant() is "admin" or "tutor" or "student")
    {
        var frontend = app.Configuration["FrontendOrigin"]?.TrimEnd('/');
        var target = (route["area"] as string)?.ToLowerInvariant() switch
        {
            "tutor" => "tutor-results",
            "student" => "student-results",
            _ => "results"
        };
        context.Response.Redirect($"{frontend}/{target}{context.Request.QueryString}");
        return;
    }
    if (HttpMethods.IsGet(context.Request.Method)
        && string.Equals(controller, "LOScore", StringComparison.OrdinalIgnoreCase)
        && (route["action"] as string)?.ToLowerInvariant() is "index" or "score"
        && (route["area"] as string)?.ToLowerInvariant() is "admin" or "tutor")
    {
        var frontend = app.Configuration["FrontendOrigin"]?.TrimEnd('/');
        var target = string.Equals(route["area"] as string, "Tutor", StringComparison.OrdinalIgnoreCase) ? "tutor-scores" : "scores";
        var id = route["id"] as string ?? context.Request.Query["id"].FirstOrDefault();
        var query = string.Equals(route["action"] as string, "Score", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(id)
            ? QueryString.Create("offeringId", id) : context.Request.QueryString;
        context.Response.Redirect($"{frontend}/{target}{query}");
        return;
    }
    if (HttpMethods.IsGet(context.Request.Method)
        && string.Equals(controller, "Assessment", StringComparison.OrdinalIgnoreCase)
        && string.Equals(route["action"] as string, "Index", StringComparison.OrdinalIgnoreCase)
        && (route["area"] as string)?.ToLowerInvariant() is "admin" or "tutor")
    {
        var frontend = app.Configuration["FrontendOrigin"]?.TrimEnd('/');
        var target = string.Equals(route["area"] as string, "Tutor", StringComparison.OrdinalIgnoreCase)
            ? "tutor-assessments" : "assessments";
        context.Response.Redirect($"{frontend}/{target}{context.Request.QueryString}");
        return;
    }
    if (HttpMethods.IsGet(context.Request.Method) && string.Equals(controller, "Course", StringComparison.OrdinalIgnoreCase))
    {
        var area = (route["area"] as string)?.ToLowerInvariant();
        var action = (route["action"] as string)?.ToLowerInvariant();
        var destination = (area, action) switch
        {
            ("admin", "index" or "details") => "courses",
            ("admin", "courseoffering" or "addcourseoffering") => "offerings",
            ("tutor", "index" or "details" or "courseoffering" or "edit") => "tutor-courses",
            _ => null
        };
        if (destination != null)
        {
            var query = context.Request.QueryString;
            if (action is "details" or "edit")
                query = QueryString.Create(action, route["id"]?.ToString() ?? context.Request.Query["id"].ToString());
            if (action == "addcourseoffering") query = QueryString.Create("add", "1");
            var frontend = app.Configuration["FrontendOrigin"]?.TrimEnd('/');
            context.Response.Redirect($"{frontend}/{destination}{query}");
            return;
        }
    }
    var page = string.Equals(controller, "Trimester", StringComparison.OrdinalIgnoreCase) ? "trimesters"
        : string.Equals(controller, "Qualification", StringComparison.OrdinalIgnoreCase) ? "qualifications"
        : string.Equals(controller, "Tutor", StringComparison.OrdinalIgnoreCase) ? "tutors"
        : string.Equals(controller, "Student", StringComparison.OrdinalIgnoreCase) ? "students" : null;
    if (page != null && HttpMethods.IsGet(context.Request.Method)
        && string.Equals(route["area"] as string, "Admin", StringComparison.OrdinalIgnoreCase)
        && string.Equals(route["action"] as string, "Index", StringComparison.OrdinalIgnoreCase))
    {
        var origin = app.Configuration["FrontendOrigin"]?.TrimEnd('/');
        context.Response.Redirect($"{origin}/{page}{context.Request.QueryString}");
        return;
    }
    await next(context);
});
app.UseMiddleware<LegacyCollegeGuard>();
app.UseAuthorization();
app.MapRazorPages();
app.MapControllers();

app.MapControllerRoute(
    name: "default",
    //pattern: "{area=Admin}/{controller=Home}/{action=Index}/{id?}");
    pattern: "{area=Tutor}/{controller=Home}/{action=Index}/{id?}");

app.Run();
