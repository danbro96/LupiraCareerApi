using LupiraCareerApi.Core.Domain.Shared;

namespace LupiraCareerApi.Core.Dtos;

public sealed class SetProminenceRequest
{
    public required Prominence Prominence { get; set; }
}
