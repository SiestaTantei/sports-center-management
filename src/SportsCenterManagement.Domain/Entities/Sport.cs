namespace SportsCenterManagement.Domain.Entities;

public class Sport
{
    public int Id { get; set; }
    public string Code { get; set; } = default!;
    public string Name { get; set; } = default!;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }

    // Navigation
    public ICollection<Class> Classes { get; set; } = [];
}
