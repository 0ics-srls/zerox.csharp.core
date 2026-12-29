using Microsoft.Extensions.Time.Testing;
using Zerox.Core.Statistics;

namespace Zerox.Core.Tests.Statistics;

// An application gives a series what it knows of it: the class it registered is the one it gets back.
public class DerivedSeriesTests
{
    private const string Oven = "oven";

    private class TemperatureSeries(string name, TimeProvider time, string unit) : DataSeries<DateTime, double>(name, new TimeKeys(time))
    {
        public string Unit { get; } = unit;
    }

    [Fact]
    public void Should_GiveTheDerivedSeries_WhenTheAggregatorIsAskedForItsType()
    {
        var aggregator = new SeriesAggregator();
        aggregator.Register(new TemperatureSeries(Oven, new FakeTimeProvider(), "°C"));
        aggregator.Add(Oven, 180.0);

        var series = aggregator.Get<TemperatureSeries>(Oven);

        (series.Unit, series.Last).Should().Be(("°C", 180.0));
    }
}
