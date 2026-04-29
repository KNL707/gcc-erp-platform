using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.Provisioning.Infrastructure.DependencyInjection;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

// Platform services
builder.Services.AddMultitenancy();
builder.Services.AddProvisioning(builder.Configuration);

builder.Services.AddOpenApi();

var app = builder.Build();

app.MapDefaultEndpoints();

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseTenantResolution();
app.UseAuthorization();

app.Run();