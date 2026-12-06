using System.ComponentModel.DataAnnotations;

namespace CodeTogether.Models;

public sealed class CodeRoom
{
    public int Id { get; set; }

    [Required, MaxLength(8)]
    public string Code { get; set; } = string.Empty;

    [Required, MaxLength(80)]
    public string Name { get; set; } = string.Empty;

    [Required, MaxLength(20)]
    public string Language { get; set; } = "csharp";

    public string CodeContent { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
