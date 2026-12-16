namespace LupiraCareerApi.Core.Dtos;

public sealed class ImpactFigureRequest
{
    /// <summary>What was measured, e.g. "Revenue".</summary>
    public required string Label { get; set; }

    /// <summary>The figure as it should read, e.g. "1.89 MSEK".</summary>
    public required string Value { get; set; }
}
