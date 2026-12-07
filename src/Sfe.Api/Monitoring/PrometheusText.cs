using System.Globalization;
using System.Text;

namespace Otools.Net.Sfe.Api.Monitoring;

/// <summary>
/// Writes Prometheus' text exposition format (version 0.0.4): a <c># HELP</c> and a <c># TYPE</c> line before each
/// metric's samples, <c>name{label="value"} number</c>, label values with <c>\</c>, <c>"</c> and line breaks escaped.
/// </summary>
public sealed class PrometheusText
{
    /// <summary>The answer's Content-Type header (the format and its version).</summary>
    public const string Format = "text/plain; version=0.0.4; charset=utf-8";

    private readonly StringBuilder _text = new();

    /// <summary>Starts a metric: its description and type (<c>counter</c>, <c>gauge</c>, <c>summary</c>).</summary>
    public PrometheusText Metric(string name, string type, string help)
    {
        _text.Append("# HELP ").Append(name).Append(' ').Append(EscapeHelp(help)).Append('\n');
        _text.Append("# TYPE ").Append(name).Append(' ').Append(type).Append('\n');
        return this;
    }

    /// <summary>A sample of the metric started last (or one of its <c>_sum</c> / <c>_count</c> series).</summary>
    public PrometheusText Sample(string name, double value, params (string Name, string Value)[] labels)
    {
        _text.Append(name);
        if (labels.Length > 0)
        {
            _text.Append('{');
            for (var i = 0; i < labels.Length; i++)
            {
                if (i > 0)
                    _text.Append(',');
                _text.Append(labels[i].Name).Append("=\"").Append(EscapeLabel(labels[i].Value)).Append('"');
            }

            _text.Append('}');
        }

        _text.Append(' ').Append(Number(value)).Append('\n');
        return this;
    }

    /// <summary>A metric with one sample and no labels.</summary>
    public PrometheusText Single(string name, string type, string help, double value) =>
        Metric(name, type, help).Sample(name, value);

    /// <inheritdoc/>
    public override string ToString() => _text.ToString();

    /// <summary>A label value as the format writes it between quotes.</summary>
    public static string EscapeLabel(string value) =>
        value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n");

    private static string EscapeHelp(string help) => help.Replace("\\", "\\\\").Replace("\n", "\\n");

    private static string Number(double value) =>
        double.IsPositiveInfinity(value) ? "+Inf"
        : double.IsNegativeInfinity(value) ? "-Inf"
        : double.IsNaN(value) ? "NaN"
        : value.ToString("R", CultureInfo.InvariantCulture);
}
