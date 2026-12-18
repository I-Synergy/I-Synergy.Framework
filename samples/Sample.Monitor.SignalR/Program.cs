using ISynergy.Framework.AspNetCore.Monitoring.Extensions;

// Minimal hosting: the pipeline that used to live in Startup (ConfigureServices/Configure) is registered here.
var builder = WebApplication.CreateBuilder(args);

// Override if you want to use custom implementation.
builder.Services.AddMonitorSignalR<object>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}

app.UseRouting();

app.UseMonitorSignalR();

app.MapGet("/", (RequestDelegate)(context => context.Response.WriteAsync("Hello World!")));

await app.RunAsync();
