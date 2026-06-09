using Microsoft.Agents.Builder.App;
using Microsoft.Agents.Hosting.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Add services
builder.Services.AddControllers();

// Register the agent application
builder.Services.AddSingleton<MyMultilingualAgent>();

var app = builder.Build();

app.MapControllers();

// CORRECTED: Map the endpoints for all agents automatically
app.MapAgentApplicationEndpoints(requireAuth: !app.Environment.IsDevelopment());

app.Run();