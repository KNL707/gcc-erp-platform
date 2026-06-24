var builder = DistributedApplication.CreateBuilder(args);

// Define SMTP secrets
var smtpUser = builder.AddParameter("smtp-user");
var smtpPass = builder.AddParameter("smtp-password", secret: true);

var redis = builder.AddRedis("redis")
    .WithLifetime(ContainerLifetime.Persistent);

var rabbitMq = builder.AddRabbitMQ("rabbitmq")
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

builder.Build().Run();