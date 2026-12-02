using backend.Auth;
using backend.Data;
using backend.Interface;
using backend.Model;
using backend.Repository;
using backend.Service;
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


// Add services to the container.
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "SecondReader API", Version = "v1" });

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
builder.Services.AddScoped<IMeCartRepository, MeCartRepository>();
builder.Services.AddScoped<IMeNotificationRepository, MeNotificationRepository>();
builder.Services.AddScoped<IWaitlistRepository, WaitlistRepository>();
builder.Services.AddScoped<IMeOrderRepository, MeOrderRepository>();
builder.Services.AddScoped<IMeSalesRepository, MeSalesRepository>();
builder.Services.AddScoped<IMeSavedRepository, MeSavedRepository>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<ICommentRepository, CommentRepository>();
// builder.Services.AddHostedService<CartReservationCleanUpWorker>();

// Auth switch
var useDevFakeAuth = builder.Configuration.GetValue<bool>("Auth:UseDevFakeAuth");

if (useDevFakeAuth)  // dev
{
    builder.Services
        .AddAuthentication("Dev")
        .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, DevAuthHandler>("Dev", _ => { });
}
else  // production
{
    var issuer = builder.Configuration["Clerk:Issuer"];

    builder.Services
        .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddJwtBearer(options =>
        {
            options.Authority = issuer;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = issuer,
                ValidateAudience = false,
                ValidateLifetime = true,
                NameClaimType = "sub",
            };
        });
}

builder.Services.AddAuthorization();

// CORS：允許的前端 origin 從設定檔讀取（Cors:AllowedOrigins）
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:5173"];
builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod());
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
app.UseCors("Frontend");

app.UseMiddleware<ApiExceptionMiddleware>();
app.UseAuthentication();
// 應用程式啟動時建立一次，對每個 request 都會做，但裡面有檢查該 API 是否是 [Authorize]
app.UseMiddleware<UserProvisioningMiddleware>();
app.UseAuthorization();

app.MapControllers();

if (app.Environment.IsDevelopment() && app.Configuration.GetValue<bool>("Seed:Enabled"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDBContext>();
    await backend.Data.DevDataSeeder.SeedAsync(db, app.Logger);
}

app.Run();
