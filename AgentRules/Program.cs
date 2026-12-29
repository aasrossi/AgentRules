using AgentRules.Gate;
using AgentRules.Rules;
using AgentRules.Tools;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;

// bounded_terminal starts this same executable as its worker, which must not build the MCP host.
if (args.Length == 1 && args[0] == TerminalWatchdog.Mode)
{
    return await TerminalWatchdog.RunAsync();
}

var builder = Host.CreateApplicationBuilder(args);

// stdout carries the MCP protocol, so every log line goes to stderr.
builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);

builder.Services
    .AddMcpServer()
    .WithStdioServerTransport()
    .WithRequestFilters(filters => filters
        .AddCallToolFilter(RulesGate.Filter(CoreRules.Checkword, "get_agent_rules", "get_rules_gate_status"))
        // The SDK hides exception text, so return why an argument was rejected.
        .AddCallToolFilter(next => async (request, cancellationToken) =>
        {
            try
            {
                return await next(request, cancellationToken);
            }
            catch (ArgumentException ex)
            {
                return new CallToolResult
                {
                    IsError = true,
                    Content = [new TextContentBlock { Text = ex.Message }]
                };
            }
        }))
    .WithToolsFromAssembly();

await builder.Build().RunAsync();
return 0;
