var builder = DistributedApplication.CreateBuilder(args);

// Define SMTP secrets
var smtpUser = builder.AddParameter("smtp-user");
var smtpPass = builder.AddParameter("smtp-password", secret: true);

// Define RabbitMQ credentials (pinned, not auto-generated)
var rabbitUser = builder.AddParameter("rabbitmq-user", "admin");
var rabbitPass = builder.AddParameter("rabbitmq-password", secret: true);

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
    .WithExternalHttpEndpoints();

var opsPortal = builder.AddProject<Projects.IESEnterprise_OpsPortal>("opsportal")
    .WithReference(redis)
    .WithReference(api);

var web = builder.AddProject<Projects.IESEnterprise_Web>("web")
    .WithReference(redis)
    .WithReference(api);

var migrationRunner = builder.AddProject<Projects.IESEnterprise_Platform_MigrationRunner>("migrationrunner")
    .WithReference(rabbitMq);

builder.Build().Run();