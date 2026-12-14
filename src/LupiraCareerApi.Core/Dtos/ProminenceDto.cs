using LupiraCareerApi.Core.Domain.Shared;

namespace LupiraCareerApi.Core.Dtos;

public sealed class ProminenceDto
{
    public required PortfolioItemKind Kind { get; set; }

    public required Guid Id { get; set; }

    public required Prominence Prominence { get; set; }
}
