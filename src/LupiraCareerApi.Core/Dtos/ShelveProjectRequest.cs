namespace LupiraCareerApi.Core.Dtos;

public sealed class ShelveProjectRequest
{
    public required DateOnly ShelvedOn { get; set; }

    public string? Reason { get; set; }
}
