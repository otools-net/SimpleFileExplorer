namespace Otools.Net.Sfe.Core.Search;

/// <summary>An image or video of high or low resolution, as the HR/LR marks say (<c>r:hr</c>, <c>r:lr</c>).</summary>
public enum ResolutionLevel
{
    /// <summary>At least the threshold of its kind on its shorter side (<c>r:hr</c>).</summary>
    High,

    /// <summary>Under the threshold of its kind on its shorter side (<c>r:lr</c>).</summary>
    Low,
}
