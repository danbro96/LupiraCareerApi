using LupiraCareerApi.Core.Domain.Shared;

namespace LupiraCareerApi.Core.Dtos;

public sealed class PublicationDto
{
    public required PortfolioItemKind Kind { get; set; }

    public required Guid Id { get; set; }

    public required bool IsPublished { get; set; }
}
