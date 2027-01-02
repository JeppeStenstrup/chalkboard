using Chalkboard.Data;
using Chalkboard.Worker;

var builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddChalkboardData(builder.Configuration);
builder.Services.AddHostedService<DynamicScraperWorker>();
builder.Services.AddHostedService<BackgroundJobProcessorWorker>();
builder.Services.AddHostedService<LiveGamePulseWorker>();

var host = builder.Build();
await host.RunAsync();
