using CodeTogether.Data;
using CodeTogether.Models;
using CodeTogether.Realtime;
using CodeTogether.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Data Source=codetogether.db";

builder.Services.AddDbContextFactory<AppDbContext>(options =>
    options.UseSqlite(connectionString));

builder.Services.AddScoped<RoomService>();
builder.Services.AddSingleton<RoomConnectionManager>();

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var dbFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
    await using var db = await dbFactory.CreateDbContextAsync();
    await db.Database.EnsureCreatedAsync();
}

app.UseWebSockets();
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapPost("/api/rooms", async (CreateRoomRequest request, RoomService rooms) =>
{
    if (string.IsNullOrWhiteSpace(request.Name))
        return Results.BadRequest(new { message = "Укажите название комнаты." });

    if (request.Name.Trim().Length > 80)
        return Results.BadRequest(new { message = "Название комнаты должно быть не длиннее 80 символов." });

    var room = await rooms.CreateRoomAsync(request.Name, request.Language);

    return Results.Created($"/?room={room.Code}", new
    {
        room.Code,
        room.Name,
        room.Language,
        room.CodeContent,
        room.CreatedAt
    });
});

app.MapGet("/api/rooms/{code}", async (string code, RoomService rooms) =>
{
    var room = await rooms.GetByCodeAsync(code);
    if (room is null)
        return Results.NotFound(new { message = "Комната не найдена. Проверьте код приглашения." });

    return Results.Ok(new
    {
        room.Code,
        room.Name,
        room.Language,
        room.CodeContent,
        room.CreatedAt,
        room.UpdatedAt
    });
});

app.MapGet("/api/health", () => Results.Ok(new { status = "ok", application = "CodeTogether" }));
app.MapCodeWebSocket();

app.Run();
