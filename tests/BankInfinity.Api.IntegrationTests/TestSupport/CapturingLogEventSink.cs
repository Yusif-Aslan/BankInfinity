// tests/BankInfinity.Api.IntegrationTests/TestSupport/CapturingLogEventSink.cs
using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using Serilog.Core;
using Serilog.Events;

namespace BankInfinity.Api.IntegrationTests.TestSupport;

/// <summary>
/// A Serilog sink registered in the host's services, so it sees exactly what every configured sink
/// would write: template, rendered message, each property (destructured objects included) and the
/// exception.
/// </summary>
internal sealed class CapturingLogEventSink : ILogEventSink
{
    private readonly ConcurrentQueue<string> _events = new();

    public IReadOnlyList<string> Events => _events.ToArray();

    public void Emit(LogEvent logEvent)
    {
        var text = new StringBuilder()
            .AppendLine(logEvent.MessageTemplate.Text)
            .AppendLine(logEvent.RenderMessage(CultureInfo.InvariantCulture));

        foreach (var (name, value) in logEvent.Properties)
            text.Append(name).Append(" = ").AppendLine(value.ToString());

        if (logEvent.Exception is { } exception)
            text.AppendLine(exception.ToString());

        _events.Enqueue(text.ToString());
    }
}
