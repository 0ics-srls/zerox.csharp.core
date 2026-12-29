using Microsoft.Extensions.Time.Testing;
using Zerox.Core.Avalonia.Commands;
using Zerox.Core.Cancellation;

namespace Zerox.Core.Avalonia.Tests.Commands;

// A command of the application with its work and its label inside.
public class DerivedCommandTests
{
    private class SaveCommand(ICollection<string> saved, Terminator terminator)
        : AsyncCommand<string>((name, _) =>
        {
            saved.Add(name ?? "");
            return Task.CompletedTask;
        }, terminator, label: "Save");

    [Fact]
    public Task Should_RunItsWork_WhenADerivedCommandIsExecuted() => HeadlessUi.RunAsync(async () =>
    {
        using var terminator = new Terminator(new FakeTimeProvider());
        var saved = new List<string>();
        var command = new SaveCommand(saved, terminator);

        var ran = await command.ExecuteAsync("drawing");

        (ran, command.Label).Should().Be((true, "Save"));
        saved.Should().Equal("drawing");
    });
}
