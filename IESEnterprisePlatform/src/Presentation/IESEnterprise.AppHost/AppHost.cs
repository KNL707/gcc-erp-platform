var builder = DistributedApplication.CreateBuilder(args);

// Define SMTP secrets
var smtpUser = builder.AddParameter("smtp-user");
var smtpPass = builder.AddParameter("smtp-password", secret: true);

// Define RabbitMQ credentials (pinned, not auto-generated)
var rabbitUser = builder.AddParameter("rabbitmq-user", "admin");
var rabbitPass = builder.AddParameter("rabbitmq-password", secret: true);

// Public base URL of the Api, used as the OpenIddict issuer.
// Must match the host the browser actually uses (same value as Tenancy:PublicBaseUrl).
var issuer = builder.AddParameter("openiddict-issuer");

var redis = builder.AddRedis("redis")
    .WithLifetime(ContainerLifetime.Persistent);

var rabbitMq = builder.AddRabbitMQ("rabbitmq", rabbitUser, rabbitPass)
    .WithLifetime(ContainerLifetime.Persistent)
    .WithManagementPlugin();

var api = builder.AddProject<Projects.IESEnterprise_Api>("api")
    .WithReference(redis)
    .WithReference(rabbitMq)
    .WithEnvironment("smtp-Username", smtpUser)
    .WithEnvironment("smtp-Password", smtpPass)
    .WithEnvironment("OpenIddict__Issuer", issuer)
    .WithExternalHttpEndpoints();

var opsPortal = builder.AddProject<Projects.IESEnterprise_OpsPortal>("opsportal")
    .WithReference(redis)
    .WithReference(api);

var web = builder.AddProject<Projects.IESEnterprise_Web>("web")
    .WithReference(redis)
    .WithReference(api)
    .WithEnvironment("OpenIddict__Issuer", issuer);

// MCP server: long-running HTTP service. References Api so Aspire injects
// services__api__https__0 / services__api__http__0 (rule 5.17).
// WithExternalHttpEndpoints() lets MCP clients outside the Aspire network
// connect; drop it if this should only be reachable internally.
// Redis deliberately not referenced until a session actually needs it.
var mcpServer = builder.AddProject<Projects.IESEnterprise_McpServer>("mcpserver")
    .WithReference(api)
    .WithExternalHttpEndpoints();

var migrationRunner = builder.AddProject<Projects.IESEnterprise_Platform_MigrationRunner>("migrationrunner")
    .WithReference(rabbitMq);

builder.Build().Run();