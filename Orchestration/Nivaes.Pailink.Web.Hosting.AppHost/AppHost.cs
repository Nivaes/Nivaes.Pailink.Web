using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;

var builder = DistributedApplication.CreateBuilder(args);

builder.AddPailinkWeb("www")
                .WithHttpHealthCheck("/health", endpointName: "http");
//.WithReference(appWebApi).WaitFor(appWebApi);

builder.Build().Run();