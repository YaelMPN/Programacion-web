using System.Globalization;
using System.Text;
using FacturPro.Api.Data;
using FacturPro.Api.Services;
using FacturPro.Api.Utils;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using MySqlConnector;

CultureInfo.DefaultThreadCurrentCulture = MonedaMx.Cultura;
CultureInfo.DefaultThreadCurrentUICulture = MonedaMx.Cultura;

var builder = WebApplication.CreateBuilder(args);

var rawConnectionString = builder.Configuration.GetConnectionString("FacturPro") ?? "";
var csBuilder = new MySqlConnectionStringBuilder(rawConnectionString)
{
    CharacterSet = "utf8mb4"
};
var connectionString = csBuilder.ConnectionString;

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseMySql(connectionString, new MySqlServerVersion(new Version(8, 0))));

builder.Services.AddScoped<TimbradoService>();
builder.Services.AddScoped<CalculadoraFiscalService>();
builder.Services.AddSingleton<PasswordService>();
builder.Services.AddSingleton<ComprobanteDocumentService>();
builder.Services.AddScoped<EmailService>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"]!))
        };
    });

builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy => policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = _ =>
            new BadRequestObjectResult(new
            {
                mensaje = "Los datos enviados tienen un formato inválido o están incompletos. Revisa los campos e intenta de nuevo."
            });
    });
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

var culturasSoportadas = new[] { MonedaMx.Cultura };
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture("es-MX"),
    SupportedCultures = culturasSoportadas,
    SupportedUICultures = culturasSoportadas
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
