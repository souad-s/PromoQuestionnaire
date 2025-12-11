using Microsoft.EntityFrameworkCore;
using PromoQ.Domain.Database;
using PromoQ.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// PreprocessorService (singleton, builds the question tree at startup)
builder.Services.AddSingleton<PreprocessorService>();

// Decision engine (transient)
builder.Services.AddScoped<DecisionEngineService>();


builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var preprocessor = scope.ServiceProvider.GetRequiredService<PreprocessorService>();



    await preprocessor.BuildAsync(db);
    Console.WriteLine($"Preprocessor loaded {preprocessor.Conditions.Count} questions.");
}
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.MapControllers();

app.Run();
