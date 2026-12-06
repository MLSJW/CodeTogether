using System.Security.Cryptography;
using CodeTogether.Data;
using CodeTogether.Models;
using Microsoft.EntityFrameworkCore;

namespace CodeTogether.Services;

public sealed class RoomService(IDbContextFactory<AppDbContext> dbFactory)
{
    private const int MaxCodeLength = 100_000;
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private static readonly HashSet<string> SupportedLanguages = new(StringComparer.OrdinalIgnoreCase)
    {
        "csharp", "javascript", "python", "java", "html"
    };

    public async Task<CodeRoom> CreateRoomAsync(string name, string? language)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var normalizedName = name.Trim();
        var normalizedLanguage = NormalizeLanguage(language);
        string code;

        do
        {
            code = GenerateRoomCode();
        }
        while (await db.CodeRooms.AnyAsync(room => room.Code == code));

        var room = new CodeRoom
        {
            Code = code,
            Name = normalizedName,
            Language = normalizedLanguage,
            CodeContent = GetStarterCode(normalizedLanguage),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        db.CodeRooms.Add(room);
        await db.SaveChangesAsync();
        return room;
    }

    public async Task<CodeRoom?> GetByCodeAsync(string code)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var normalizedCode = (code ?? string.Empty).Trim().ToUpperInvariant();
        return await db.CodeRooms.AsNoTracking()
            .FirstOrDefaultAsync(room => room.Code == normalizedCode);
    }

    public async Task<bool> SaveCodeAsync(string code, string content)
    {
        if (content.Length > MaxCodeLength)
            return false;

        await using var db = await dbFactory.CreateDbContextAsync();
        var normalizedCode = (code ?? string.Empty).Trim().ToUpperInvariant();
        var room = await db.CodeRooms.FirstOrDefaultAsync(item => item.Code == normalizedCode);
        if (room is null)
            return false;

        room.CodeContent = content;
        room.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return true;
    }

    private static string NormalizeLanguage(string? language)
    {
        var candidate = (language ?? "csharp").Trim().ToLowerInvariant();
        return SupportedLanguages.Contains(candidate) ? candidate : "csharp";
    }

    private static string GenerateRoomCode()
    {
        var bytes = RandomNumberGenerator.GetBytes(6);
        return new string(bytes.Select(value => Alphabet[value % Alphabet.Length]).ToArray());
    }

    private static string GetStarterCode(string language) => language switch
    {
        "javascript" => "// Начните писать JavaScript здесь\n\nfunction hello() {\n    console.log('Hello, CodeTogether!');\n}\n",
        "python" => "# Начните писать Python здесь\n\ndef hello():\n    print('Hello, CodeTogether!')\n",
        "java" => "// Начните писать Java здесь\n\npublic class Main {\n    public static void main(String[] args) {\n        System.out.println(\"Hello, CodeTogether!\");\n    }\n}\n",
        "html" => "<!doctype html>\n<html lang=\"ru\">\n<head>\n    <meta charset=\"utf-8\">\n    <title>Новый документ</title>\n</head>\n<body>\n    <h1>Hello, CodeTogether!</h1>\n</body>\n</html>\n",
        _ => "// Начните писать C# здесь\n\nusing System;\n\npublic class Program\n{\n    public static void Main()\n    {\n        Console.WriteLine(\"Hello, CodeTogether!\");\n    }\n}\n"
    };
}
