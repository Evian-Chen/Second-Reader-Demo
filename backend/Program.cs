using backend.Auth;
using backend.Data;
using backend.Interface;
using backend.Model;
using backend.Repository;
using backend.Service;
using backend.Service.Email;
using backend.Util;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Newtonsoft.Json.Converters;
using Microsoft.OpenApi.Models;
using Microsoft.AspNetCore.Mvc;
using backend.Dto.Error;

// 開發便利：載入 repo 根目錄的 .env（已存在的環境變數優先）
EnvFile.LoadFromParents(Directory.GetCurrentDirectory());

var builder = WebApplication.CreateBuilder(args);

// 日誌：帶 scope（request id）；非 Development 輸出 JSON 方便查詢
builder.Logging.ClearProviders();
if (builder.Environment.IsDevelopment())
    builder.Logging.AddSimpleConsole(o => o.IncludeScopes = true);
else
    builder.Logging.AddJsonConsole(o => o.IncludeScopes = true);

// Add services to the container.
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "SecondReader API", Version = "v1", Description = ApiDocs.ErrorCodeDescription() });

    // 讀取 XML 文檔註釋
    var xmlFile = $"{System.Reflection.Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (File.Exists(xmlPath))
    {
        c.IncludeXmlComments(xmlPath);
    }

    // 讓右上角出現 Authorize 按鈕
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter: Bearer {token}"
    });

    // 讓所有有 [Authorize] 的 endpoint 會帶上鎖頭，並支援送 token
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});
builder.Services.AddSwaggerGenNewtonsoftSupport();

// add controller
builder.Services.AddControllers()
    .AddNewtonsoftJson(options =>
    {
        options.SerializerSettings.Converters.Add(new StringEnumConverter());
        options.SerializerSettings.ReferenceLoopHandling = Newtonsoft.Json.ReferenceLoopHandling.Ignore;
    })
    .ConfigureApiBehaviorOptions(options =>
    {
        options.SuppressMapClientErrors = true;
    });

// 使用 PostgreSQL
var connectionString = DatabaseUrl.Resolve(builder.Configuration);
builder.Services.AddDbContext<ApplicationDBContext>(options =>
    options.UseNpgsql(connectionString));

// add scope，每個 request 一個 scope
builder.Services.AddScoped<IAppUserRepository, AppUserRepository>();
builder.Services.AddScoped<IAppUserService, AppUserService>();
builder.Services.AddScoped<IMeRepository, MeRepository>();
builder.Services.AddScoped<IBooksRepository, BooksRepository>();
builder.Services.AddScoped<IOcrService, OcrService>();
builder.Services.AddHttpClient<IGoogleBookService, GoogleBookService>();
builder.Services.AddScoped<IReadingPostRepository, ReadingPostRepository>();
builder.Services.AddScoped<IBookCatalogService, BookCatalogService>();
builder.Services.AddScoped<IMeCartRepository, MeCartRepository>();
builder.Services.AddScoped<IMeNotificationRepository, MeNotificationRepository>();
builder.Services.AddScoped<IWaitlistRepository, WaitlistRepository>();
builder.Services.AddScoped<IMeOrderRepository, MeOrderRepository>();
builder.Services.AddScoped<IMeSalesRepository, MeSalesRepository>();
builder.Services.AddScoped<IMeSavedRepository, MeSavedRepository>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<ICommentRepository, CommentRepository>();
builder.Services.AddScoped<IImageRepository, ImageRepository>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddMemoryCache();
builder.Services.AddHostedService<WarmupService>();
builder.Services.Configure<CartOptions>(builder.Configuration.GetSection(CartOptions.SectionName));
builder.Services.AddScoped<ICartExpiryService, CartExpiryService>();
// 逾期購物車清理 worker：由 Cart:EnableExpiryWorker 控制（正式環境開啟，見 appsettings.Production.json）
if (builder.Configuration.GetValue<bool>($"{CartOptions.SectionName}:EnableExpiryWorker"))
    builder.Services.AddHostedService<CartReservationCleanUpWorker>();

// email 通知：有設定寄信服務才啟用（Development 可以改成存檔）
builder.Services.Configure<EmailOptions>(builder.Configuration.GetSection(EmailOptions.SectionName));
var email = builder.Configuration.GetSection(EmailOptions.SectionName).Get<EmailOptions>() ?? new EmailOptions();
var usePickup = builder.Environment.IsDevelopment() && email.PickupDirectory.Length > 0;
if (usePickup || email.UseBrevo)
{
    if (usePickup) builder.Services.AddTransient<IEmailSender, PickupEmailSender>();
    else builder.Services.AddHttpClient<IEmailSender, BrevoEmailSender>(c => c.Timeout = TimeSpan.FromSeconds(20));
    builder.Services.AddSingleton<NotificationEmailQueue>();
    builder.Services.AddScoped<NotificationEmailOutbox>();
    builder.Services.AddHostedService<NotificationEmailWorker>();
}

