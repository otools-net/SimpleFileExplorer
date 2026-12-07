using Otools.Net.Sfe.Api.Monitoring;

namespace Otools.Net.Sfe.Tests.Monitoring;

/// <summary>The exposition format's lines (<see cref="PrometheusText"/>): escapes, numbers in any culture.</summary>
[TestClass]
public sealed class PrometheusTextTests
{
    [TestMethod]
    public void LabelsAreEscapedAndNumbersWrittenTheSameInEveryCulture()
    {
        var culture = Thread.CurrentThread.CurrentCulture;
        Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("fr-FR");
        try
        {
            var text = new PrometheusText()
                .Metric("sfe_x", "gauge", "A help\nwith a \\ in it")
                .Sample("sfe_x", 1.5, ("name", "Ann's \"photos\"\\\nnew"))
                .Sample("sfe_x", double.PositiveInfinity)
                .ToString();

            Assert.AreEqual(
                "# HELP sfe_x A help\\nwith a \\\\ in it\n"
                    + "# TYPE sfe_x gauge\n"
                    + "sfe_x{name=\"Ann's \\\"photos\\\"\\\\\\nnew\"} 1.5\n"
                    + "sfe_x +Inf\n",
                text
            );
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = culture;
        }
    }
}
