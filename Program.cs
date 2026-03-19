using System.Net.Http.Headers;
using TCGLib.Back.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        policy
            .AllowAnyHeader()
            .AllowAnyMethod()
            .WithOrigins("http://localhost:4200");
    });
});
builder.Services.AddHttpClient<IScryfallCardService, ScryfallCardService>(httpClient =>
{
    httpClient.BaseAddress = new Uri("https://api.scryfall.com/");
    httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("TCGLib.Back/1.0");
});
builder.Services.AddSingleton<IDeckService, SqlDeckService>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var deckService = scope.ServiceProvider.GetRequiredService<IDeckService>();
    await deckService.InitializeAsync(CancellationToken.None);
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseCors("Frontend");
app.UseAuthorization();
app.MapControllers();

app.Run();

public partial class Program;