// 注意：必須在 AddControllers 之後設定，否則會被 MVC 預設的 ValidationProblemDetails 覆蓋
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        // 如果是 modelState validation 的問題，需要轉通用格式
        var errors = context.ModelState
            .Where(kvp => kvp.Value?.Errors.Count > 0)
            .ToDictionary(
                kvp => kvp.Key,
                kvp => kvp.Value!.Errors.Select(e => e.ErrorMessage).ToArray()
            );

        var payload = new ApiErrorResponse(
            Error: "Validation failed.",
            Code: backend.Exceptions.ErrorCodes.ValidationError,
            Errors: errors
        );

        return new BadRequestObjectResult(payload); // StatusCodes.Status400BadRequest
    };
});


// CORS：允許的前端 origin 從設定檔讀取（Cors:AllowedOrigins）
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:5173"];
builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .WithExposedHeaders(RequestLoggingMiddleware.HeaderName)
              // 前後端不同網域，帶 token 的請求前都會先送一次 OPTIONS 預檢；讓瀏覽器快取結果，省一趟往返
              .SetPreflightMaxAge(TimeSpan.FromHours(2)));
});

// Auth：正式環境使用 Clerk JWT；本機開發可切換成假驗證（Bearer <任意字串> 當作使用者 ID）
var useDevFakeAuth = builder.Configuration.GetValue<bool>("Auth:UseDevFakeAuth");

if (useDevFakeAuth)
{
    if (!builder.Environment.IsDevelopment())
        throw new InvalidOperationException("Auth:UseDevFakeAuth can only be enabled in the Development environment.");

    builder.Services
        .AddAuthentication("Dev")
        .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, DevAuthHandler>("Dev", _ => { });
}
else
{
    var issuer = builder.Configuration["Clerk:Issuer"];
    if (string.IsNullOrWhiteSpace(issuer))
        throw new InvalidOperationException("Clerk:Issuer is not configured (e.g. https://your-app.clerk.accounts.dev).");

    // Clerk session token 的 azp 為前端網址，限制只接受我們自己的前端（預設沿用 CORS 允許清單）
    var authorizedParties = builder.Configuration.GetSection("Clerk:AuthorizedParties").Get<string[]>() is { Length: > 0 } configured
        ? configured
        : allowedOrigins;

    builder.Services
        .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddJwtBearer(options =>
        {
            options.Authority = issuer;
            options.MapInboundClaims = false;  // 保留原始 claim 名稱（sub、email、azp）
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = issuer,
                ValidateAudience = false,  // Clerk session token 沒有 aud
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromSeconds(30),
                NameClaimType = "sub",
            };
            options.Events = new JwtBearerEvents
            {
                OnTokenValidated = context =>
                {
                    var azp = context.Principal?.FindFirst("azp")?.Value;
                    if (!string.IsNullOrEmpty(azp) &&
                        !authorizedParties.Contains(azp.TrimEnd('/'), StringComparer.OrdinalIgnoreCase))
                    {
                        context.Fail("Token was issued for an unauthorized party.");
                    }
                    return Task.CompletedTask;
                }
            };
        });
}

builder.Services.AddAuthorization();

var app = builder.Build();
app.Logger.LogInformation("Email notifications: {Mode}", usePickup ? "pickup directory" : email.UseBrevo ? "Brevo" : "off");

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDBContext>();
    await db.Database.MigrateAsync();
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
app.UseCors("Frontend");

// 正式站的 API 經過 Vercel 轉送：回應含個人資料，不可以被 CDN 或瀏覽器存下來
// （圖片例外：由 ImageController 自己設定長期快取）
app.Use((context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api"))
    {
        context.Response.OnStarting(() =>
        {
            context.Response.Headers.TryAdd("Cache-Control", "private, no-store");
            return Task.CompletedTask;
        });
    }
    return next(context);
});

app.UseMiddleware<RequestLoggingMiddleware>();  // 放在例外處理外層，才記得到最後的狀態碼

app.UseMiddleware<ApiExceptionMiddleware>();
app.UseAuthentication();
// 應用程式啟動時建立一次，對每個 request 都會做，但裡面有檢查該 API 是否是 [Authorize]
app.UseMiddleware<UserProvisioningMiddleware>();
app.UseAuthorization();

app.MapControllers();

// 給監控 / 喚醒用：不碰資料庫，才不會讓 Neon 一直醒著消耗額度
app.MapMethods("/healthz", ["GET", "HEAD"], () => Results.Text("ok"));

if (app.Environment.IsDevelopment() && app.Configuration.GetValue<bool>("Seed:Enabled"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDBContext>();
    await backend.Data.DevDataSeeder.SeedAsync(db, app.Logger);
}

app.Run();
