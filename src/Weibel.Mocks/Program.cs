// Replay mock MCP server (plan.md, section 3); tools and fixtures follow in task 1.2.
var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();
await app.RunAsync();
